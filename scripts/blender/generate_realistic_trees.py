"""
Blender 5.3 headless script: Generates realistic alpha-card Istanbul trees (LOD0/1/2)
and near-camera instanced grass clump assets for GRIDROAM (URP mobile).

Outputs:
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_LeafAtlas_Albedo.png   (1024x1024 RGBA, 2x2 leaf cluster atlas)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_LeafAtlas_Normal.png   (1024x1024 RGB tangent-space normal map)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_Cinar_Billboard.png    (512x512 RGBA side ortho render)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_Selvi_Billboard.png    (512x512 RGBA side ortho render)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_FistikCami_Billboard.png (512x512 RGBA side ortho render)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_GrassAtlas.png         (512x512 RGBA, 2x2 grass tuft atlas)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_Cinar.fbx              (Bark/Canopy LOD0, LOD1 + Billboard LOD2)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_Selvi.fbx              (Bark/Canopy LOD0, LOD1 + Billboard LOD2)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_FistikCami.fbx         (Bark/Canopy LOD0, LOD1 + Billboard LOD2)
  - Assets/GRIDROAM/Resources/OurWorldTrees/TR_GrassClump.fbx         (3 crossed quads, <= 12 tris)
  - scripts/blender/blend_sources/realistic_trees.blend
  - scripts/blender/trees_preview.png

Run with:
  /Applications/Blender.app/Contents/MacOS/Blender -b -P scripts/blender/generate_realistic_trees.py
"""

import math
import os
import random
import struct
import zlib

import bpy
import bmesh
import numpy as np
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
THEME_TEX_DIR = os.path.join(PROJECT_ROOT, "Assets", "GRIDROAM", "Resources", "OurWorldTheme", "Textures")
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "GRIDROAM", "Resources", "OurWorldTrees")
BLEND_DIR = os.path.join(SCRIPT_DIR, "blend_sources")
BLEND_PATH = os.path.join(BLEND_DIR, "realistic_trees.blend")
PREVIEW_PATH = os.path.join(SCRIPT_DIR, "trees_preview.png")

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(BLEND_DIR, exist_ok=True)

# Existing source textures
BARK_ALBEDO_PATH = os.path.join(THEME_TEX_DIR, "bark_tree_albedo.png")
BARK_NORMAL_PATH = os.path.join(THEME_TEX_DIR, "bark_tree_normal.png")
FOLIAGE_PLANE_PATH = os.path.join(THEME_TEX_DIR, "foliage_plane_albedo.png")
FOLIAGE_CYPRESS_PATH = os.path.join(THEME_TEX_DIR, "foliage_cypress_albedo.png")
FOLIAGE_PINE_PATH = os.path.join(THEME_TEX_DIR, "foliage_pine_albedo.png")

# Generated textures
LEAF_ATLAS_ALBEDO = os.path.join(OUT_DIR, "TR_LeafAtlas_Albedo.png")
LEAF_ATLAS_NORMAL = os.path.join(OUT_DIR, "TR_LeafAtlas_Normal.png")
GRASS_ATLAS_ALBEDO = os.path.join(OUT_DIR, "TR_GrassAtlas.png")

# Strict triangle budgets
BUDGETS = {
    "TR_Cinar": {"LOD0": 4500, "LOD1": 1400, "LOD2": 24},
    "TR_Selvi": {"LOD0": 2500, "LOD1": 800, "LOD2": 24},
    "TR_FistikCami": {"LOD0": 3500, "LOD1": 1100, "LOD2": 24},
    "TR_GrassClump": {"LOD0": 12},
}

# Leaf atlas UV quadrants (u0, v0, u1, v1) with safe mip-margin padding
QUAD_UV_CINAR_GREEN = (0.015, 0.515, 0.485, 0.985)   # Top-Left
QUAD_UV_SELVI       = (0.515, 0.515, 0.985, 0.985)   # Top-Right
QUAD_UV_PINE        = (0.015, 0.015, 0.485, 0.485)   # Bottom-Left
QUAD_UV_CINAR_DRY   = (0.515, 0.015, 0.985, 0.485)   # Bottom-Right


# ---------------------------------------------------------------------------
# UTILITIES (Blender 5.3 defensive helpers & PNG dilation)
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def pick_render_engine(scene, prefer_cycles=False):
    """Blender 5 safe engine picker that inspects enum items at runtime."""
    try:
        enum_ids = [it.identifier for it in scene.render.bl_rna.properties["engine"].enum_items]
    except Exception:
        enum_ids = ["BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"]

    order = ("CYCLES", "BLENDER_EEVEE_NEXT", "BLENDER_EEVEE") if prefer_cycles else ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES")
    for candidate in order:
        if candidate in enum_ids:
            scene.render.engine = candidate
            return candidate
    return scene.render.engine


def set_view_transform(scene, preferred, raw_linear=False):
    """Safely configure color management view_transform (Raw for exact linear normal maps)."""
    target_vt = "Raw" if raw_linear else preferred
    try:
        scene.display_settings.display_device = "sRGB"
    except Exception:
        pass
    try:
        scene.view_settings.view_transform = target_vt
    except Exception:
        try:
            scene.view_settings.view_transform = "Standard"
        except Exception:
            pass
    try:
        scene.view_settings.look = "None"
    except Exception:
        pass
    try:
        scene.view_settings.exposure = 0.0
        scene.view_settings.gamma = 1.0
    except Exception:
        pass


def configure_render_base(scene, res_x, res_y, transparent=True, view_transform="Standard", samples=16, raw_linear=False):
    engine = pick_render_engine(scene, prefer_cycles=False)
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = transparent
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA" if transparent else "RGB"
    scene.render.image_settings.color_depth = "8"
    set_view_transform(scene, view_transform, raw_linear=raw_linear)

    if engine == "CYCLES":
        try:
            scene.cycles.device = "CPU"
            scene.cycles.samples = samples
            scene.cycles.use_denoising = False
            scene.cycles.max_bounces = 4
            scene.cycles.transparent_max_bounces = 16
        except Exception:
            pass
    else:
        try:
            if hasattr(scene, "eevee"):
                if hasattr(scene.eevee, "taa_render_samples"):
                    scene.eevee.taa_render_samples = samples
        except Exception:
            pass
    return engine


def write_png_numpy(filepath, arr_uint8):
    """Write an exact 8-bit RGB or RGBA PNG directly from a HxWxC uint8 numpy array (top-to-bottom)."""
    h, w, c = arr_uint8.shape
    color_type = 6 if c == 4 else 2

    def chunk(ctype, data):
        body = ctype + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)

    # Prepend filter byte 0 per scanline
    filter_col = np.zeros((h, 1), dtype=np.uint8)
    raw = np.concatenate([filter_col, arr_uint8.reshape(h, w * c)], axis=1).tobytes()
    ihdr = struct.pack(">IIBBBBB", w, h, 8, color_type, 0, 0, 0)
    idat = zlib.compress(raw, level=9)
    png_bytes = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", idat) + chunk(b"IEND", b"")
    with open(filepath, "wb") as f:
        f.write(png_bytes)


def load_png_as_numpy_rgba(filepath):
    """Load a PNG via Blender image API into top-to-bottom uint8 HxWx4 array."""
    img = bpy.data.images.load(filepath, check_existing=False)
    w, h = img.size[0], img.size[1]
    buf = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    bpy.data.images.remove(img)
    arr = buf.reshape((h, w, 4))
    # Flip vertically because Blender image pixels are bottom-to-top
    arr = arr[::-1, :, :]
    return np.clip(np.round(arr * 255.0), 0, 255).astype(np.uint8)


def dilate_rgba_png(filepath, iterations=12, alpha_threshold=16):
    """Bleed leaf/grass RGB color outward into transparent pixels to avoid dark mipmap edges in Unity."""
    arr = load_png_as_numpy_rgba(filepath)
    rgb = arr[:, :, :3].astype(np.int32)
    alpha = arr[:, :, 3]
    valid = alpha > alpha_threshold

    for _ in range(iterations):
        if valid.all():
            break
        # 4-neighbor average into invalid pixels
        sum_rgb = np.zeros_like(rgb)
        cnt = np.zeros(valid.shape, dtype=np.int32)

        # Up
        m = valid[:-1, :]
        sum_rgb[1:, :] += rgb[:-1, :] * m[:, :, None]
        cnt[1:, :] += m
        # Down
        m = valid[1:, :]
        sum_rgb[:-1, :] += rgb[1:, :] * m[:, :, None]
        cnt[:-1, :] += m
        # Left
        m = valid[:, :-1]
        sum_rgb[:, 1:] += rgb[:, :-1] * m[:, :, None]
        cnt[:, 1:] += m
        # Right
        m = valid[:, 1:]
        sum_rgb[:, :-1] += rgb[:, 1:] * m[:, :, None]
        cnt[:, :-1] += m

        fill = (~valid) & (cnt > 0)
        if not fill.any():
            break
        rgb[fill] = sum_rgb[fill] // cnt[fill, None]
        valid[fill] = True

    out = np.empty_like(arr)
    out[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[:, :, 3] = alpha
    write_png_numpy(filepath, out)


def make_solid_leaf_texture_copy(src_path, dst_path):
    """Create a temporary opaque dilated RGB version of foliage_*_albedo.png so procedural 3D leaves
    get authentic botanical leaf veining & texture across 100% of their sculpted silhouettes."""
    if not os.path.isfile(src_path):
        return None
    arr = load_png_as_numpy_rgba(src_path)
    rgb = arr[:, :, :3].astype(np.int32)
    alpha = arr[:, :, 3]
    valid = alpha > 40
    for _ in range(48):
        if valid.all():
            break
        sum_rgb = np.zeros_like(rgb)
        cnt = np.zeros(valid.shape, dtype=np.int32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            sy0 = max(0, -dy); sy1 = rgb.shape[0] - max(0, dy)
            ty0 = max(0, dy);  ty1 = rgb.shape[0] - max(0, -dy)
            sx0 = max(0, -dx); sx1 = rgb.shape[1] - max(0, dx)
            tx0 = max(0, dx);  tx1 = rgb.shape[1] - max(0, -dx)
            m = valid[sy0:sy1, sx0:sx1]
            sum_rgb[ty0:ty1, tx0:tx1] += rgb[sy0:sy1, sx0:sx1] * m[:, :, None]
            cnt[ty0:ty1, tx0:tx1] += m
        fill = (~valid) & (cnt > 0)
        if not fill.any():
            break
        rgb[fill] = sum_rgb[fill] // cnt[fill, None]
        valid[fill] = True

    out = np.empty_like(arr)
    out[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[:, :, 3] = 255
    write_png_numpy(dst_path, out)
    return dst_path


def count_tris(obj):
    if obj is None or obj.type != "MESH" or obj.data is None:
        return 0
    return sum(max(0, len(p.vertices) - 2) for p in obj.data.polygons)


def set_vertex_color_attribute(mesh, per_loop_rgba, attr_name="Col"):
    """Blender 5 safe corner color attribute writer (R = wind weight)."""
    try:
        if hasattr(mesh, "color_attributes"):
            if attr_name in mesh.color_attributes:
                mesh.color_attributes.remove(mesh.color_attributes[attr_name])
            attr = mesh.color_attributes.new(name=attr_name, type="BYTE_COLOR", domain="CORNER")
            flat = [c for rgba in per_loop_rgba for c in rgba]
            attr.data.foreach_set("color", flat)
            return
    except Exception:
        pass

    try:
        if hasattr(mesh, "vertex_colors"):
            vc = mesh.vertex_colors.new(name=attr_name)
            flat = [c for rgba in per_loop_rgba for c in rgba]
            vc.data.foreach_set("color", flat)
    except Exception:
        pass


def set_spherical_custom_normals(mesh, center, z_scale=1.0, up_bias=0.22):
    """Align canopy vertex normals radially outward from crown center for soft, volumetric foliage lighting."""
    verts = mesh.vertices
    if len(verts) == 0:
        return
    v_normals = []
    for v in verts:
        d = Vector((v.co.x - center.x, v.co.y - center.y, (v.co.z - center.z) * z_scale))
        if d.length_squared < 1e-6:
            d = Vector((0.0, 0.0, 1.0))
        else:
            d.normalize()
        d.z += up_bias
        d.normalize()
        v_normals.append(d)

    for poly in mesh.polygons:
        poly.use_smooth = True

    try:
        if hasattr(mesh, "use_auto_smooth"):
            mesh.use_auto_smooth = True
    except Exception:
        pass

    try:
        mesh.normals_split_custom_set_from_vertices(v_normals)
    except Exception:
        try:
            loop_normals = [v_normals[l.vertex_index] for l in mesh.loops]
            mesh.normals_split_custom_set(loop_normals)
        except Exception as ex:
            print(f"[WARN] Could not assign custom split normals on {mesh.name}: {ex}")


def export_fbx_objects(objs, filepath):
    """Export selected objects to FBX with Unity-ready axes, custom normals, and vertex colors."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]

    # Inspect supported export_scene.fbx kwargs defensively for Blender 5.3
    try:
        supported = set(bpy.ops.export_scene.fbx.get_rna_type().properties.keys())
    except Exception:
        supported = set()

    kwargs = {
        "filepath": filepath,
        "use_selection": True,
        "global_scale": 1.0,
        "apply_unit_scale": True,
        "apply_scale_options": "FBX_SCALE_ALL",
        "axis_forward": "Z",
        "axis_up": "Y",
        "bake_space_transform": True,
        "use_mesh_modifiers": True,
        "mesh_smooth_type": "FACE",
        "path_mode": "AUTO",
    }
    if "colors_type" in supported:
        kwargs["colors_type"] = "SRGB"
    if "use_custom_props" in supported:
        kwargs["use_custom_props"] = False

    # Filter strictly to supported properties if introspection succeeded
    if supported:
        kwargs = {k: v for k, v in kwargs.items() if k in supported}

    bpy.ops.export_scene.fbx(**kwargs)


# ---------------------------------------------------------------------------
# MATERIAL BUILDERS FOR ATLAS / BILLBOARD / PREVIEW RENDERS
# ---------------------------------------------------------------------------
def make_atlas_leaf_material(name, tex_path, tint=(1.0, 1.0, 1.0), hue_shift=0.0, sat_scale=1.0, roughness=0.58):
    """Material sampling existing foliage_* albedo multiplied by per-leaf vertex color variation."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if "Roughness" in bsdf.inputs:
        bsdf.inputs["Roughness"].default_value = roughness
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.25

    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"

    if tex_path and os.path.isfile(tex_path):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(tex_path, check_existing=True)

        hsv = nt.nodes.new("ShaderNodeHueSaturation")
        hsv.inputs["Hue"].default_value = 0.5 + hue_shift
        hsv.inputs["Saturation"].default_value = sat_scale
        hsv.inputs["Value"].default_value = 1.0
        nt.links.new(tex.outputs["Color"], hsv.inputs["Color"])

        mix_tint = nt.nodes.new("ShaderNodeMix")
        mix_tint.data_type = "RGBA"
        mix_tint.blend_type = "MULTIPLY"
        mix_tint.inputs["Factor"].default_value = 1.0
        nt.links.new(hsv.outputs["Color"], mix_tint.inputs[6])
        mix_tint.inputs[7].default_value = (tint[0], tint[1], tint[2], 1.0)

        mix_vc = nt.nodes.new("ShaderNodeMix")
        mix_vc.data_type = "RGBA"
        mix_vc.blend_type = "MULTIPLY"
        mix_vc.inputs["Factor"].default_value = 1.0
        nt.links.new(mix_tint.outputs[2], mix_vc.inputs[6])
        nt.links.new(vc.outputs["Color"], mix_vc.inputs[7])
        nt.links.new(mix_vc.outputs[2], bsdf.inputs["Base Color"])
    else:
        nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])

    return mat


def make_normal_bake_material():
    """Emission material outputting OpenGL tangent-space normal (N*0.5+0.5) for top-down orthographic normal atlas."""
    mat = bpy.data.materials.new("_AtlasNormalMat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    geo = nt.nodes.new("ShaderNodeNewGeometry")

    # Separate XYZ so we can boost normal tilt subtly and ensure +Z faces camera
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    mul_x = nt.nodes.new("ShaderNodeMath"); mul_x.operation = "MULTIPLY"; mul_x.inputs[1].default_value = 0.5
    add_x = nt.nodes.new("ShaderNodeMath"); add_x.operation = "ADD";      add_x.inputs[1].default_value = 0.5
    mul_y = nt.nodes.new("ShaderNodeMath"); mul_y.operation = "MULTIPLY"; mul_y.inputs[1].default_value = 0.5
    add_y = nt.nodes.new("ShaderNodeMath"); add_y.operation = "ADD";      add_y.inputs[1].default_value = 0.5
    abs_z = nt.nodes.new("ShaderNodeMath"); abs_z.operation = "ABSOLUTE"
    mul_z = nt.nodes.new("ShaderNodeMath"); mul_z.operation = "MULTIPLY"; mul_z.inputs[1].default_value = 0.5
    add_z = nt.nodes.new("ShaderNodeMath"); add_z.operation = "ADD";      add_z.inputs[1].default_value = 0.5

    nt.links.new(geo.outputs["Normal"], sep.inputs["Vector"])
    nt.links.new(sep.outputs["X"], mul_x.inputs[0]); nt.links.new(mul_x.outputs["Value"], add_x.inputs[0])
    nt.links.new(sep.outputs["Y"], mul_y.inputs[0]); nt.links.new(mul_y.outputs["Value"], add_y.inputs[0])
    nt.links.new(sep.outputs["Z"], abs_z.inputs[0]); nt.links.new(abs_z.outputs["Value"], mul_z.inputs[0]); nt.links.new(mul_z.outputs["Value"], add_z.inputs[0])

    nt.links.new(add_x.outputs["Value"], comb.inputs["X"])
    nt.links.new(add_y.outputs["Value"], comb.inputs["Y"])
    nt.links.new(add_z.outputs["Value"], comb.inputs["Z"])

    nt.links.new(comb.outputs["Vector"], em.inputs["Color"])
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def make_tree_bark_material(name="Bark"):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    if "Roughness" in bsdf.inputs:
        bsdf.inputs["Roughness"].default_value = 0.88

    if os.path.isfile(BARK_ALBEDO_PATH):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(BARK_ALBEDO_PATH, check_existing=True)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (0.28, 0.22, 0.17, 1.0)

    if os.path.isfile(BARK_NORMAL_PATH):
        ntex = nt.nodes.new("ShaderNodeTexImage")
        ntex.image = bpy.data.images.load(BARK_NORMAL_PATH, check_existing=True)
        try:
            ntex.image.colorspace_settings.name = "Non-Color"
        except Exception:
            pass
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.9
        nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def make_alpha_card_material(name, albedo_path, normal_path=None, roughness=0.72, cutoff=0.45, use_vertex_ao=False):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    if "Roughness" in bsdf.inputs:
        bsdf.inputs["Roughness"].default_value = roughness
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.18

    if albedo_path and os.path.isfile(albedo_path):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(albedo_path, check_existing=True)

        if use_vertex_ao:
            # Multiply albedo by Vertex Color G channel (canopy interior AO: 0.55 interior -> 1.0 outer)
            vc = nt.nodes.new("ShaderNodeVertexColor")
            vc.layer_name = "Col"
            try:
                sep = nt.nodes.new("ShaderNodeSeparateColor")
                nt.links.new(vc.outputs["Color"], sep.inputs["Color"])
                g_out = sep.outputs["Green"]
            except Exception:
                sep = nt.nodes.new("ShaderNodeSeparateRGB")
                nt.links.new(vc.outputs["Color"], sep.inputs["Image"])
                g_out = sep.outputs["G"]

            # Recover stored 0.55..1.0 scalar from BYTE_COLOR sRGB->Linear decode
            pow_node = nt.nodes.new("ShaderNodeMath")
            pow_node.operation = "POWER"
            pow_node.inputs[1].default_value = 0.4545
            nt.links.new(g_out, pow_node.inputs[0])

            try:
                comb = nt.nodes.new("ShaderNodeCombineColor")
                nt.links.new(pow_node.outputs["Value"], comb.inputs["Red"])
                nt.links.new(pow_node.outputs["Value"], comb.inputs["Green"])
                nt.links.new(pow_node.outputs["Value"], comb.inputs["Blue"])
                ao_rgb_out = comb.outputs["Color"]
            except Exception:
                comb = nt.nodes.new("ShaderNodeCombineRGB")
                nt.links.new(pow_node.outputs["Value"], comb.inputs["R"])
                nt.links.new(pow_node.outputs["Value"], comb.inputs["G"])
                nt.links.new(pow_node.outputs["Value"], comb.inputs["B"])
                ao_rgb_out = comb.outputs["Image"]

            mix_ao = nt.nodes.new("ShaderNodeMix")
            mix_ao.data_type = "RGBA"
            mix_ao.blend_type = "MULTIPLY"
            mix_ao.inputs["Factor"].default_value = 1.0
            nt.links.new(tex.outputs["Color"], mix_ao.inputs[6])
            nt.links.new(ao_rgb_out, mix_ao.inputs[7])
            nt.links.new(mix_ao.outputs[2], bsdf.inputs["Base Color"])
        else:
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

        # Hard alpha clip via Greater Than math node so EEVEE/Cycles renders match Unity AlphaClip
        gt = nt.nodes.new("ShaderNodeMath")
        gt.operation = "GREATER_THAN"
        gt.inputs[1].default_value = cutoff
        nt.links.new(tex.outputs["Alpha"], gt.inputs[0])
        if "Alpha" in bsdf.inputs:
            nt.links.new(gt.outputs["Value"], bsdf.inputs["Alpha"])

    if normal_path and os.path.isfile(normal_path):
        ntex = nt.nodes.new("ShaderNodeTexImage")
        ntex.image = bpy.data.images.load(normal_path, check_existing=True)
        try:
            ntex.image.colorspace_settings.name = "Non-Color"
        except Exception:
            pass
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.7
        nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    # Blender 4/5 safe alpha clip settings
    try:
        if hasattr(mat, "blend_method"):
            mat.blend_method = "CLIP"
        if hasattr(mat, "shadow_method"):
            mat.shadow_method = "CLIP"
        if hasattr(mat, "alpha_threshold"):
            mat.alpha_threshold = cutoff
        if hasattr(mat, "surface_render_method"):
            mat.surface_render_method = "DITHERED"
    except Exception:
        pass
    mat.use_backface_culling = False
    return mat


# ---------------------------------------------------------------------------
# STEP 1: PROCEDURAL 3D LEAF CLUSTER ATLAS (1024x1024 Albedo + Normal)
# ---------------------------------------------------------------------------
def add_3d_twig(bm, uv_layer, col_layer, pts, r0, r1, segs=6, color=(0.30, 0.22, 0.14, 1.0)):
    rings = []
    n = len(pts)
    for i, p in enumerate(pts):
        t = i / max(1, n - 1)
        r = r0 * (1.0 - t) + r1 * t
        if i == 0:
            tan = (pts[1] - pts[0]).normalized()
        elif i == n - 1:
            tan = (pts[-1] - pts[-2]).normalized()
        else:
            tan = (pts[i + 1] - pts[i - 1]).normalized()
        up = Vector((0, 0, 1)) if abs(tan.z) < 0.92 else Vector((1, 0, 0))
        side = tan.cross(up).normalized()
        up2 = side.cross(tan).normalized()
        ring = []
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            v = bm.verts.new(p + (side * math.cos(a) + up2 * math.sin(a)) * r)
            ring.append(v)
        rings.append(ring)

    for i in range(n - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            try:
                f = bm.faces.new((rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]))
                f.smooth = True
                for lp in f.loops:
                    lp[uv_layer].uv = (0.5, 0.5)
                    lp[col_layer] = color
            except ValueError:
                pass


def add_3d_platanus_leaf(bm, uv_layer, col_layer, origin, angle_z, scale, pitch, roll, color_rgba, rng):
    """Add a sculpted 3D 5-lobed Istanbul Cinar (Platanus) leaf with midrib ridge & subtle cupping."""
    # Outline points around center (stem at (0,0), central lobe tip at (0, 1.0))
    outline = [
        (0.00, 0.00, 0.00),
        (-0.22, -0.05, 0.015), (-0.48, 0.02, 0.025), (-0.64, 0.14, 0.02),
        (-0.52, 0.24, 0.012), (-0.82, 0.36, 0.032), (-0.62, 0.48, 0.018),
        (-0.76, 0.62, 0.028), (-0.44, 0.56, 0.014), (-0.54, 0.78, 0.030),
        (-0.28, 0.72, 0.014), (-0.18, 0.88, 0.024), (0.00, 1.06, 0.010),
        (0.18, 0.88, 0.024), (0.28, 0.72, 0.014), (0.54, 0.78, 0.030),
        (0.44, 0.56, 0.014), (0.76, 0.62, 0.028), (0.62, 0.48, 0.018),
        (0.82, 0.36, 0.032), (0.52, 0.24, 0.012), (0.64, 0.14, 0.02),
        (0.48, 0.02, 0.025), (0.22, -0.05, 0.015),
    ]
    rot = Euler((pitch, roll, angle_z), "XYZ").to_matrix()

    def xf(lx, ly, lz):
        # Subtle V-crease along veins + downward tip droop for strong normal map relief
        crease = abs(lx) * 0.10 - (ly - 0.35) ** 2 * 0.06
        p = Vector((lx, ly, lz + crease)) * scale
        return origin + (rot @ p)

    center_v = bm.verts.new(xf(0.0, 0.36, -0.035))
    rim_vs = [bm.verts.new(xf(x, y, z)) for (x, y, z) in outline]

    u_off = rng.uniform(0.12, 0.52)
    v_off = rng.uniform(0.12, 0.52)
    uv_scale = 0.32

    m = len(rim_vs)
    for i in range(m):
        v1 = rim_vs[i]
        v2 = rim_vs[(i + 1) % m]
        try:
            f = bm.faces.new((center_v, v1, v2))
            f.smooth = True
            p0 = (0.0, 0.36)
            p1 = (outline[i][0], outline[i][1])
            p2 = (outline[(i + 1) % m][0], outline[(i + 1) % m][1])
            for lp, (px, py) in zip(f.loops, (p0, p1, p2)):
                lp[uv_layer].uv = (
                    max(0.02, min(0.98, u_off + (px * 0.5 + 0.5) * uv_scale)),
                    max(0.02, min(0.98, v_off + py * uv_scale)),
                )
                lp[col_layer] = color_rgba
        except ValueError:
            pass


def add_3d_cypress_frond(bm, uv_layer, col_layer, origin, angle_z, length, width, pitch, roll, color_rgba, rng):
    """Add a feathery 3D cypress scale-leaf frondlet with ribbed scale segments."""
    rot = Euler((pitch, roll, angle_z), "XYZ").to_matrix()
    u_off = rng.uniform(0.15, 0.55)
    v_off = rng.uniform(0.15, 0.55)

    # Central feathered plume + side scale leaflets
    segs = 6
    prev_l = prev_c = prev_r = None
    for i in range(segs + 1):
        t = i / segs
        w = width * math.sin(max(0.05, t * math.pi)) * (1.15 - 0.45 * t)
        arch = math.sin(t * math.pi) * 0.045 * length
        y = t * length
        # Slight serrated scale bump
        bump = 0.012 * length * (1.0 if i % 2 == 0 else -0.4)
        vc = bm.verts.new(origin + (rot @ Vector((0.0, y, arch + 0.015 * length))))
        vl = bm.verts.new(origin + (rot @ Vector((-w, y - 0.03 * length, arch + bump))))
        vr = bm.verts.new(origin + (rot @ Vector((w, y - 0.03 * length, arch + bump))))
        if prev_c is not None:
            for tri in ((prev_c, prev_l, vl, vc), (prev_c, vc, vr, prev_r)):
                try:
                    f = bm.faces.new(tri)
                    f.smooth = True
                    for lp in f.loops:
                        lp[uv_layer].uv = (u_off + rng.uniform(-0.08, 0.08), v_off + t * 0.25)
                        lp[col_layer] = color_rgba
                except ValueError:
                    pass
        prev_l, prev_c, prev_r = vl, vc, vr


def add_3d_pine_needle_rosette(bm, uv_layer, col_layer, origin, n_needles, radius, color_rgba, rng):
    """Add a 3D radiating spray of slender Mediterranean stone-pine needles."""
    u_base = rng.uniform(0.15, 0.65)
    v_base = rng.uniform(0.15, 0.65)
    for k in range(n_needles):
        ang = (2.0 * math.pi * k / n_needles) + rng.uniform(-0.14, 0.14)
        nlen = radius * rng.uniform(0.76, 1.15)
        nw = radius * rng.uniform(0.055, 0.085)
        lift = rng.uniform(0.04, 0.16) * radius
        ca, sa = math.cos(ang), math.sin(ang)
        fwd = Vector((ca, sa, 0.0))
        side = Vector((-sa, ca, 0.0))

        # 2-segment tapered curved needle blade
        p0 = origin + fwd * (radius * 0.06)
        p1 = origin + fwd * (nlen * 0.55) + Vector((0, 0, lift))
        p2 = origin + fwd * nlen + Vector((0, 0, lift * 0.35))

        v0l = bm.verts.new(p0 - side * (nw * 0.6))
        v0r = bm.verts.new(p0 + side * (nw * 0.6))
        v1l = bm.verts.new(p1 - side * nw)
        v1r = bm.verts.new(p1 + side * nw)
        v2  = bm.verts.new(p2)

        shade = rng.uniform(0.84, 1.16)
        col = (
            min(1.0, color_rgba[0] * shade),
            min(1.0, color_rgba[1] * shade),
            min(1.0, color_rgba[2] * shade),
            1.0,
        )
        for verts in ((v0l, v0r, v1r, v1l), (v1l, v1r, v2)):
            try:
                f = bm.faces.new(verts)
                f.smooth = True
                for lp in f.loops:
                    lp[uv_layer].uv = (u_base + rng.uniform(-0.08, 0.08), v_base + rng.uniform(-0.08, 0.08))
                    lp[col_layer] = col
            except ValueError:
                pass


def build_leaf_atlas_quadrant_cinar(cx, cy, seed, mat, dry=False):
    rng = random.Random(seed)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Col")

    # Central woody stem + 2 side twigs
    stem = [Vector((cx, cy - 0.38, -0.02)), Vector((cx - 0.02, cy - 0.10, 0.0)), Vector((cx + 0.02, cy + 0.16, 0.01)), Vector((cx, cy + 0.34, 0.02))]
    add_3d_twig(bm, uv_layer, col_layer, stem, 0.018, 0.006, 6, (0.38, 0.28, 0.18, 1.0))
    add_3d_twig(bm, uv_layer, col_layer, [stem[1], Vector((cx - 0.22, cy + 0.04, 0.01)), Vector((cx - 0.32, cy + 0.18, 0.02))], 0.011, 0.005, 5, (0.36, 0.27, 0.17, 1.0))
    add_3d_twig(bm, uv_layer, col_layer, [stem[1], Vector((cx + 0.20, cy + 0.02, 0.01)), Vector((cx + 0.30, cy + 0.16, 0.02))], 0.011, 0.005, 5, (0.36, 0.27, 0.17, 1.0))

    # 30 procedural 5-lobed leaves clustered densely into an organic spray with breathing gaps
    n_leaves = 28 if dry else 32
    for i in range(n_leaves):
        ring = 0 if i < 10 else (1 if i < 22 else 2)
        if ring == 0:
            r = rng.uniform(0.02, 0.16)
            sc = rng.uniform(0.15, 0.21)
            z = rng.uniform(0.05, 0.11)
        elif ring == 1:
            r = rng.uniform(0.14, 0.27)
            sc = rng.uniform(0.14, 0.19)
            z = rng.uniform(0.02, 0.07)
        else:
            r = rng.uniform(0.24, 0.34)
            sc = rng.uniform(0.11, 0.16)
            z = rng.uniform(0.00, 0.04)

        ang = (2.0 * math.pi * (i + rng.uniform(-0.35, 0.35)) / max(8, n_leaves / 3.0)) + ring * 0.9
        lx = cx + math.cos(ang) * r
        ly = cy + math.sin(ang) * r
        leaf_ang = ang - math.pi * 0.5 + rng.uniform(-0.45, 0.45)
        pitch = rng.uniform(-0.32, 0.32)
        roll = rng.uniform(-0.32, 0.32)

        if dry:
            # Muted late-summer olive-brown plane cluster (~sRGB 112,104,58), +-8% natural variation
            val = rng.uniform(0.92, 1.08)
            col = (
                min(1.0, 0.56 * val + rng.uniform(-0.03, 0.03)),
                min(1.0, 0.51 * val + rng.uniform(-0.03, 0.03)),
                min(1.0, 0.25 * val + rng.uniform(-0.02, 0.02)),
                1.0,
            )
        else:
            # Authentic Istanbul summer Cinar olive-green (~sRGB 74,98,44), +-8% natural variation
            val = rng.uniform(0.92, 1.08)
            col = (
                min(1.0, 0.36 * val + rng.uniform(-0.025, 0.025)),
                min(1.0, 0.49 * val + rng.uniform(-0.025, 0.025)),
                min(1.0, 0.22 * val + rng.uniform(-0.020, 0.020)),
                1.0,
            )

        add_3d_platanus_leaf(bm, uv_layer, col_layer, Vector((lx, ly, z)), leaf_ang, sc, pitch, roll, col, rng)

    mesh = bpy.data.meshes.new(f"AtlasCinar_{'Dry' if dry else 'Green'}")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def build_leaf_atlas_quadrant_cypress(cx, cy, seed, mat):
    rng = random.Random(seed)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Col")

    # Upright cypress main shoot + branching scale twigs
    stem = [Vector((cx, cy - 0.40, -0.02)), Vector((cx - 0.01, cy - 0.12, 0.0)), Vector((cx + 0.01, cy + 0.18, 0.01)), Vector((cx, cy + 0.38, 0.02))]
    add_3d_twig(bm, uv_layer, col_layer, stem, 0.016, 0.005, 6, (0.34, 0.24, 0.16, 1.0))

    # 36 layered upward-fanning feathery cypress fronds
    for i in range(36):
        t = i / 35.0
        y_base = cy - 0.36 + t * 0.56
        side_sign = -1.0 if (i % 2 == 0) else 1.0
        spread_x = side_sign * rng.uniform(0.02, 0.22) * (1.1 - 0.65 * t)
        if i % 3 == 0:
            spread_x *= 0.25
        z = rng.uniform(0.0, 0.09) + (1.0 - abs(spread_x) * 3.0) * 0.02
        frond_len = rng.uniform(0.20, 0.34) * (1.05 - 0.35 * t)
        frond_w = rng.uniform(0.045, 0.078)
        ang = -side_sign * rng.uniform(0.14, 0.58) + rng.uniform(-0.10, 0.10)
        pitch = rng.uniform(-0.22, 0.28)
        roll = rng.uniform(-0.28, 0.28)

        val = rng.uniform(0.92, 1.08)
        col = (
            min(1.0, 0.22 * val + rng.uniform(-0.02, 0.02)),
            min(1.0, 0.38 * val + rng.uniform(-0.02, 0.02)),
            min(1.0, 0.26 * val + rng.uniform(-0.02, 0.02)),
            1.0,
        )
        add_3d_cypress_frond(bm, uv_layer, col_layer, Vector((cx + spread_x, y_base, z)), ang, frond_len, frond_w, pitch, roll, col, rng)

    mesh = bpy.data.meshes.new("AtlasCypress")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def build_leaf_atlas_quadrant_pine(cx, cy, seed, mat):
    rng = random.Random(seed)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Col")

    # Forked pine branchlet supporting needle rosettes
    add_3d_twig(bm, uv_layer, col_layer, [Vector((cx, cy - 0.34, -0.02)), Vector((cx, cy - 0.05, 0.0)), Vector((cx - 0.18, cy + 0.18, 0.01))], 0.018, 0.008, 6, (0.36, 0.23, 0.14, 1.0))
    add_3d_twig(bm, uv_layer, col_layer, [Vector((cx, cy - 0.05, 0.0)), Vector((cx + 0.18, cy + 0.16, 0.01))], 0.013, 0.008, 5, (0.36, 0.23, 0.14, 1.0))

    # 24 radiating needle rosettes (each with 18–22 3D needles -> lush stone-pine cluster!)
    centers = [
        (0.00, 0.02, 0.06, 0.22),
        (-0.20, 0.16, 0.05, 0.20),
        (0.20, 0.15, 0.05, 0.20),
        (-0.22, -0.10, 0.03, 0.19),
        (0.22, -0.10, 0.03, 0.19),
        (0.00, 0.24, 0.04, 0.20),
        (0.00, -0.20, 0.02, 0.18),
    ]
    # Add 17 smaller satellite rosettes for dense natural Mediterranean umbrella pine texture
    for i in range(17):
        ang = 2.0 * math.pi * i / 17.0 + rng.uniform(-0.18, 0.18)
        rr = rng.uniform(0.08, 0.29)
        centers.append((math.cos(ang) * rr, math.sin(ang) * rr, rng.uniform(0.01, 0.09), rng.uniform(0.13, 0.18)))

    for ox, oy, oz, rad in centers:
        val = rng.uniform(0.92, 1.08)
        col = (
            min(1.0, 0.28 * val + rng.uniform(-0.02, 0.02)),
            min(1.0, 0.44 * val + rng.uniform(-0.02, 0.02)),
            min(1.0, 0.28 * val + rng.uniform(-0.02, 0.02)),
            1.0,
        )
        add_3d_pine_needle_rosette(bm, uv_layer, col_layer, Vector((cx + ox, cy + oy, oz)), rng.randint(16, 22), rad, col, rng)

    mesh = bpy.data.meshes.new("AtlasPine")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def generate_leaf_atlas_textures():
    """Render 1024x1024 TR_LeafAtlas_Albedo.png and TR_LeafAtlas_Normal.png from 3D procedural clusters."""
    print("\n--- [1/5] Generating TR_LeafAtlas_Albedo.png & TR_LeafAtlas_Normal.png (1024x1024) ---")

    # Prepare opaque dilated copies of existing foliage_* textures in blend_sources temp area?
    # Better: keep them in /tmp? NO, rule says avoid tmp! Let's read foliage_* directly and only if needed,
    # actually we can create temporary in-memory bpy.data.images from numpy without writing any temp files!
    def load_solid_bpy_image(name, src_path):
        if not os.path.isfile(src_path):
            return None
        arr = load_png_as_numpy_rgba(src_path)
        rgb = arr[:, :, :3].astype(np.int32)
        alpha = arr[:, :, 3]
        # Keep only green foliage pixels (exclude transparent gaps & dark brown twig pixels so leaf blades stay clean)
        valid = (alpha > 80) & (rgb[:, :, 1] > rgb[:, :, 0] + 6) & (rgb[:, :, 1] > 45)
        if not valid.any():
            valid = alpha > 40
        for _ in range(64):
            if valid.all():
                break
            sum_rgb = np.zeros_like(rgb)
            cnt = np.zeros(valid.shape, dtype=np.int32)
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                sy0 = max(0, -dy); sy1 = rgb.shape[0] - max(0, dy)
                ty0 = max(0, dy);  ty1 = rgb.shape[0] - max(0, -dy)
                sx0 = max(0, -dx); sx1 = rgb.shape[1] - max(0, dx)
                tx0 = max(0, dx);  tx1 = rgb.shape[1] - max(0, -dx)
                m = valid[sy0:sy1, sx0:sx1]
                sum_rgb[ty0:ty1, tx0:tx1] += rgb[sy0:sy1, sx0:sx1] * m[:, :, None]
                cnt[ty0:ty1, tx0:tx1] += m
            fill = (~valid) & (cnt > 0)
            if not fill.any():
                break
            rgb[fill] = sum_rgb[fill] // cnt[fill, None]
            valid[fill] = True
        h, w = rgb.shape[0], rgb.shape[1]
        img = bpy.data.images.new(name, width=w, height=h, alpha=False)
        out = np.ones((h, w, 4), dtype=np.float32)
        out[:, :, :3] = np.clip(rgb[::-1, :, :], 0, 255) / 255.0
        img.pixels.foreach_set(out.ravel())
        img.pack()
        return img

    def make_leaf_mat_from_img(name, img, tint=(1.0, 1.0, 1.0), hue_shift=0.0, sat_scale=1.0):
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        if "Roughness" in bsdf.inputs:
            bsdf.inputs["Roughness"].default_value = 0.62
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.20

        vc = nt.nodes.new("ShaderNodeVertexColor")
        vc.layer_name = "Col"

        if img is not None:
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            hsv = nt.nodes.new("ShaderNodeHueSaturation")
            hsv.inputs["Hue"].default_value = 0.5 + hue_shift
            hsv.inputs["Saturation"].default_value = sat_scale
            hsv.inputs["Value"].default_value = 1.05
            nt.links.new(tex.outputs["Color"], hsv.inputs["Color"])

            # Blend texture detail (55%) with vertex-color botanical variation
            mix_vc = nt.nodes.new("ShaderNodeMix")
            mix_vc.data_type = "RGBA"
            mix_vc.blend_type = "MULTIPLY"
            mix_vc.inputs["Factor"].default_value = 0.85
            nt.links.new(hsv.outputs["Color"], mix_vc.inputs[6])
            nt.links.new(vc.outputs["Color"], mix_vc.inputs[7])

            mix_t = nt.nodes.new("ShaderNodeMix")
            mix_t.data_type = "RGBA"
            mix_t.blend_type = "MULTIPLY"
            mix_t.inputs["Factor"].default_value = 1.0
            nt.links.new(mix_vc.outputs[2], mix_t.inputs[6])
            mix_t.inputs[7].default_value = (tint[0], tint[1], tint[2], 1.0)
            nt.links.new(mix_t.outputs[2], bsdf.inputs["Base Color"])
        else:
            nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
        return mat

    clear_scene()
    scene = bpy.context.scene

    img_plane = load_solid_bpy_image("_SolidPlane", FOLIAGE_PLANE_PATH)
    img_cypress = load_solid_bpy_image("_SolidCypress", FOLIAGE_CYPRESS_PATH)
    img_pine = load_solid_bpy_image("_SolidPine", FOLIAGE_PINE_PATH)

    mat_cinar_g = make_leaf_mat_from_img("_AtlasCinarGreen", img_plane, tint=(0.82, 0.86, 0.72), hue_shift=-0.02, sat_scale=0.65)
    mat_cinar_d = make_leaf_mat_from_img("_AtlasCinarDry", img_plane, tint=(0.94, 0.84, 0.58), hue_shift=-0.05, sat_scale=0.58)
    mat_cypress = make_leaf_mat_from_img("_AtlasCypress", img_cypress, tint=(0.68, 0.80, 0.78), hue_shift=0.03, sat_scale=0.68)
    mat_pine    = make_leaf_mat_from_img("_AtlasPine", img_pine, tint=(0.72, 0.84, 0.78), hue_shift=0.02, sat_scale=0.68)

    # 2x2 quadrants centered at (-0.5, +0.5), (+0.5, +0.5), (-0.5, -0.5), (+0.5, -0.5)
    objs = [
        build_leaf_atlas_quadrant_cinar(-0.5,  0.5, seed=101, mat=mat_cinar_g, dry=False),
        build_leaf_atlas_quadrant_cypress(0.5, 0.5, seed=202, mat=mat_cypress),
        build_leaf_atlas_quadrant_pine(-0.5,  -0.5, seed=303, mat=mat_pine),
        build_leaf_atlas_quadrant_cinar(0.5,  -0.5, seed=404, mat=mat_cinar_d, dry=True),
    ]

    # Top-down orthographic camera covering X in [-1, 1], Y in [-1, 1]
    bpy.ops.object.camera_add(location=(0.0, 0.0, 4.0), rotation=(0.0, 0.0, 0.0))
    cam = bpy.context.active_object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 2.0
    cam.data.clip_start = 0.1
    cam.data.clip_end = 20.0
    scene.camera = cam

    # Soft bright daylight for clean Albedo capture (even lighting without harsh black shadows)
    world = bpy.data.worlds.new("AtlasWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (1.0, 1.0, 1.0, 1.0)
        bg.inputs[1].default_value = 0.95

    bpy.ops.object.light_add(type="SUN", location=(1.0, 1.0, 5.0), rotation=(math.radians(14), math.radians(-10), 0.0))
    sun_top = bpy.context.active_object
    sun_top.data.energy = 1.45
    if hasattr(sun_top.data, "use_shadow"):
        sun_top.data.use_shadow = False  # Clean shadow-free Albedo map (Unity handles real-time shadows!)

    configure_render_base(scene, 1024, 1024, transparent=True, view_transform="Standard", samples=16)
    scene.render.filepath = LEAF_ATLAS_ALBEDO
    bpy.ops.render.render(write_still=True)

    # Calibrate each 2x2 atlas quadrant to natural Istanbul summer sRGB targets + 10% edge darkening
    arr = load_png_as_numpy_rgba(LEAF_ATLAS_ALBEDO)
    f_rgb = arr[:, :, :3].astype(np.float32)
    alpha = arr[:, :, 3]
    quad_targets = [
        ("Cinar_Green(TL)", 0, 512, 0, 512,   (74.0,  98.0, 44.0), 0.65),
        ("Selvi(TR)",       0, 512, 512, 1024,(38.0,  62.0, 40.0), 0.78),
        ("FistikCami(BL)",  512, 1024, 0, 512,(52.0,  78.0, 48.0), 0.78),
        ("Cinar_Dry(BR)",   512, 1024, 512, 1024, (112.0, 104.0, 58.0), 0.68),
    ]
    yy, xx = np.mgrid[0:512, 0:512].astype(np.float32)
    r_norm = np.clip(np.hypot((xx - 255.5) / 256.0, (yy - 255.5) / 256.0), 0.0, 1.0)
    edge_darken = (1.0 - 0.10 * (r_norm ** 1.35))[:, :, None]  # 1.0 at center -> 0.90 at quadrant edge

    for qname, y0, y1, x0, x1, target_rgb, sat_keep in quad_targets:
        q_rgb = f_rgb[y0:y1, x0:x1, :]
        q_a = alpha[y0:y1, x0:x1]
        mask = q_a > 128
        if mask.any():
            # Softly reduce chroma saturation while preserving natural botanical variation
            luma = (0.299 * q_rgb[:, :, 0] + 0.587 * q_rgb[:, :, 1] + 0.114 * q_rgb[:, :, 2])[:, :, None]
            q_rgb = luma + (q_rgb - luma) * sat_keep
            # Match quadrant mean sRGB accurately to target botanical color
            cur_mean = q_rgb[mask].mean(axis=0)
            scale = np.array(target_rgb, dtype=np.float32) / np.maximum(cur_mean, 1.0)
            q_rgb = q_rgb * scale[None, None, :]
            # Apply 10% subtle darkening toward card borders for softer alpha-card depth
            q_rgb = q_rgb * edge_darken
            # Compensate mean after edge darkening so cluster average stays right on target
            post_mean = q_rgb[mask].mean(axis=0)
            corr = np.array(target_rgb, dtype=np.float32) / np.maximum(post_mean, 1.0)
            q_rgb = np.clip(q_rgb * corr[None, None, :], 0.0, 255.0)
            f_rgb[y0:y1, x0:x1, :] = q_rgb
            final_mean = q_rgb[mask].mean(axis=0)
            print(f"    Atlas {qname:16s} mean sRGB = ({final_mean[0]:.1f}, {final_mean[1]:.1f}, {final_mean[2]:.1f})")

    calibrated = np.empty_like(arr)
    calibrated[:, :, :3] = np.clip(np.round(f_rgb), 0, 255).astype(np.uint8)
    calibrated[:, :, 3] = alpha
    write_png_numpy(LEAF_ATLAS_ALBEDO, calibrated)

    dilate_rgba_png(LEAF_ATLAS_ALBEDO, iterations=14)
    print(f"  Rendered + calibrated + dilated: {LEAF_ATLAS_ALBEDO}")

    # Render exact aligned Tangent-Space Normal Map (1024x1024 RGB, display_device='None' -> exact 128,128,255 bg)
    norm_mat = make_normal_bake_material()
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(norm_mat)

    if bg:
        bg.inputs[0].default_value = (0.5, 0.5, 1.0, 1.0)
        bg.inputs[1].default_value = 1.0

    configure_render_base(scene, 1024, 1024, transparent=True, view_transform="Raw", samples=8, raw_linear=True)
    scene.render.filepath = LEAF_ATLAS_NORMAL
    bpy.ops.render.render(write_still=True)
    # Composite neutral tangent-space normal (128, 128, 255) into transparent background and save crisp RGB PNG
    n_rgba = load_png_as_numpy_rgba(LEAF_ATLAS_NORMAL)
    n_alpha = (n_rgba[:, :, 3:4].astype(np.float32) / 255.0)
    flat_n = np.array([128.0, 128.0, 255.0], dtype=np.float32)
    n_rgb = np.clip(np.round(n_rgba[:, :, :3].astype(np.float32) * n_alpha + flat_n * (1.0 - n_alpha)), 0, 255).astype(np.uint8)
    write_png_numpy(LEAF_ATLAS_NORMAL, n_rgb)
    print(f"  Rendered normal map: {LEAF_ATLAS_NORMAL} (corner pixel={tuple(int(x) for x in n_rgb[0, 0])}, center={tuple(int(x) for x in n_rgb[256, 256])})")


# ---------------------------------------------------------------------------
# STEP 2: PROCEDURAL 3D GRASS TUFT ATLAS (512x512 RGBA, 4 variations)
# ---------------------------------------------------------------------------
def add_grass_blade(bm, col_layer, base_pos, height, width, lean_x, lean_y, curve, col_bot, col_top, min_x, max_x):
    segs = 5
    prev_l = prev_r = None
    prev_col = None
    for i in range(segs + 1):
        t = i / segs
        w = width * (1.0 - t ** 1.15)
        bend = (t * t) * curve
        px = max(min_x, min(max_x, base_pos.x + lean_x * t + lean_x * bend))
        py = base_pos.y + lean_y * t + lean_y * bend
        pz = base_pos.z + height * t - 0.12 * height * bend
        pos = Vector((px, py, pz))
        col = tuple(col_bot[c] * (1.0 - t) + col_top[c] * t for c in range(4))
        if i == segs:
            vt = bm.verts.new(pos)
            try:
                f = bm.faces.new((prev_l, prev_r, vt))
                f.smooth = True
                for lp, c in zip(f.loops, (prev_col, prev_col, col)):
                    lp[col_layer] = c
            except ValueError:
                pass
        else:
            vl = bm.verts.new(pos + Vector((-w * 0.5, 0.0, 0.0)))
            vr = bm.verts.new(pos + Vector((w * 0.5, 0.0, 0.0)))
            if prev_l is not None:
                try:
                    f = bm.faces.new((prev_l, prev_r, vr, vl))
                    f.smooth = True
                    for lp, c in zip(f.loops, (prev_col, prev_col, col, col)):
                        lp[col_layer] = c
                except ValueError:
                    pass
            prev_l, prev_r = vl, vr
            prev_col = col


def generate_grass_atlas_texture():
    """Render 512x512 RGBA TR_GrassAtlas.png with 4 distinct 3D Mediterranean grass tufts in a 2x2 grid."""
    print("\n--- [2/5] Generating TR_GrassAtlas.png (512x512 RGBA, 4 tufts) ---")
    clear_scene()
    scene = bpy.context.scene

    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Col")

    # 4 strictly separated quadrants in XZ plane: X in [-1, 1], Z in [-1, 1]
    tuft_specs = [
        # (cx, cz_base, min_x, max_x, n_blades, h_min, h_max, spread, seed, bot_rgb, top_rgb)
        (-0.5,  0.03, -0.95, -0.05, 22, 0.52, 0.86, 0.28, 501, (0.14, 0.27, 0.08, 1.0), (0.38, 0.58, 0.18, 1.0)),  # TL lush meadow
        ( 0.5,  0.03,  0.05,  0.95, 20, 0.56, 0.88, 0.29, 502, (0.16, 0.28, 0.09, 1.0), (0.48, 0.60, 0.21, 1.0)),  # TR warm park rye
        (-0.5, -0.97, -0.95, -0.05, 26, 0.44, 0.78, 0.30, 503, (0.12, 0.25, 0.08, 1.0), (0.33, 0.54, 0.16, 1.0)),  # BL dense lawn
        ( 0.5, -0.97,  0.05,  0.95, 19, 0.48, 0.84, 0.29, 504, (0.18, 0.27, 0.10, 1.0), (0.55, 0.57, 0.23, 1.0)),  # BR sun-kissed tips
    ]

    for cx, cz_base, min_x, max_x, n_blades, h_min, h_max, spread, seed, bot_c, top_c in tuft_specs:
        rng = random.Random(seed)
        for i in range(n_blades):
            u = (i / max(1, n_blades - 1)) * 2.0 - 1.0
            bx = cx + u * (spread * 0.52) + rng.uniform(-0.03, 0.03)
            by = rng.uniform(-0.08, 0.08)
            h = rng.uniform(h_min, h_max) * (1.0 - 0.20 * abs(u))
            w = rng.uniform(0.034, 0.058)
            lean_x = u * rng.uniform(0.10, 0.20) + rng.uniform(-0.04, 0.04)
            lean_y = rng.uniform(-0.08, 0.08)
            curve = rng.uniform(0.32, 0.72)
            tint = rng.uniform(0.84, 1.16)
            cb = (min(1.0, bot_c[0] * tint), min(1.0, bot_c[1] * tint), min(1.0, bot_c[2] * tint), 1.0)
            ct = (min(1.0, top_c[0] * tint), min(1.0, top_c[1] * tint), min(1.0, top_c[2] * tint), 1.0)
            add_grass_blade(bm, col_layer, Vector((bx, by, cz_base)), h, w, lean_x, lean_y, curve, cb, ct, min_x, max_x)

    mesh = bpy.data.meshes.new("GrassAtlasTufts")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("GrassAtlasTufts", mesh)
    bpy.context.collection.objects.link(obj)

    mat = bpy.data.materials.new("_GrassAtlasMat")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    if "Roughness" in bsdf.inputs:
        bsdf.inputs["Roughness"].default_value = 0.72
    obj.data.materials.append(mat)

    # Orthographic front camera looking +Y covering X in [-1, 1], Z in [-1, 1]
    bpy.ops.object.camera_add(location=(0.0, -4.0, 0.0), rotation=(math.radians(90.0), 0.0, 0.0))
    cam = bpy.context.active_object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 2.0
    scene.camera = cam

    world = bpy.data.worlds.new("GrassWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (1.0, 1.0, 1.0, 1.0)
        bg.inputs[1].default_value = 1.0

    bpy.ops.object.light_add(type="SUN", location=(2.0, -4.0, 4.0), rotation=(math.radians(55), 0.0, math.radians(25)))
    bpy.context.active_object.data.energy = 1.5

    configure_render_base(scene, 512, 512, transparent=True, view_transform="Standard", samples=16)
    scene.render.filepath = GRASS_ATLAS_ALBEDO
    bpy.ops.render.render(write_still=True)
    dilate_rgba_png(GRASS_ATLAS_ALBEDO, iterations=12)
    print(f"  Rendered + dilated: {GRASS_ATLAS_ALBEDO}")


# ---------------------------------------------------------------------------
# STEP 3: TREE GEOMETRY BUILDERS (TR_Cinar, TR_Selvi, TR_FistikCami)
# ---------------------------------------------------------------------------
def add_tapered_tube(bm, uv_layer, col_layer, points, radii, segs, wind_values, uv_v_scale=0.55):
    """Add a smooth tapered curved trunk/branch segment using parallel-transport frames."""
    n = len(points)
    if n < 2:
        return
    rings = []
    arc_len = 0.0
    prev_tan = (points[1] - points[0]).normalized()
    ref = Vector((1.0, 0.0, 0.0)) if abs(prev_tan.x) < 0.85 else Vector((0.0, 1.0, 0.0))
    frame_x = (ref - prev_tan * ref.dot(prev_tan)).normalized()
    frame_y = prev_tan.cross(frame_x).normalized()

    v_coords = [0.0]
    for i in range(n):
        if i > 0:
            arc_len += (points[i] - points[i - 1]).length
            v_coords.append(arc_len * uv_v_scale)
        if i == 0:
            tan = (points[1] - points[0]).normalized()
        elif i == n - 1:
            tan = (points[-1] - points[-2]).normalized()
        else:
            tan = (points[i + 1] - points[i - 1]).normalized()

        # Parallel transport frame to prevent twist
        axis = prev_tan.cross(tan)
        sin_a = axis.length
        if sin_a > 1e-5:
            cos_a = max(-1.0, min(1.0, prev_tan.dot(tan)))
            rot_m = Matrix.Rotation(math.atan2(sin_a, cos_a), 3, axis.normalized())
            frame_x = (rot_m @ frame_x).normalized()
            frame_y = tan.cross(frame_x).normalized()
        prev_tan = tan

        r = radii[i]
        ring = []
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            offset = (frame_x * math.cos(a) + frame_y * math.sin(a)) * r
            ring.append(bm.verts.new(points[i] + offset))
        rings.append(ring)

    for i in range(n - 1):
        w0 = wind_values[i]
        w1 = wind_values[i + 1]
        v0 = v_coords[i]
        v1 = v_coords[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            u0 = s / segs
            u1 = (s + 1) / segs
            try:
                f = bm.faces.new((rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]))
                f.smooth = True
                uvs = ((u0, v0), (u1, v0), (u1, v1), (u0, v1))
                ws  = (w0, w0, w1, w1)
                for lp, uv, w in zip(f.loops, uvs, ws):
                    lp[uv_layer].uv = uv
                    lp[col_layer] = (w, 1.0, 1.0, 1.0)
            except ValueError:
                pass


def compute_crown_ao(pos_local, crown_center_local, ao_radii):
    """Compute canopy interior AO in [0.55, 1.0]: 0.55 near crown core, 1.0 at outer sunlit shell."""
    rx, ry, rz = ao_radii
    nx = (pos_local.x - crown_center_local.x) / max(1e-4, rx)
    ny = (pos_local.y - crown_center_local.y) / max(1e-4, ry)
    nz = (pos_local.z - crown_center_local.z) / max(1e-4, rz)
    ellip_d = math.sqrt(nx * nx + ny * ny + nz * nz)
    sky_bias = max(-0.10, min(0.14, nz * 0.14))
    t = max(0.0, min(1.0, (ellip_d - 0.16) / 0.84 + sky_bias))
    return 0.55 + 0.45 * t


def add_crossed_leaf_card(
    bm, uv_layer, col_layer, center, width, height, yaw, pitch, roll,
    uv_rect, wind_w, flip_u=False, cross_angle=1.52,
    ao_center_local=None, ao_radii=(4.0, 4.0, 3.0),
):
    """Add 1 crossed leaf card (2 intersecting quads = 4 triangles):
    vertex color R = wind weight (0..1), G = canopy interior AO (0.55 inner -> 1.0 outer)."""
    u0, v0, u1, v1 = uv_rect
    if flip_u:
        u0, u1 = u1, u0

    hw = width * 0.5
    hh = height * 0.5
    base_rot = Euler((pitch, roll, yaw), "XYZ").to_matrix()

    for plane_idx in range(2):
        # Second quad rotated around local Z by ~87 deg and slightly pitched for volumetric fullness
        local_rot = Euler((0.18 if plane_idx == 1 else -0.10, 0.0, plane_idx * cross_angle), "XYZ").to_matrix()
        rot = base_rot @ local_rot

        corners_local = (
            Vector((-hw, 0.0, -hh)),
            Vector(( hw, 0.0, -hh)),
            Vector(( hw, 0.0,  hh)),
            Vector((-hw, 0.0,  hh)),
        )
        pts = [center + (rot @ c) for c in corners_local]
        vs = [bm.verts.new(p) for p in pts]
        uvs = ((u0, v0), (u1, v0), (u1, v1), (u0, v1))
        aos = [
            compute_crown_ao(p, ao_center_local, ao_radii) if ao_center_local is not None else 1.0
            for p in pts
        ]
        try:
            f = bm.faces.new(vs)
            f.smooth = True
            for lp, uv, ao_g in zip(f.loops, uvs, aos):
                lp[uv_layer].uv = uv
                lp[col_layer] = (wind_w, ao_g, 1.0, 1.0)
        except ValueError:
            pass


def finalize_mesh_object(bm, name, mat, location=(0.0, 0.0, 0.0), spherical_normal_center=None, z_scale=1.0, up_bias=0.22):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    # Copy bmesh color layer into standard color attribute so FBX exports reliably
    if spherical_normal_center is not None:
        set_spherical_custom_normals(mesh, spherical_normal_center, z_scale=z_scale, up_bias=up_bias)
    else:
        for p in mesh.polygons:
            p.use_smooth = True

    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


# --- SPECIES A: TR_Cinar (Istanbul Plane Tree, 11 m tall, ~9 m crown) ---
def build_cinar_lod(lod_index, bark_mat, leaf_mat, seed=1001):
    rng = random.Random(seed)
    bm_bark = bmesh.new()
    uv_b = bm_bark.loops.layers.uv.new("UVMap")
    col_b = bm_bark.loops.layers.color.new("Col")

    bm_leaf = bmesh.new()
    uv_l = bm_leaf.loops.layers.uv.new("UVMap")
    col_l = bm_leaf.loops.layers.color.new("Col")

    canopy_pivot_z = 3.2
    crown_center_world = Vector((0.0, 0.0, 6.8))

    # Trunk (0.0m -> 3.6m, flaring root base)
    trunk_segs = 8 if lod_index == 0 else 6
    trunk_pts = [
        Vector((0.00, 0.00, 0.00)),
        Vector((0.03, -0.02, 0.85)),
        Vector((0.06, -0.04, 1.95)),
        Vector((0.02, 0.02, 2.95)),
        Vector((0.00, 0.03, 3.65)),
    ]
    trunk_rad = [0.46, 0.34, 0.29, 0.26, 0.22]
    trunk_wind = [0.00, 0.00, 0.03, 0.08, 0.14]
    add_tapered_tube(bm_bark, uv_b, col_b, trunk_pts, trunk_rad, trunk_segs, trunk_wind)

    # Level 1: 6 major spreading boughs
    l1_tips = []
    n_l1 = 6
    for i in range(n_l1):
        az = (2.0 * math.pi * i / n_l1) + rng.uniform(-0.18, 0.18)
        is_central = (i == 0)
        start_z = rng.uniform(2.75, 3.55) if not is_central else 3.55
        start = Vector((0.02 * math.cos(az), 0.02 * math.sin(az), start_z))
        reach = rng.uniform(2.9, 3.7) if not is_central else 1.2
        rise  = rng.uniform(3.0, 3.9) if not is_central else 4.2
        p1 = start + Vector((math.cos(az) * reach * 0.42, math.sin(az) * reach * 0.42, rise * 0.52))
        p2 = start + Vector((math.cos(az) * reach * 0.78, math.sin(az) * reach * 0.78, rise * 0.82))
        p3 = start + Vector((math.cos(az) * reach,        math.sin(az) * reach,        rise))
        pts = [start, p1, p2, p3] if lod_index == 0 else [start, p1, p3]
        rads = [0.18, 0.14, 0.10, 0.065] if lod_index == 0 else [0.18, 0.12, 0.07]
        ws   = [0.12, 0.25, 0.40, 0.55] if lod_index == 0 else [0.12, 0.32, 0.55]
        add_tapered_tube(bm_bark, uv_b, col_b, pts, rads, 6 if lod_index == 0 else 5, ws)
        l1_tips.append((az, p1, p2, p3))

    leaf_anchors = []

    if lod_index == 0:
        # Level 2: 3 secondary branches per main limb (18 total) + Level 3 twigs (36 total)
        for az, p1, p2, p3 in l1_tips:
            for j in range(3):
                base = p1.lerp(p3, 0.25 + j * 0.34)
                sub_az = az + (j - 1) * 0.68 + rng.uniform(-0.22, 0.22)
                sub_reach = rng.uniform(1.5, 2.2)
                sub_rise  = rng.uniform(1.1, 2.1)
                m1 = base + Vector((math.cos(sub_az) * sub_reach * 0.52, math.sin(sub_az) * sub_reach * 0.52, sub_rise * 0.62))
                tip = base + Vector((math.cos(sub_az) * sub_reach,       math.sin(sub_az) * sub_reach,       sub_rise))
                add_tapered_tube(bm_bark, uv_b, col_b, [base, m1, tip], [0.085, 0.055, 0.032], 5, [0.35, 0.55, 0.75])
                leaf_anchors.append((m1, 0.72))
                leaf_anchors.append((tip, 0.92))

                # Level 3: 2 twigs per Level-2 branch (tucked neatly inside crown foliage)
                for k in range(2):
                    t_base = m1.lerp(tip, 0.35 + k * 0.40)
                    t_az = sub_az + (k * 2 - 1) * 0.65 + rng.uniform(-0.25, 0.25)
                    t_r = rng.uniform(0.55, 0.88)
                    t_z = rng.uniform(0.35, 0.85)
                    t_tip = t_base + Vector((math.cos(t_az) * t_r, math.sin(t_az) * t_r, t_z))
                    # Clamp radial extent so bare twigs never protrude past the leaf crown
                    rad_t = math.hypot(t_tip.x, t_tip.y)
                    if rad_t > 3.75:
                        t_tip.x *= 3.75 / rad_t
                        t_tip.y *= 3.75 / rad_t
                    add_tapered_tube(bm_bark, uv_b, col_b, [t_base, t_tip], [0.034, 0.015], 4, [0.65, 0.92])
                    leaf_anchors.append((t_tip, 1.0))

        # Populate 430 crossed leaf cards around branch tips & majestic 9m rounded Istanbul Cinar dome (11m tall)
        target_cards = 430
        card_size_range = (0.94, 1.36)
    else:
        # LOD1: 1-level branches only, ~36% cards (154), 1.6x larger cards
        for az, p1, p2, p3 in l1_tips:
            leaf_anchors.append((p2, 0.70))
            leaf_anchors.append((p3, 0.95))
        target_cards = 154
        card_size_range = (1.50, 2.15)

    crown_center_local = crown_center_world - Vector((0.0, 0.0, canopy_pivot_z))
    max_dry_cards = int(target_cards * 0.06)  # Strictly <= 6% muted olive-brown accent cards
    dry_cards_used = 0

    for idx in range(target_cards):
        if idx < int(target_cards * 0.62):
            anchor, base_w = leaf_anchors[idx % len(leaf_anchors)]
            jitter = Vector((rng.uniform(-1.05, 1.05), rng.uniform(-1.05, 1.05), rng.uniform(-0.65, 0.95)))
            pos_w = anchor + jitter
        else:
            # Fill majestic rounded upper dome (peak at ~10.8m, broad 9m crown)
            u = rng.uniform(0.0, 1.0)
            theta = rng.uniform(0.0, 2.0 * math.pi)
            phi = math.acos(rng.uniform(-0.25, 1.0))
            rr = (0.45 + 0.55 * (u ** 0.5))
            pos_w = Vector((
                math.sin(phi) * math.cos(theta) * 4.30 * rr,
                math.sin(phi) * math.sin(theta) * 4.30 * rr,
                7.05 + math.cos(phi) * 3.45 * rr,
            ))
            base_w = 0.85

        # Keep crown nicely within 11.0m total height and clear of lower trunk (< 3.7m)
        pos_w.z = max(3.75, min(10.55, pos_w.z))
        radial = math.hypot(pos_w.x, pos_w.y)
        if radial > 4.45:
            scale_xy = 4.45 / radial
            pos_w.x *= scale_xy
            pos_w.y *= scale_xy

        # Convert to Canopy local space (pivot at canopy_pivot_z)
        pos_local = pos_w - Vector((0.0, 0.0, canopy_pivot_z))
        card_s = rng.uniform(card_size_range[0], card_size_range[1])
        # Slightly smaller cards at very outer crown rim
        if radial > 3.6:
            card_s *= 0.90

        wind_w = min(1.0, max(0.30, base_w * 0.5 + (radial / 4.5) * 0.35 + ((pos_w.z - 3.5) / 7.5) * 0.25))
        use_dry = (dry_cards_used < max_dry_cards) and (rng.random() < 0.055)
        if use_dry:
            dry_cards_used += 1
        uv_rect = QUAD_UV_CINAR_DRY if use_dry else QUAD_UV_CINAR_GREEN
        add_crossed_leaf_card(
            bm_leaf, uv_l, col_l,
            pos_local, card_s, card_s * rng.uniform(0.90, 1.08),
            yaw=rng.uniform(0.0, 2.0 * math.pi),
            pitch=rng.uniform(-0.42, 0.42),
            roll=rng.uniform(-0.38, 0.38),
            uv_rect=uv_rect,
            wind_w=wind_w,
            flip_u=(rng.random() < 0.5),
            ao_center_local=crown_center_local,
            ao_radii=(4.45, 4.45, 3.65),
        )

    bark_obj = finalize_mesh_object(bm_bark, f"TR_Cinar_Bark_LOD{lod_index}", bark_mat, location=(0.0, 0.0, 0.0))
    canopy_obj = finalize_mesh_object(
        bm_leaf, f"TR_Cinar_Canopy_LOD{lod_index}", leaf_mat,
        location=(0.0, 0.0, canopy_pivot_z),
        spherical_normal_center=crown_center_world - Vector((0.0, 0.0, canopy_pivot_z)),
        z_scale=1.0, up_bias=0.22,
    )
    return bark_obj, canopy_obj


# --- SPECIES B: TR_Selvi (Istanbul Mediterranean Cypress, 10 m tall, ~1.6 m slender column) ---
def build_selvi_lod(lod_index, bark_mat, leaf_mat, seed=2002):
    rng = random.Random(seed)
    bm_bark = bmesh.new()
    uv_b = bm_bark.loops.layers.uv.new("UVMap")
    col_b = bm_bark.loops.layers.color.new("Col")

    bm_leaf = bmesh.new()
    uv_l = bm_leaf.loops.layers.uv.new("UVMap")
    col_l = bm_leaf.loops.layers.color.new("Col")

    canopy_pivot_z = 1.6
    crown_center_world = Vector((0.0, 0.0, 5.4))

    # Straight, gently tapering central cypress trunk (0 -> 9.0 m)
    segs = 8 if lod_index == 0 else 6
    trunk_pts = [
        Vector((0.00, 0.00, 0.00)),
        Vector((0.01, 0.00, 1.50)),
        Vector((0.02, -0.01, 3.60)),
        Vector((0.00, 0.01, 6.00)),
        Vector((0.00, 0.00, 8.90)),
    ]
    trunk_r = [0.24, 0.18, 0.14, 0.09, 0.025]
    trunk_w = [0.00, 0.02, 0.12, 0.28, 0.55]
    add_tapered_tube(bm_bark, uv_b, col_b, trunk_pts, trunk_r, segs, trunk_w)

    # Subtle steep upward stub branches (LOD0 only)
    if lod_index == 0:
        for i in range(14):
            h = 1.5 + (i / 13.0) * 6.5
            az = i * 2.39996 + rng.uniform(-0.2, 0.2)  # golden angle
            r_out = (0.36 + 0.12 * math.sin((h / 9.0) * math.pi)) * (1.0 - max(0.0, (h - 5.5) / 4.2))
            base = Vector((0.0, 0.0, h))
            tip = Vector((math.cos(az) * r_out, math.sin(az) * r_out, h + 0.85))
            add_tapered_tube(bm_bark, uv_b, col_b, [base, tip], [0.045, 0.016], 4, [0.15, 0.45])

    # Tightly packed upward-swept cypress frond cards forming classic flame/spire silhouette
    crown_center_local = crown_center_world - Vector((0.0, 0.0, canopy_pivot_z))
    target_cards = 290 if lod_index == 0 else 108
    for i in range(target_cards):
        t = (i + rng.uniform(0.0, 0.85)) / target_cards  # 0 at bottom (1.3m), 1 at tip (9.75m)
        z_w = 1.25 + t * 8.45
        # Cypress radius profile: swells quickly to ~0.78m around t=0.25, tapers smoothly to pointed apex
        profile = math.sin(min(1.0, t * 1.18) * math.pi * 0.5) * ((1.0 - t) ** 0.72) * 1.18
        max_r = max(0.04, 0.82 * profile)
        r = max_r * rng.uniform(0.32, 0.98)
        az = i * 2.399963 + rng.uniform(-0.25, 0.25)

        pos_w = Vector((math.cos(az) * r, math.sin(az) * r, z_w))
        pos_local = pos_w - Vector((0.0, 0.0, canopy_pivot_z))

        if lod_index == 0:
            cw = rng.uniform(0.62, 0.92) * (0.45 + 0.65 * (1.0 - t * 0.58))
            ch = rng.uniform(0.95, 1.38) * (0.50 + 0.60 * (1.0 - t * 0.52))
        else:
            cw = rng.uniform(0.98, 1.38) * (0.48 + 0.62 * (1.0 - t * 0.58))
            ch = rng.uniform(1.48, 2.05) * (0.52 + 0.58 * (1.0 - t * 0.52))

        wind_w = min(1.0, 0.15 + 0.85 * (t ** 1.15))
        add_crossed_leaf_card(
            bm_leaf, uv_l, col_l,
            pos_local, cw, ch,
            yaw=az + rng.uniform(-0.35, 0.35),
            pitch=rng.uniform(-0.18, 0.18),
            roll=rng.uniform(-0.16, 0.16),
            uv_rect=QUAD_UV_SELVI,
            wind_w=wind_w,
            flip_u=(rng.random() < 0.5),
            cross_angle=1.54,
            ao_center_local=crown_center_local,
            ao_radii=(max(0.28, max_r * 1.05), max(0.28, max_r * 1.05), 4.6),
        )

    bark_obj = finalize_mesh_object(bm_bark, f"TR_Selvi_Bark_LOD{lod_index}", bark_mat, location=(0.0, 0.0, 0.0))
    canopy_obj = finalize_mesh_object(
        bm_leaf, f"TR_Selvi_Canopy_LOD{lod_index}", leaf_mat,
        location=(0.0, 0.0, canopy_pivot_z),
        spherical_normal_center=crown_center_world - Vector((0.0, 0.0, canopy_pivot_z)),
        z_scale=0.32, up_bias=0.25,
    )
    return bark_obj, canopy_obj


# --- SPECIES C: TR_FistikCami (Mediterranean Stone Pine, 9 m tall, umbrella crown) ---
def build_fistik_cami_lod(lod_index, bark_mat, leaf_mat, seed=3003):
    rng = random.Random(seed)
    bm_bark = bmesh.new()
    uv_b = bm_bark.loops.layers.uv.new("UVMap")
    col_b = bm_bark.loops.layers.color.new("Col")

    bm_leaf = bmesh.new()
    uv_l = bm_leaf.loops.layers.uv.new("UVMap")
    col_l = bm_leaf.loops.layers.color.new("Col")

    canopy_pivot_z = 4.5
    crown_center_world = Vector((0.35, 0.10, 7.1))

    # Characteristically leaning, slightly curved tall bare stone-pine trunk (0 -> 4.9m)
    segs = 8 if lod_index == 0 else 6
    trunk_pts = [
        Vector((0.00, 0.00, 0.00)),
        Vector((0.12, 0.03, 1.15)),
        Vector((0.28, 0.07, 2.40)),
        Vector((0.38, 0.10, 3.70)),
        Vector((0.35, 0.10, 4.95)),
    ]
    trunk_r = [0.36, 0.28, 0.25, 0.22, 0.19]
    trunk_w = [0.00, 0.02, 0.06, 0.12, 0.18]
    add_tapered_tube(bm_bark, uv_b, col_b, trunk_pts, trunk_r, segs, trunk_w)

    # Ascending umbrella skeleton: 6 main limbs radiating upward & outward into flat-bottomed dome
    crown_origin = trunk_pts[-1]
    l1_data = []
    n_l1 = 6
    for i in range(n_l1):
        az = (2.0 * math.pi * i / n_l1) + rng.uniform(-0.15, 0.15)
        reach = rng.uniform(2.6, 3.3)
        rise = rng.uniform(1.85, 2.45)
        p1 = crown_origin + Vector((math.cos(az) * reach * 0.45, math.sin(az) * reach * 0.45, rise * 0.65))
        p2 = crown_origin + Vector((math.cos(az) * reach,        math.sin(az) * reach,        rise))
        pts = [crown_origin, p1, p2]
        rads = [0.13, 0.09, 0.055]
        ws   = [0.18, 0.36, 0.56]
        add_tapered_tube(bm_bark, uv_b, col_b, pts, rads, 6 if lod_index == 0 else 5, ws)
        l1_data.append((az, p1, p2))

    # Central upper leader branch supporting dome apex
    apex_tip = crown_origin + Vector((0.05, -0.04, 2.75))
    add_tapered_tube(bm_bark, uv_b, col_b, [crown_origin, crown_origin.lerp(apex_tip, 0.55), apex_tip], [0.12, 0.08, 0.045], 5, [0.18, 0.38, 0.58])

    leaf_anchors = [(apex_tip, 0.90)]
    if lod_index == 0:
        # Level 2 spreading horizontal umbrella branches (18 branches, tucked cleanly inside umbrella foliage)
        for az, p1, p2 in l1_data:
            for j in range(3):
                base = p1.lerp(p2, 0.28 + j * 0.30)
                sub_az = az + (j - 1) * 0.62 + rng.uniform(-0.18, 0.18)
                sub_r = rng.uniform(0.85, 1.30)
                sub_z = rng.uniform(0.25, 0.55)
                tip = base + Vector((math.cos(sub_az) * sub_r, math.sin(sub_az) * sub_r, sub_z))
                tdx = tip.x - crown_center_world.x
                tdy = tip.y - crown_center_world.y
                trad = math.hypot(tdx, tdy)
                if trad > 3.15:
                    tip.x = crown_center_world.x + tdx * (3.15 / trad)
                    tip.y = crown_center_world.y + tdy * (3.15 / trad)
                    trad = 3.15
                max_tip_z = 5.95 + (1.0 - min(1.0, trad / 3.8) ** 1.55) * 1.95
                tip.z = min(tip.z, max_tip_z)
                add_tapered_tube(bm_bark, uv_b, col_b, [base, tip], [0.056, 0.024], 4, [0.45, 0.80])
                leaf_anchors.append((tip, 0.95))
                leaf_anchors.append((base.lerp(tip, 0.55), 0.75))
        target_cards = 320
        card_w_range = (0.95, 1.38)
        card_h_range = (0.78, 1.12)
    else:
        for az, p1, p2 in l1_data:
            leaf_anchors.append((p1, 0.65))
            leaf_anchors.append((p2, 0.92))
        target_cards = 118
        card_w_range = (1.50, 2.10)
        card_h_range = (1.22, 1.68)

    # Populate dense umbrella needle canopy (flat shaded base ~5.9m, gracefully arched Mediterranean dome up to 9.0m)
    crown_center_local = crown_center_world - Vector((0.0, 0.0, canopy_pivot_z))
    for idx in range(target_cards):
        if idx < int(target_cards * 0.48):
            anchor, bw = leaf_anchors[idx % len(leaf_anchors)]
            pos_w = anchor + Vector((rng.uniform(-0.85, 0.85), rng.uniform(-0.85, 0.85), rng.uniform(-0.25, 0.60)))
        else:
            # Classic Pinus pinea umbrella dome: flat underside at ~6.0m, gracefully rounded peak at ~8.9m
            theta = rng.uniform(0.0, 2.0 * math.pi)
            rn = math.sqrt(rng.uniform(0.01, 1.0))
            rad = rn * 3.90
            arch_top = 6.05 + (1.0 - (rn ** 1.55)) * 2.85
            dome_z = rng.uniform(6.05 + (1.0 - rn) * 0.55, arch_top)
            pos_w = Vector((crown_center_world.x + math.cos(theta) * rad, crown_center_world.y + math.sin(theta) * rad, dome_z))
            bw = 0.72 + 0.28 * rn

        dx = pos_w.x - crown_center_world.x
        dy = pos_w.y - crown_center_world.y
        radial = math.hypot(dx, dy)
        if radial > 3.95:
            s = 3.95 / radial
            pos_w.x = crown_center_world.x + dx * s
            pos_w.y = crown_center_world.y + dy * s
            radial = 3.95
        max_z_at_r = 6.35 + (1.0 - min(1.0, radial / 4.0) ** 1.55) * 2.60
        pos_w.z = max(5.90, min(max_z_at_r, pos_w.z))

        pos_local = pos_w - Vector((0.0, 0.0, canopy_pivot_z))
        cw = rng.uniform(card_w_range[0], card_w_range[1])
        ch = rng.uniform(card_h_range[0], card_h_range[1])
        wind_w = min(1.0, max(0.35, bw * 0.55 + (radial / 4.0) * 0.45))

        add_crossed_leaf_card(
            bm_leaf, uv_l, col_l,
            pos_local, cw, ch,
            yaw=rng.uniform(0.0, 2.0 * math.pi),
            pitch=rng.uniform(-0.32, 0.32),
            roll=rng.uniform(-0.32, 0.32),
            uv_rect=QUAD_UV_PINE,
            wind_w=wind_w,
            flip_u=(rng.random() < 0.5),
            ao_center_local=crown_center_local,
            ao_radii=(4.0, 4.0, 1.85),
        )

    bark_obj = finalize_mesh_object(bm_bark, f"TR_FistikCami_Bark_LOD{lod_index}", bark_mat, location=(0.0, 0.0, 0.0))
    canopy_obj = finalize_mesh_object(
        bm_leaf, f"TR_FistikCami_Canopy_LOD{lod_index}", leaf_mat,
        location=(0.0, 0.0, canopy_pivot_z),
        spherical_normal_center=crown_center_world - Vector((0.0, 0.0, canopy_pivot_z)),
        z_scale=1.35, up_bias=0.25,
    )
    return bark_obj, canopy_obj


# ---------------------------------------------------------------------------
# STEP 4: BILLBOARD RENDERING & LOD2 BUILDER (3 vertical crossed quads = 6 tris)
# ---------------------------------------------------------------------------
def compute_world_bbox(objs):
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for obj in objs:
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector(corner)
            min_v.x = min(min_v.x, wc.x); min_v.y = min(min_v.y, wc.y); min_v.z = min(min_v.z, wc.z)
            max_v.x = max(max_v.x, wc.x); max_v.y = max(max_v.y, wc.y); max_v.z = max(max_v.z, wc.z)
    return min_v, max_v


def render_lod0_billboard(species_name, lod0_objs, billboard_png_path):
    """Render side orthographic 512x512 RGBA billboard of LOD0 and return exact (quad_width, quad_height, z_bottom)."""
    scene = bpy.context.scene
    bpy.context.view_layer.update()
    min_v, max_v = compute_world_bbox(lod0_objs)

    span_x = max_v.x - min_v.x
    span_y = max_v.y - min_v.y
    span_z = max_v.z - min_v.z
    ortho_span = max(span_x, span_y, span_z) * 1.06
    cx = 0.5 * (min_v.x + max_v.x)
    cz = min_v.z + ortho_span * 0.5 - ortho_span * 0.02

    bpy.ops.object.camera_add(location=(cx, -24.0, cz), rotation=(math.radians(90.0), 0.0, 0.0))
    cam = bpy.context.active_object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = ortho_span
    cam.data.clip_start = 0.5
    cam.data.clip_end = 80.0
    scene.camera = cam

    world = bpy.data.worlds.new(f"BillboardWorld_{species_name}")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.95, 0.98, 1.0, 1.0)
        bg.inputs[1].default_value = 0.95

    bpy.ops.object.light_add(type="SUN", location=(8.0, -14.0, 12.0), rotation=(math.radians(48), 0.0, math.radians(24)))
    sun = bpy.context.active_object
    sun.data.energy = 2.0

    configure_render_base(scene, 512, 512, transparent=True, view_transform="Standard", samples=16)
    scene.render.filepath = billboard_png_path
    bpy.ops.render.render(write_still=True)

    # Clean up temporary camera & sun
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.objects.remove(sun, do_unlink=True)

    dilate_rgba_png(billboard_png_path, iterations=12)
    z_bottom = cz - ortho_span * 0.5
    print(f"  Rendered billboard: {billboard_png_path} (ortho={ortho_span:.2f}m)")
    return ortho_span, ortho_span, z_bottom


def build_billboard_lod2(species_name, quad_w, quad_h, z_bottom, billboard_mat):
    """Build 3 vertical crossed billboard quads (6 triangles <= 24 budget) matching LOD0 ortho bounds."""
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Col")

    hw = quad_w * 0.5
    z0 = max(0.0, z_bottom)
    z1 = z_bottom + quad_h
    v0_uv = (z0 - z_bottom) / max(1e-4, quad_h)

    for k in range(3):
        ang = math.radians(k * 60.0)
        ca, sa = math.cos(ang), math.sin(ang)
        v_bl = bm.verts.new(Vector((-hw * ca, -hw * sa, z0)))
        v_br = bm.verts.new(Vector(( hw * ca,  hw * sa, z0)))
        v_tr = bm.verts.new(Vector(( hw * ca,  hw * sa, z1)))
        v_tl = bm.verts.new(Vector((-hw * ca, -hw * sa, z1)))
        f = bm.faces.new((v_bl, v_br, v_tr, v_tl))
        f.smooth = True
        uvs = ((0.0, v0_uv), (1.0, v0_uv), (1.0, 1.0), (0.0, 1.0))
        ws  = (0.0, 0.0, 0.45, 0.45)
        for lp, uv, w in zip(f.loops, uvs, ws):
            lp[uv_layer].uv = uv
            lp[col_layer] = (w, 1.0, 1.0, 1.0)

    obj = finalize_mesh_object(
        bm, f"{species_name}_Billboard_LOD2", billboard_mat,
        location=(0.0, 0.0, 0.0),
        spherical_normal_center=Vector((0.0, 0.0, (z0 + z1) * 0.45)),
        z_scale=0.6, up_bias=0.35,
    )
    return obj


# ---------------------------------------------------------------------------
# STEP 5: GRASS CLUMP FBX (TR_GrassClump.fbx, 3 crossed quads = 6 tris <= 12)
# ---------------------------------------------------------------------------
def build_grass_clump_object(grass_mat):
    """Build 3 crossed grass quads (0.44m wide x 0.42m tall, 6 tris <= 12, vertex color R = 0 base -> 1 top)."""
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Col")

    # Map each of the 3 crossed quads to a distinct tuft quadrant of TR_GrassAtlas.png (2x2)
    quad_uvs = [
        (0.02, 0.51, 0.48, 0.98),  # Top-Left tuft
        (0.52, 0.51, 0.98, 0.98),  # Top-Right tuft
        (0.02, 0.01, 0.48, 0.48),  # Bottom-Left tuft
    ]
    specs = [
        (0.0,   0.46, 0.44, Vector(( 0.00,  0.00, 0.0))),
        (60.0,  0.42, 0.39, Vector(( 0.03, -0.02, 0.0))),
        (120.0, 0.44, 0.42, Vector((-0.02,  0.03, 0.0))),
    ]

    for (deg, w, h, offset), (u0, v0, u1, v1) in zip(specs, quad_uvs):
        ang = math.radians(deg)
        ca, sa = math.cos(ang), math.sin(ang)
        hw = w * 0.5
        v_bl = bm.verts.new(offset + Vector((-hw * ca, -hw * sa, 0.0)))
        v_br = bm.verts.new(offset + Vector(( hw * ca,  hw * sa, 0.0)))
        v_tr = bm.verts.new(offset + Vector(( hw * ca,  hw * sa, h)))
        v_tl = bm.verts.new(offset + Vector((-hw * ca, -hw * sa, h)))
        f = bm.faces.new((v_bl, v_br, v_tr, v_tl))
        f.smooth = True
        uvs = ((u0, v0), (u1, v0), (u1, v1), (u0, v1))
        ws  = (0.0, 0.0, 1.0, 1.0)  # Vertex color R = wind weight (0 at root, 1 at tips)
        for lp, uv, wind in zip(f.loops, uvs, ws):
            lp[uv_layer].uv = uv
            lp[col_layer] = (wind, 1.0, 1.0, 1.0)

    obj = finalize_mesh_object(
        bm, "TR_GrassClump", grass_mat,
        location=(0.0, 0.0, 0.0),
        spherical_normal_center=Vector((0.0, 0.0, -0.25)),
        z_scale=1.0, up_bias=0.85,  # Upward-blended normals so grass matches ground lighting smoothly!
    )
    return obj


# ---------------------------------------------------------------------------
# STEP 6: STUDIO PREVIEW RENDER (3 species side-by-side + grass clumps)
# ---------------------------------------------------------------------------
def render_trees_preview(species_lod0_groups, grass_mat):
    """Render scripts/blender/trees_preview.png with TR_Cinar, TR_Selvi, TR_FistikCami side-by-side."""
    print("\n--- [5/5] Rendering side-by-side preview: scripts/blender/trees_preview.png ---")
    scene = bpy.context.scene

    # Soft sunlit ground plane
    bpy.ops.mesh.primitive_plane_add(size=80.0, location=(0.0, 0.0, 0.0))
    ground = bpy.context.active_object
    ground.name = "_PreviewGround"
    gmat = bpy.data.materials.new("_PreviewGroundMat")
    gmat.use_nodes = True
    gbsdf = gmat.node_tree.nodes.get("Principled BSDF")
    if gbsdf:
        gbsdf.inputs["Base Color"].default_value = (0.28, 0.35, 0.21, 1.0)
        if "Roughness" in gbsdf.inputs:
            gbsdf.inputs["Roughness"].default_value = 0.92
    ground.data.materials.append(gmat)

    # Scatter a few grass clumps near the tree bases for preview completeness
    rng = random.Random(777)
    base_xs = (-6.2, 0.0, 6.2)
    for bx in base_xs:
        for _ in range(10):
            gx = bx + rng.uniform(-2.6, 2.6)
            gy = rng.uniform(-2.4, 2.4)
            clump = build_grass_clump_object(grass_mat)
            clump.location = (gx, gy, 0.0)
            clump.rotation_euler = (0.0, 0.0, rng.uniform(0.0, 2.0 * math.pi))
            s = rng.uniform(0.85, 1.25)
            clump.scale = (s, s, s)

    # Warm sky world
    world = bpy.data.worlds.new("TreesPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.58, 0.74, 0.94, 1.0)
        bg.inputs[1].default_value = 0.95

    # Mediterranean afternoon key sun + soft sky fill
    bpy.ops.object.light_add(type="SUN", location=(14.0, -18.0, 20.0), rotation=(math.radians(42), math.radians(-10), math.radians(32)))
    bpy.context.active_object.data.energy = 3.4
    bpy.ops.object.light_add(type="AREA", location=(-14.0, -10.0, 9.0), rotation=(math.radians(65), 0.0, math.radians(-40)))
    fill = bpy.context.active_object.data
    fill.energy = 360.0
    if hasattr(fill, "size"):
        fill.size = 8.0

    # Framing camera capturing all 3 species side-by-side cleanly
    cam_loc = Vector((0.0, -23.5, 6.0))
    target = Vector((0.0, 0.0, 5.2))
    bpy.ops.object.camera_add(location=cam_loc)
    cam = bpy.context.active_object
    cam.rotation_euler = (target - cam_loc).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 34.0
    cam.data.clip_end = 200.0
    scene.camera = cam

    configure_render_base(scene, 1600, 900, transparent=False, view_transform="Standard", samples=24)
    scene.render.filepath = PREVIEW_PATH
    bpy.ops.render.render(write_still=True)
    print(f"  Rendered preview: {PREVIEW_PATH}")


# ---------------------------------------------------------------------------
# MAIN PIPELINE
# ---------------------------------------------------------------------------
def main():
    # 1. Generate 2x2 Leaf Atlas (Albedo + Normal)
    generate_leaf_atlas_textures()

    # 2. Generate 2x2 Grass Tuft Atlas
    generate_grass_atlas_texture()

    # 3. Build, render billboards, validate budgets, and export each tree FBX
    print("\n--- [3/5] Building & exporting TR_Cinar, TR_Selvi, TR_FistikCami FBX (LOD0/1/2) ---")
    species_builders = [
        ("TR_Cinar",      build_cinar_lod,       1001),
        ("TR_Selvi",      build_selvi_lod,       2002),
        ("TR_FistikCami", build_fistik_cami_lod, 3003),
    ]

    tri_report = {}
    budget_errors = []
    billboard_dims = {}

    for sp_name, builder_fn, seed in species_builders:
        clear_scene()
        bark_mat = make_tree_bark_material("Bark")
        leaf_mat = make_alpha_card_material("Leaves", LEAF_ATLAS_ALBEDO, LEAF_ATLAS_NORMAL, roughness=0.72, cutoff=0.45, use_vertex_ao=True)

        bark_0, can_0 = builder_fn(0, bark_mat, leaf_mat, seed=seed)
        bb_png = os.path.join(OUT_DIR, f"{sp_name}_Billboard.png")
        qw, qh, zb = render_lod0_billboard(sp_name, [bark_0, can_0], bb_png)
        billboard_dims[sp_name] = (qw, qh, zb)

        bark_1, can_1 = builder_fn(1, bark_mat, leaf_mat, seed=seed + 50)
        bb_mat = make_alpha_card_material("Billboard", bb_png, None, roughness=0.80, cutoff=0.45)
        bb_2 = build_billboard_lod2(sp_name, qw, qh, zb, bb_mat)

        t0_bark, t0_can = count_tris(bark_0), count_tris(can_0)
        t1_bark, t1_can = count_tris(bark_1), count_tris(can_1)
        t2_bb = count_tris(bb_2)
        t0 = t0_bark + t0_can
        t1 = t1_bark + t1_can

        tri_report[sp_name] = {
            "LOD0": t0, "LOD0_detail": (t0_bark, t0_can),
            "LOD1": t1, "LOD1_detail": (t1_bark, t1_can),
            "LOD2": t2_bb,
        }

        b = BUDGETS[sp_name]
        if t0 > b["LOD0"]:
            budget_errors.append(f"{sp_name} LOD0: {t0} tris > budget {b['LOD0']}")
        if t1 > b["LOD1"]:
            budget_errors.append(f"{sp_name} LOD1: {t1} tris > budget {b['LOD1']}")
        if t2_bb > b["LOD2"]:
            budget_errors.append(f"{sp_name} LOD2: {t2_bb} tris > budget {b['LOD2']}")

        fbx_path = os.path.join(OUT_DIR, f"{sp_name}.fbx")
        export_fbx_objects([bark_0, can_0, bark_1, can_1, bb_2], fbx_path)
        print(f"  Exported {fbx_path}  (LOD0={t0}, LOD1={t1}, LOD2={t2_bb})")

    # 4. Build & export TR_GrassClump.fbx
    print("\n--- [4/5] Building & exporting TR_GrassClump.fbx ---")
    clear_scene()
    grass_mat = make_alpha_card_material("Grass", GRASS_ATLAS_ALBEDO, None, roughness=0.78, cutoff=0.45)
    grass_obj = build_grass_clump_object(grass_mat)
    t_grass = count_tris(grass_obj)
    tri_report["TR_GrassClump"] = {"LOD0": t_grass}
    if t_grass > BUDGETS["TR_GrassClump"]["LOD0"]:
        budget_errors.append(f"TR_GrassClump: {t_grass} tris > budget {BUDGETS['TR_GrassClump']['LOD0']}")
    grass_fbx = os.path.join(OUT_DIR, "TR_GrassClump.fbx")
    export_fbx_objects([grass_obj], grass_fbx)
    print(f"  Exported {grass_fbx}  (tris={t_grass})")

    # Print full verification report and enforce strict budget errors
    print("\n============================================================")
    print("  GRIDROAM P4 TREES & GRASS TRIANGLE BUDGET REPORT")
    print("============================================================")
    for sp_name in ("TR_Cinar", "TR_Selvi", "TR_FistikCami"):
        r = tri_report[sp_name]
        b = BUDGETS[sp_name]
        print(
            f"  {sp_name:14s} | "
            f"LOD0: {r['LOD0']:4d}/{b['LOD0']:4d} (Bark {r['LOD0_detail'][0]:4d} + Canopy {r['LOD0_detail'][1]:4d}) | "
            f"LOD1: {r['LOD1']:4d}/{b['LOD1']:4d} (Bark {r['LOD1_detail'][0]:3d} + Canopy {r['LOD1_detail'][1]:4d}) | "
            f"LOD2: {r['LOD2']:2d}/{b['LOD2']:2d}"
        )
    print(f"  {'TR_GrassClump':14s} | LOD0: {tri_report['TR_GrassClump']['LOD0']:4d}/{BUDGETS['TR_GrassClump']['LOD0']:4d}")
    print("============================================================\n")

    if budget_errors:
        raise RuntimeError("TRIANGLE BUDGET EXCEEDED:\n  " + "\n  ".join(budget_errors))

    # 5. Assemble clean source .blend (all 3 species side-by-side + grass) and render preview PNG
    clear_scene()
    bark_mat = make_tree_bark_material("Bark")
    leaf_mat = make_alpha_card_material("Leaves", LEAF_ATLAS_ALBEDO, LEAF_ATLAS_NORMAL, roughness=0.72, cutoff=0.45, use_vertex_ao=True)
    grass_mat = make_alpha_card_material("Grass", GRASS_ATLAS_ALBEDO, None, roughness=0.78, cutoff=0.45)

    lineup_x = {"TR_Cinar": -6.2, "TR_Selvi": 0.0, "TR_FistikCami": 6.2}
    lod0_groups = []
    for sp_name, builder_fn, seed in species_builders:
        x_off = lineup_x[sp_name]
        b0, c0 = builder_fn(0, bark_mat, leaf_mat, seed=seed)
        b0.location.x += x_off
        c0.location.x += x_off
        lod0_groups.append((b0, c0))

        # Place LOD1 & LOD2 neatly behind in the .blend source (hidden from preview render)
        b1, c1 = builder_fn(1, bark_mat, leaf_mat, seed=seed + 50)
        b1.location.x += x_off; b1.location.y += 14.0
        c1.location.x += x_off; c1.location.y += 14.0
        b1.hide_render = True; c1.hide_render = True

        bb_png = os.path.join(OUT_DIR, f"{sp_name}_Billboard.png")
        bb_mat = make_alpha_card_material(f"Billboard_{sp_name}", bb_png, None, roughness=0.80, cutoff=0.45)
        qw, qh, zb = billboard_dims[sp_name]
        bb2 = build_billboard_lod2(sp_name, qw, qh, zb, bb_mat)
        bb2.location.x += x_off; bb2.location.y += 24.0
        bb2.hide_render = True

    clump_src = build_grass_clump_object(grass_mat)
    clump_src.location = (0.0, -3.2, 0.0)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"Saved source blend: {BLEND_PATH}")

    render_trees_preview(lod0_groups, grass_mat)
    print("DONE: All P4 tree/grass FBXs, atlases, billboards, .blend, and preview generated successfully.")


if __name__ == "__main__":
    main()
