#!/usr/bin/env python3
"""
Generate 4 physical equirectangular sky panoramas for GRIDROAM (OurWorld)
using Blender 5.x Cycles:
  - Assets/GRIDROAM/Resources/OurWorldSky/Sky_Dawn.png   (sun elevation +4 deg)
  - Assets/GRIDROAM/Resources/OurWorldSky/Sky_Day.png    (sun elevation +55 deg)
  - Assets/GRIDROAM/Resources/OurWorldSky/Sky_Sunset.png (sun elevation +3 deg)
  - Assets/GRIDROAM/Resources/OurWorldSky/Sky_Night.png  (sun elevation -18 deg, stars, city glow, no moon)
Also saves:
  - scripts/blender/blend_sources/sky_panoramas.blend
  - scripts/blender/sky_panoramas_preview.png (2x2 preview)

Run:
  /Applications/Blender.app/Contents/MacOS/Blender -b -P scripts/blender/generate_sky_panoramas.py
"""

import math
import os
import bpy
import numpy as np


SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "GRIDROAM", "Resources", "OurWorldSky")
BLEND_DIR = os.path.join(SCRIPT_DIR, "blend_sources")
BLEND_PATH = os.path.join(BLEND_DIR, "sky_panoramas.blend")
PREVIEW_PATH = os.path.join(SCRIPT_DIR, "sky_panoramas_preview.png")

RES_X = 2048
RES_Y = 1024
SAMPLES = 64

# Verified in Blender 5.3: with camera rotation_euler = (pi/2, 0, 0) looking along +Y,
# sun_rotation = 0.0 places the sun disc at the horizontal center (u = 0.5).
SUN_AZIMUTH_RAD = 0.0


def ensure_dirs():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(BLEND_DIR, exist_ok=True)


def safe_set_attr(obj, attr_name, value):
    if hasattr(obj, attr_name):
        try:
            setattr(obj, attr_name, value)
            return True
        except Exception as exc:
            print(f"[warn] Could not set {obj}.{attr_name} = {value}: {exc}")
    return False


def choose_sky_type(sky_node):
    """Pick physical multi-scattering / Nishita sky type dynamically from Blender enum."""
    enum_items = []
    try:
        enum_items = [e.identifier for e in sky_node.bl_rna.properties["sky_type"].enum_items]
    except Exception:
        pass
    for candidate in ("NISHITA", "MULTIPLE_SCATTERING", "SINGLE_SCATTERING", "HOSEK_WILKIE"):
        if candidate in enum_items:
            sky_node.sky_type = candidate
            return candidate
    return getattr(sky_node, "sky_type", "UNKNOWN")


def get_typed_socket(sockets, name, sock_type=None):
    for s in sockets:
        if s.name == name and (sock_type is None or s.type == sock_type):
            return s
    for s in sockets:
        if s.name == name:
            return s
    raise KeyError(f"Socket '{name}' (type={sock_type}) not found in {[s.name for s in sockets]}")


def new_mix_rgb(nodes, blend_type="MIX", factor=0.5, clamp_factor=True, clamp_result=False, loc=(0, 0)):
    mix = nodes.new("ShaderNodeMix")
    mix.location = loc
    mix.data_type = "RGBA"
    mix.blend_type = blend_type
    mix.clamp_factor = clamp_factor
    mix.clamp_result = clamp_result
    fac_in = get_typed_socket(mix.inputs, "Factor", "VALUE")
    fac_in.default_value = factor
    a_in = get_typed_socket(mix.inputs, "A", "RGBA")
    b_in = get_typed_socket(mix.inputs, "B", "RGBA")
    out = get_typed_socket(mix.outputs, "Result", "RGBA")
    return mix, fac_in, a_in, b_in, out


def new_math(nodes, op, loc=(0, 0), clamp=False):
    n = nodes.new("ShaderNodeMath")
    n.operation = op
    n.use_clamp = clamp
    n.location = loc
    return n


def new_vec_math(nodes, op, loc=(0, 0)):
    n = nodes.new("ShaderNodeVectorMath")
    n.operation = op
    n.location = loc
    return n


def new_map_range(nodes, from_min, from_max, to_min, to_max, interp="SMOOTHSTEP", clamp=True, loc=(0, 0)):
    n = nodes.new("ShaderNodeMapRange")
    n.location = loc
    n.clamp = clamp
    try:
        n.interpolation_type = interp
    except Exception:
        pass
    n.inputs["From Min"].default_value = from_min
    n.inputs["From Max"].default_value = from_max
    n.inputs["To Min"].default_value = to_min
    n.inputs["To Max"].default_value = to_max
    return n


def ensure_world_nodes(world):
    if world.node_tree is None:
        world.use_nodes = True
    return world.node_tree


def setup_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = SAMPLES
    safe_set_attr(scene.cycles, "use_adaptive_sampling", True)
    safe_set_attr(scene.cycles, "adaptive_threshold", 0.01)
    safe_set_attr(scene.cycles, "use_denoising", True)
    safe_set_attr(scene.cycles, "max_bounces", 0)
    safe_set_attr(scene.cycles, "diffuse_bounces", 0)
    safe_set_attr(scene.cycles, "glossy_bounces", 0)
    safe_set_attr(scene.cycles, "transmission_bounces", 0)
    safe_set_attr(scene.cycles, "volume_bounces", 0)

    scene.render.resolution_x = RES_X
    scene.render.resolution_y = RES_Y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.compression = 15

    # Color management: AgX (fallback Filmic) -> 8-bit sRGB PNG
    safe_set_attr(scene.display_settings, "display_device", "sRGB")
    for vt in ("AgX", "Filmic", "Standard"):
        try:
            scene.view_settings.view_transform = vt
            if scene.view_settings.view_transform == vt:
                print(f"[info] Color management view_transform = {vt}")
                break
        except Exception:
            continue

    try:
        scene.view_settings.look = "None"
    except Exception:
        pass
    scene.view_settings.exposure = 0.0
    scene.view_settings.gamma = 1.0

    # Panoramic Equirectangular Camera facing +Y (u = 0.5 is +Y, +Z is up)
    cam_data = bpy.data.cameras.new("SkyPanoCamera")
    cam_data.type = "PANO"
    if hasattr(cam_data, "panorama_type"):
        cam_data.panorama_type = "EQUIRECTANGULAR"
    elif hasattr(cam_data, "cycles") and hasattr(cam_data.cycles, "panorama_type"):
        cam_data.cycles.panorama_type = "EQUIRECTANGULAR"

    safe_set_attr(cam_data, "latitude_min", -math.pi * 0.5)
    safe_set_attr(cam_data, "latitude_max", math.pi * 0.5)
    safe_set_attr(cam_data, "longitude_min", -math.pi)
    safe_set_attr(cam_data, "longitude_max", math.pi)

    cam_obj = bpy.data.objects.new("SkyPanoCamera", cam_data)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = (0.0, 0.0, 0.0)
    cam_obj.rotation_euler = (math.pi * 0.5, 0.0, 0.0)
    scene.camera = cam_obj

    return scene


def configure_sky_node(sky_node, sky_type, elevation_deg, air_density, dust_density, ozone_density, sun_disc, sun_intensity, sun_size_deg=1.35):
    sky_node.sky_type = sky_type
    safe_set_attr(sky_node, "sun_elevation", math.radians(elevation_deg))
    safe_set_attr(sky_node, "sun_rotation", SUN_AZIMUTH_RAD)
    safe_set_attr(sky_node, "altitude", 80.0)
    safe_set_attr(sky_node, "air_density", air_density)
    if hasattr(sky_node, "aerosol_density"):
        safe_set_attr(sky_node, "aerosol_density", dust_density)
    if hasattr(sky_node, "dust_density"):
        safe_set_attr(sky_node, "dust_density", dust_density)
    safe_set_attr(sky_node, "ozone_density", ozone_density)
    safe_set_attr(sky_node, "sun_disc", sun_disc)
    safe_set_attr(sky_node, "sun_intensity", sun_intensity)
    safe_set_attr(sky_node, "sun_size", math.radians(sun_size_deg))
    if sky_type == "HOSEK_WILKIE":
        elev_r = math.radians(elevation_deg)
        safe_set_attr(sky_node, "sun_direction", (0.0, math.cos(elev_r), math.sin(elev_r)))
        safe_set_attr(sky_node, "turbidity", 2.8)
        safe_set_attr(sky_node, "ground_albedo", 0.3)


def add_cloud_layer(nodes, links, dir_out, z_out, cfg, loc_x=0):
    """
    Procedural cumulus cloud mask & directional sun-lit cloud shading:
    - Scales dir.z by 3x so clouds near the horizon look flatter/foreshortened.
    - Multi-octave Noise (scale 2..4, detail 10, roughness 0.6) -> ColorRamp cumulus mask.
    - Horizon thinning: strictly 0 below z < 0.02, smooth rise to z = 0.24.
    - Sun-facing edges warm/bright, shaded side cool blue-grey.
    """
    sep_xyz = nodes.new("ShaderNodeSeparateXYZ")
    sep_xyz.location = (loc_x - 600, 350)
    links.new(dir_out, sep_xyz.inputs["Vector"])

    # Scale z by 3x for realistic horizon foreshortening
    z_mul3 = new_math(nodes, "MULTIPLY", loc=(loc_x - 420, 300))
    z_mul3.inputs[1].default_value = 3.0
    links.new(sep_xyz.outputs["Z"], z_mul3.inputs[0])

    comb_cloud = nodes.new("ShaderNodeCombineXYZ")
    comb_cloud.location = (loc_x - 240, 350)
    links.new(sep_xyz.outputs["X"], comb_cloud.inputs["X"])
    links.new(sep_xyz.outputs["Y"], comb_cloud.inputs["Y"])
    links.new(z_mul3.outputs["Value"], comb_cloud.inputs["Z"])

    vec_off = new_vec_math(nodes, "ADD", loc=(loc_x - 60, 350))
    vec_off.inputs[1].default_value = cfg["cloud_seed_offset"]
    links.new(comb_cloud.outputs["Vector"], vec_off.inputs[0])

    # Primary cumulus FBM noise (scale 2-4, detail 8+, roughness ~0.6)
    noise_main = nodes.new("ShaderNodeTexNoise")
    noise_main.location = (loc_x + 140, 420)
    noise_main.inputs["Scale"].default_value = cfg["cloud_scale"]
    noise_main.inputs["Detail"].default_value = 10.0
    noise_main.inputs["Roughness"].default_value = 0.60
    if "Distortion" in noise_main.inputs:
        noise_main.inputs["Distortion"].default_value = 0.16
    links.new(vec_off.outputs["Vector"], noise_main.inputs["Vector"])

    # Sun-offset sample for 3D self-shadowed cumulus tops & undersides
    elev_rad = math.radians(max(cfg["sun_elevation_deg"], 6.0))
    sun_vec = (0.0, math.cos(elev_rad), math.sin(elev_rad))
    sun_step = (sun_vec[0] * 0.09, sun_vec[1] * 0.09, sun_vec[2] * 0.22)

    vec_sun_off = new_vec_math(nodes, "ADD", loc=(loc_x - 60, 120))
    vec_sun_off.inputs[1].default_value = sun_step
    links.new(vec_off.outputs["Vector"], vec_sun_off.inputs[0])

    noise_sun = nodes.new("ShaderNodeTexNoise")
    noise_sun.location = (loc_x + 140, 120)
    noise_sun.inputs["Scale"].default_value = cfg["cloud_scale"]
    noise_sun.inputs["Detail"].default_value = 8.0
    noise_sun.inputs["Roughness"].default_value = 0.58
    if "Distortion" in noise_sun.inputs:
        noise_sun.inputs["Distortion"].default_value = 0.16
    links.new(vec_sun_off.outputs["Vector"], noise_sun.inputs["Vector"])

    # Cumulus mask ColorRamp (controls target coverage per preset)
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.location = (loc_x + 380, 460)
    ramp.color_ramp.interpolation = "B_SPLINE"
    ramp.color_ramp.elements[0].position = cfg["cloud_ramp_low"]
    ramp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
    ramp.color_ramp.elements[1].position = cfg["cloud_ramp_high"]
    ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
    links.new(noise_main.outputs["Fac"], ramp.inputs["Fac"])

    # Horizon fade: strictly 0 below z < 0.02, smoothstep up to z = 0.22
    horizon_fade = new_map_range(nodes, 0.02, 0.22, 0.0, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(loc_x + 380, 220))
    links.new(z_out, horizon_fade.inputs["Value"])

    mask_mul = new_math(nodes, "MULTIPLY", loc=(loc_x + 640, 360), clamp=True)
    links.new(ramp.outputs["Color"], mask_mul.inputs[0])
    links.new(horizon_fade.outputs["Result"], mask_mul.inputs[1])

    mask_opacity = new_math(nodes, "MULTIPLY", loc=(loc_x + 820, 360), clamp=True)
    mask_opacity.inputs[1].default_value = cfg["cloud_opacity"]
    links.new(mask_mul.outputs["Value"], mask_opacity.inputs[0])

    # Self-shadow term: brighter on sunward/top side of each puff, darker on thick shaded belly
    self_diff = new_math(nodes, "SUBTRACT", loc=(loc_x + 380, -40))
    links.new(noise_main.outputs["Fac"], self_diff.inputs[0])
    links.new(noise_sun.outputs["Fac"], self_diff.inputs[1])

    self_lit = new_map_range(nodes, -0.06, 0.08, 0.12, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(loc_x + 560, -40))
    links.new(self_diff.outputs["Value"], self_lit.inputs["Value"])

    # Broad directional sun alignment: dot(dir, sun_vec)
    sun_dot = new_vec_math(nodes, "DOT_PRODUCT", loc=(loc_x + 380, -280))
    sun_dot.inputs[1].default_value = sun_vec
    links.new(dir_out, sun_dot.inputs[0])

    sun_glow = new_map_range(nodes, -0.30, 1.0, 0.0, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(loc_x + 560, -280))
    links.new(sun_dot.outputs["Value"], sun_glow.inputs["Value"])

    sun_pow = new_math(nodes, "POWER", loc=(loc_x + 740, -280), clamp=True)
    sun_pow.inputs[1].default_value = 2.0
    links.new(sun_glow.outputs["Result"], sun_pow.inputs[0])

    sun_boost = new_math(nodes, "MULTIPLY", loc=(loc_x + 740, -120))
    sun_boost.inputs[1].default_value = 0.50
    links.new(sun_pow.outputs["Value"], sun_boost.inputs[0])

    lit_blend = new_math(nodes, "ADD", loc=(loc_x + 920, -100), clamp=True)
    links.new(self_lit.outputs["Result"], lit_blend.inputs[0])
    links.new(sun_boost.outputs["Value"], lit_blend.inputs[1])

    _, shade_fac, col_shadow_in, col_lit_in, cloud_base_out = new_mix_rgb(
        nodes, "MIX", clamp_factor=True, clamp_result=False, loc=(loc_x + 1120, -40)
    )
    links.new(lit_blend.outputs["Value"], shade_fac)
    col_shadow_in.default_value = (*cfg["cloud_shadow_col"], 1.0)
    col_lit_in.default_value = (*cfg["cloud_lit_col"], 1.0)

    # Silver-lining warm rim on thin cloud edges near the sun
    inv_density = new_map_range(nodes, 0.20, 0.92, 1.0, 0.12, interp="LINEAR", clamp=True, loc=(loc_x + 920, -320))
    links.new(ramp.outputs["Color"], inv_density.inputs["Value"])

    silver_mask = new_math(nodes, "MULTIPLY", loc=(loc_x + 1120, -260), clamp=True)
    links.new(sun_pow.outputs["Value"], silver_mask.inputs[0])
    links.new(inv_density.outputs["Result"], silver_mask.inputs[1])

    _, silver_fac, silver_a, silver_b, cloud_col_out = new_mix_rgb(
        nodes, "ADD", clamp_factor=True, clamp_result=False, loc=(loc_x + 1340, -40)
    )
    links.new(silver_mask.outputs["Value"], silver_fac)
    links.new(cloud_base_out, silver_a)
    silver_b.default_value = (*cfg["cloud_rim_col"], 1.0)

    return mask_opacity.outputs["Value"], cloud_col_out


def build_physical_sky_world(name, cfg):
    world = bpy.data.worlds.new(name)
    world.use_fake_user = True
    nt = ensure_world_nodes(world)
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    tex_coord = nodes.new("ShaderNodeTexCoord")
    tex_coord.location = (-1400, 0)
    dir_norm = new_vec_math(nodes, "NORMALIZE", loc=(-1200, 0))
    links.new(tex_coord.outputs["Generated"], dir_norm.inputs[0])

    sep_z = nodes.new("ShaderNodeSeparateXYZ")
    sep_z.location = (-1000, -180)
    links.new(dir_norm.outputs["Vector"], sep_z.inputs["Vector"])

    # Physical sky texture
    sky_main = nodes.new("ShaderNodeTexSky")
    sky_main.location = (-720, 620)
    sky_type = choose_sky_type(sky_main)
    print(f"[info] {name}: sky_type = {sky_type}, elev = {cfg['sun_elevation_deg']} deg")
    configure_sky_node(
        sky_main,
        sky_type=sky_type,
        elevation_deg=cfg["sun_elevation_deg"],
        air_density=cfg["air_density"],
        dust_density=cfg["dust_density"],
        ozone_density=cfg["ozone_density"],
        sun_disc=True,
        sun_intensity=cfg["sun_intensity"],
        sun_size_deg=cfg.get("sun_size_deg", 1.35),
    )

    # Scale physical radiance into clean AgX working range (~0..2)
    s_mul = cfg["sky_radiance_scale"]
    _, sc_fac, sc_a, sc_b, current_sky_out = new_mix_rgb(
        nodes, "MULTIPLY", factor=1.0, clamp_factor=True, clamp_result=False, loc=(-460, 620)
    )
    links.new(sky_main.outputs["Color"], sc_a)
    sc_b.default_value = (s_mul, s_mul, s_mul, 1.0)

    # Optional subtle warm/rose tint (for rich orange/pink sunset & warm dawn)
    if cfg.get("sky_tint") is not None:
        prev_out = current_sky_out
        _, tint_fac, tint_a, tint_b, current_sky_out = new_mix_rgb(
            nodes, "MULTIPLY", factor=cfg.get("sky_tint_fac", 1.0), clamp_factor=True, clamp_result=False, loc=(-240, 620)
        )
        links.new(prev_out, tint_a)
        tint_b.default_value = (*cfg["sky_tint"], 1.0)

    # Optional subtle horizon atmospheric glow (Sunset/Dawn warmth along horizon band)
    if cfg.get("horizon_glow_col") is not None:
        prev_out = current_sky_out
        hg_band = new_map_range(nodes, 0.0, 0.24, 1.0, 0.0, interp="SMOOTHSTEP", clamp=True, loc=(-420, 400))
        links.new(sep_z.outputs["Z"], hg_band.inputs["Value"])
        hg_pos = new_map_range(nodes, -0.02, 0.02, 0.0, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(-420, 200))
        links.new(sep_z.outputs["Z"], hg_pos.inputs["Value"])
        hg_mask = new_math(nodes, "MULTIPLY", loc=(-220, 340), clamp=True)
        links.new(hg_band.outputs["Result"], hg_mask.inputs[0])
        links.new(hg_pos.outputs["Result"], hg_mask.inputs[1])

        _, hg_fac, hg_a, hg_b, current_sky_out = new_mix_rgb(
            nodes, "ADD", clamp_factor=True, clamp_result=False, loc=(-20, 560)
        )
        links.new(hg_mask.outputs["Value"], hg_fac)
        links.new(prev_out, hg_a)
        hg_b.default_value = (*cfg["horizon_glow_col"], 1.0)

    # Procedural cumulus clouds
    cloud_mask_out, cloud_col_out = add_cloud_layer(nodes, links, dir_norm.outputs["Vector"], sep_z.outputs["Z"], cfg, loc_x=180)

    _, cm_fac, cm_a, cm_b, sky_with_clouds = new_mix_rgb(
        nodes, "MIX", clamp_factor=True, clamp_result=False, loc=(1680, 340)
    )
    links.new(cloud_mask_out, cm_fac)
    links.new(current_sky_out, cm_a)
    links.new(cloud_col_out, cm_b)

    # Below horizon (z < 0): never black — flat hazy tone ~60% darker than horizon,
    # with gentle warm/cool variation toward nadir for clean grounding.
    nadir_t = new_map_range(nodes, -0.55, 0.0, 0.0, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(1340, -340))
    links.new(sep_z.outputs["Z"], nadir_t.inputs["Value"])

    _, g_fac, g_nadir, g_horiz, ground_out = new_mix_rgb(
        nodes, "MIX", clamp_factor=True, clamp_result=False, loc=(1620, -320)
    )
    links.new(nadir_t.outputs["Result"], g_fac)
    g_nadir.default_value = (*cfg["ground_nadir_col"], 1.0)
    g_horiz.default_value = (*cfg["ground_haze_col"], 1.0)

    # Smooth horizon blend across z in [-0.03, 0.015]
    above_mask = new_map_range(nodes, -0.03, 0.015, 0.0, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(1680, -60))
    links.new(sep_z.outputs["Z"], above_mask.inputs["Value"])

    _, fin_fac, fin_a, fin_b, final_col = new_mix_rgb(
        nodes, "MIX", clamp_factor=True, clamp_result=False, loc=(1920, 220)
    )
    links.new(above_mask.outputs["Result"], fin_fac)
    links.new(ground_out, fin_a)
    links.new(sky_with_clouds, fin_b)

    bg = nodes.new("ShaderNodeBackground")
    bg.location = (2160, 220)
    bg.inputs["Strength"].default_value = 1.0
    links.new(final_col, bg.inputs["Color"])

    out = nodes.new("ShaderNodeOutputWorld")
    out.location = (2380, 220)
    links.new(bg.outputs["Background"], out.inputs["Surface"])

    return world


def build_night_sky_world(name, cfg):
    """
    Sky_Night (sun -18 deg):
    - Deep navy vertical gradient (never pitch black!)
    - Subtle warm orange Istanbul city-light glow along horizon
    - Crisp Voronoi stars (2 layers, visible under AgX + denoise, faded near horizon, hidden behind clouds)
    - 25% coverage dark silver-indigo procedural clouds
    - NO moon
    - Below horizon (z < 0): 60% darkened hazy flat navy tone
    """
    world = bpy.data.worlds.new(name)
    world.use_fake_user = True
    nt = ensure_world_nodes(world)
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    tex_coord = nodes.new("ShaderNodeTexCoord")
    tex_coord.location = (-1400, 0)
    dir_norm = new_vec_math(nodes, "NORMALIZE", loc=(-1200, 0))
    links.new(tex_coord.outputs["Generated"], dir_norm.inputs[0])

    sep_z = nodes.new("ShaderNodeSeparateXYZ")
    sep_z.location = (-1000, -180)
    links.new(dir_norm.outputs["Vector"], sep_z.inputs["Vector"])

    # Deep navy gradient (horizon -> mid-sky -> zenith)
    z_grad_range = new_map_range(nodes, 0.0, 0.85, 0.0, 1.0, interp="LINEAR", clamp=True, loc=(-760, 520))
    links.new(sep_z.outputs["Z"], z_grad_range.inputs["Value"])

    sky_ramp = nodes.new("ShaderNodeValToRGB")
    sky_ramp.location = (-520, 520)
    sky_ramp.color_ramp.interpolation = "B_SPLINE"
    sky_ramp.color_ramp.elements[0].position = 0.0
    sky_ramp.color_ramp.elements[0].color = (0.044, 0.066, 0.145, 1.0)  # Hazy deep navy horizon
    e_mid = sky_ramp.color_ramp.elements.new(0.28)
    e_mid.color = (0.019, 0.034, 0.094, 1.0)  # Deep royal navy
    sky_ramp.color_ramp.elements[-1].position = 1.0
    sky_ramp.color_ramp.elements[-1].color = (0.008, 0.017, 0.052, 1.0)  # Midnight indigo zenith
    links.new(z_grad_range.outputs["Result"], sky_ramp.inputs["Fac"])

    # Subtle warm orange city-light glow on horizon
    city_noise = nodes.new("ShaderNodeTexNoise")
    city_noise.location = (-760, 260)
    city_noise.inputs["Scale"].default_value = 3.2
    city_noise.inputs["Detail"].default_value = 4.0
    city_noise.inputs["Roughness"].default_value = 0.55
    links.new(dir_norm.outputs["Vector"], city_noise.inputs["Vector"])

    city_az = new_map_range(nodes, 0.30, 0.72, 0.45, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(-520, 260))
    links.new(city_noise.outputs["Fac"], city_az.inputs["Value"])

    city_vert = new_map_range(nodes, 0.0, 0.14, 1.0, 0.0, interp="SMOOTHSTEP", clamp=True, loc=(-520, 60))
    links.new(sep_z.outputs["Z"], city_vert.inputs["Value"])

    city_pow = new_math(nodes, "POWER", loc=(-340, 60), clamp=True)
    city_pow.inputs[1].default_value = 2.0
    links.new(city_vert.outputs["Result"], city_pow.inputs[0])

    city_mask = new_math(nodes, "MULTIPLY", loc=(-160, 180), clamp=True)
    links.new(city_az.outputs["Result"], city_mask.inputs[0])
    links.new(city_pow.outputs["Value"], city_mask.inputs[1])

    _, cg_fac, cg_a, cg_b, sky_with_city = new_mix_rgb(
        nodes, "ADD", clamp_factor=True, clamp_result=False, loc=(80, 480)
    )
    links.new(city_mask.outputs["Value"], cg_fac)
    links.new(sky_ramp.outputs["Color"], cg_a)
    cg_b.default_value = (0.072, 0.036, 0.013, 1.0)  # Very subtle warm orange city-light glow

    # Starfield Layer 1 (brighter distinct stars via Voronoi, sized cleanly for 2048x1024 + denoise)
    vor1 = nodes.new("ShaderNodeTexVoronoi")
    vor1.location = (-760, -340)
    vor1.inputs["Scale"].default_value = 95.0
    if "Randomness" in vor1.inputs:
        vor1.inputs["Randomness"].default_value = 1.0
    links.new(dir_norm.outputs["Vector"], vor1.inputs["Vector"])

    star1_dot = new_map_range(nodes, 0.0, 0.095, 1.0, 0.0, interp="SMOOTHSTEP", clamp=True, loc=(-520, -300))
    links.new(vor1.outputs["Distance"], star1_dot.inputs["Value"])

    star1_sharp = new_math(nodes, "POWER", loc=(-340, -300), clamp=True)
    star1_sharp.inputs[1].default_value = 2.2
    links.new(star1_dot.outputs["Result"], star1_sharp.inputs[0])

    sep_vor1 = nodes.new("ShaderNodeSeparateColor")
    sep_vor1.location = (-520, -480)
    links.new(vor1.outputs["Color"], sep_vor1.inputs["Color"])

    star1_keep = new_map_range(nodes, 0.78, 0.99, 0.0, 1.0, interp="LINEAR", clamp=True, loc=(-340, -480))
    links.new(sep_vor1.outputs["Red"], star1_keep.inputs["Value"])

    star1_val = new_math(nodes, "MULTIPLY", loc=(-140, -360), clamp=True)
    links.new(star1_sharp.outputs["Value"], star1_val.inputs[0])
    links.new(star1_keep.outputs["Result"], star1_val.inputs[1])

    # Starfield Layer 2 (smaller faint stars)
    vor2 = nodes.new("ShaderNodeTexVoronoi")
    vor2.location = (-760, -680)
    vor2.inputs["Scale"].default_value = 185.0
    if "Randomness" in vor2.inputs:
        vor2.inputs["Randomness"].default_value = 1.0
    links.new(dir_norm.outputs["Vector"], vor2.inputs["Vector"])

    star2_dot = new_map_range(nodes, 0.0, 0.088, 0.55, 0.0, interp="SMOOTHSTEP", clamp=True, loc=(-520, -680))
    links.new(vor2.outputs["Distance"], star2_dot.inputs["Value"])

    sep_vor2 = nodes.new("ShaderNodeSeparateColor")
    sep_vor2.location = (-520, -860)
    links.new(vor2.outputs["Color"], sep_vor2.inputs["Color"])

    star2_keep = new_map_range(nodes, 0.72, 0.98, 0.0, 1.0, interp="LINEAR", clamp=True, loc=(-340, -860))
    links.new(sep_vor2.outputs["Green"], star2_keep.inputs["Value"])

    star2_val = new_math(nodes, "MULTIPLY", loc=(-140, -720), clamp=True)
    links.new(star2_dot.outputs["Result"], star2_val.inputs[0])
    links.new(star2_keep.outputs["Result"], star2_val.inputs[1])

    stars_sum = new_math(nodes, "ADD", loc=(40, -520), clamp=True)
    links.new(star1_val.outputs["Value"], stars_sum.inputs[0])
    links.new(star2_val.outputs["Value"], stars_sum.inputs[1])

    # Fade stars near horizon (z < 0.05 -> 0)
    star_z_fade = new_map_range(nodes, 0.05, 0.22, 0.0, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(40, -720))
    links.new(sep_z.outputs["Z"], star_z_fade.inputs["Value"])

    stars_above = new_math(nodes, "MULTIPLY", loc=(240, -560), clamp=True)
    links.new(stars_sum.outputs["Value"], stars_above.inputs[0])
    links.new(star_z_fade.outputs["Result"], stars_above.inputs[1])

    # Night clouds (25% coverage)
    cloud_mask_out, cloud_col_out = add_cloud_layer(nodes, links, dir_norm.outputs["Vector"], sep_z.outputs["Z"], cfg, loc_x=380)

    # Occlude stars behind clouds
    inv_cloud = new_math(nodes, "SUBTRACT", loc=(1420, -480), clamp=True)
    inv_cloud.inputs[0].default_value = 1.0
    links.new(cloud_mask_out, inv_cloud.inputs[1])

    stars_vis = new_math(nodes, "MULTIPLY", loc=(1600, -520), clamp=True)
    links.new(stars_above.outputs["Value"], stars_vis.inputs[0])
    links.new(inv_cloud.outputs["Value"], stars_vis.inputs[1])

    # Luminous crisp cool-white stars
    _, st_fac, st_a, st_b, sky_with_stars = new_mix_rgb(
        nodes, "ADD", clamp_factor=True, clamp_result=False, loc=(1760, 480)
    )
    links.new(stars_vis.outputs["Value"], st_fac)
    links.new(sky_with_city, st_a)
    st_b.default_value = (2.80, 3.05, 3.60, 1.0)

    # Blend night clouds over starry navy sky
    _, nc_fac, nc_a, nc_b, upper_night = new_mix_rgb(
        nodes, "MIX", clamp_factor=True, clamp_result=False, loc=(1980, 380)
    )
    links.new(cloud_mask_out, nc_fac)
    links.new(sky_with_stars, nc_a)
    links.new(cloud_col_out, nc_b)

    # Below horizon (z < 0): 60% darkened hazy flat navy tone (never black, darker than sky horizon!)
    above_mask = new_map_range(nodes, -0.035, 0.015, 0.0, 1.0, interp="SMOOTHSTEP", clamp=True, loc=(1980, 40))
    links.new(sep_z.outputs["Z"], above_mask.inputs["Value"])

    _, fin_fac, fin_a, fin_b, final_col = new_mix_rgb(
        nodes, "MIX", clamp_factor=True, clamp_result=False, loc=(2200, 260)
    )
    links.new(above_mask.outputs["Result"], fin_fac)
    fin_a.default_value = (0.011, 0.014, 0.026, 1.0)
    links.new(upper_night, fin_b)

    bg = nodes.new("ShaderNodeBackground")
    bg.location = (2420, 260)
    bg.inputs["Strength"].default_value = 1.0
    links.new(final_col, bg.inputs["Color"])

    out = nodes.new("ShaderNodeOutputWorld")
    out.location = (2640, 260)
    links.new(bg.outputs["Background"], out.inputs["Surface"])

    return world


PRESETS = [
    {
        "key": "Sky_Dawn",
        "kind": "physical",
        "sun_elevation_deg": 4.0,
        "air_density": 1.15,
        "dust_density": 1.85,
        "ozone_density": 1.0,
        "sun_intensity": 0.45,
        "sun_size_deg": 1.45,
        "sky_radiance_scale": 0.24,
        "sky_tint": (1.02, 0.96, 0.98),
        "sky_tint_fac": 0.30,
        "horizon_glow_col": (0.14, 0.08, 0.06),
        # ~30% cloud coverage
        "cloud_scale": 2.9,
        "cloud_ramp_low": 0.535,
        "cloud_ramp_high": 0.700,
        "cloud_opacity": 0.88,
        "cloud_seed_offset": (1.7, 0.4, 0.9),
        "cloud_lit_col": (1.35, 0.80, 0.50),
        "cloud_shadow_col": (0.14, 0.17, 0.28),
        "cloud_rim_col": (1.15, 0.56, 0.26),
        "ground_haze_col": (0.09, 0.08, 0.10),
        "ground_nadir_col": (0.06, 0.06, 0.08),
    },
    {
        "key": "Sky_Day",
        "kind": "physical",
        "sun_elevation_deg": 55.0,
        "air_density": 1.10,
        "dust_density": 1.65,
        "ozone_density": 1.0,
        "sun_intensity": 0.35,
        "sun_size_deg": 1.30,
        "sky_radiance_scale": 0.048,
        "sky_tint": None,
        "horizon_glow_col": None,
        # ~35% cloud coverage
        "cloud_scale": 2.7,
        "cloud_ramp_low": 0.515,
        "cloud_ramp_high": 0.680,
        "cloud_opacity": 0.92,
        "cloud_seed_offset": (4.2, -1.3, 2.1),
        "cloud_lit_col": (1.50, 1.45, 1.36),
        "cloud_shadow_col": (0.28, 0.36, 0.50),
        "cloud_rim_col": (0.75, 0.70, 0.58),
        "ground_haze_col": (0.13, 0.16, 0.21),
        "ground_nadir_col": (0.09, 0.11, 0.15),
    },
    {
        "key": "Sky_Sunset",
        "kind": "physical",
        "sun_elevation_deg": 3.0,
        "air_density": 1.25,
        "dust_density": 2.0,
        "ozone_density": 1.0,
        "sun_intensity": 0.50,
        "sun_size_deg": 1.55,
        "sky_radiance_scale": 0.30,
        "sky_tint": (1.16, 0.80, 0.86),
        "sky_tint_fac": 0.55,
        "horizon_glow_col": (0.24, 0.08, 0.07),
        # ~40% cloud coverage
        "cloud_scale": 2.6,
        "cloud_ramp_low": 0.495,
        "cloud_ramp_high": 0.660,
        "cloud_opacity": 0.90,
        "cloud_seed_offset": (-2.5, 3.1, -0.7),
        "cloud_lit_col": (1.60, 0.60, 0.36),
        "cloud_shadow_col": (0.13, 0.11, 0.22),
        "cloud_rim_col": (1.35, 0.46, 0.24),
        "ground_haze_col": (0.08, 0.05, 0.07),
        "ground_nadir_col": (0.05, 0.04, 0.06),
    },
    {
        "key": "Sky_Night",
        "kind": "night",
        "sun_elevation_deg": -18.0,
        # ~25% cloud coverage
        "cloud_scale": 3.1,
        "cloud_ramp_low": 0.555,
        "cloud_ramp_high": 0.720,
        "cloud_opacity": 0.76,
        "cloud_seed_offset": (7.3, -4.6, 1.4),
        "cloud_lit_col": (0.066, 0.084, 0.142),
        "cloud_shadow_col": (0.016, 0.024, 0.054),
        "cloud_rim_col": (0.020, 0.024, 0.040),
    },
]


def load_image_rgb_array(filepath):
    img = bpy.data.images.load(filepath, check_existing=False)
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))[:, :, :3]


def analyze_render(key, filepath):
    rgb = load_image_rgb_array(filepath)
    h, w, _ = rgb.shape
    luma = 0.2126 * rgb[:, :, 0] + 0.7152 * rgb[:, :, 1] + 0.0722 * rgb[:, :, 2]
    upper = luma[h // 2 :, :]
    lower = luma[: h // 2, :]
    max_idx = int(np.argmax(upper))
    max_y_rel, max_x = divmod(max_idx, w)
    u_sun = max_x / float(w)
    v_sun = (h // 2 + max_y_rel) / float(h)
    print(
        f"[stats] {key}: {w}x{h} | upper_mean={upper.mean():.3f}, lower_mean={lower.mean():.3f}, "
        f"max={upper.max():.3f}, brightest_uv=({u_sun:.3f}, {v_sun:.3f})"
    )
    return rgb


def create_preview_grid(rendered_arrays, preview_path):
    """Compose a 2x2 preview PNG (Top: Dawn | Day, Bottom: Sunset | Night)."""
    tile_h = RES_Y // 2  # 512
    tile_w = RES_X // 2  # 1024

    def downsample_2x(arr):
        return arr.reshape((tile_h, 2, tile_w, 2, 3)).mean(axis=(1, 3))

    dawn = downsample_2x(rendered_arrays["Sky_Dawn"])
    day = downsample_2x(rendered_arrays["Sky_Day"])
    sunset = downsample_2x(rendered_arrays["Sky_Sunset"])
    night = downsample_2x(rendered_arrays["Sky_Night"])

    grid = np.zeros((tile_h * 2, tile_w * 2, 4), dtype=np.float32)
    # Blender pixel buffer is bottom-to-top
    grid[tile_h:, :tile_w, :3] = dawn
    grid[tile_h:, tile_w:, :3] = day
    grid[:tile_h, :tile_w, :3] = sunset
    grid[:tile_h, tile_w:, :3] = night
    grid[:, :, 3] = 1.0

    grid[tile_h - 2 : tile_h + 2, :, :3] = 0.08
    grid[:, tile_w - 2 : tile_w + 2, :3] = 0.08

    prev_img = bpy.data.images.new(
        "SkyPanoramasPreview", width=tile_w * 2, height=tile_h * 2, alpha=False
    )
    prev_img.pixels.foreach_set(grid.ravel())
    prev_img.filepath_raw = preview_path
    prev_img.file_format = "PNG"
    prev_img.save()
    bpy.data.images.remove(prev_img)
    print(f"[ok] Saved 2x2 preview: {preview_path}")


def main():
    ensure_dirs()
    scene = setup_scene()

    worlds = {}
    for cfg in PRESETS:
        wname = f"World_{cfg['key']}"
        if cfg["kind"] == "night":
            worlds[cfg["key"]] = build_night_sky_world(wname, cfg)
        else:
            worlds[cfg["key"]] = build_physical_sky_world(wname, cfg)

    scene.world = worlds["Sky_Day"]
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[ok] Saved source .blend: {BLEND_PATH}")

    rendered_arrays = {}
    for cfg in PRESETS:
        key = cfg["key"]
        out_path = os.path.join(OUT_DIR, f"{key}.png")
        scene.world = worlds[key]
        scene.render.filepath = out_path
        print(f"[render] Rendering {key} -> {out_path} ({RES_X}x{RES_Y}, {SAMPLES} samples)...")
        bpy.ops.render.render(write_still=True)
        rendered_arrays[key] = analyze_render(key, out_path)

    create_preview_grid(rendered_arrays, PREVIEW_PATH)
    print("[done] All 4 sky panoramas + preview generated successfully.")


if __name__ == "__main__":
    main()
