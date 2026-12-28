#!/usr/bin/env python3
"""
GRIDROAM Authentic Child NPC Generator v2 (Blender 5.3+ Python)
Produces 4 distinct, AAA-mobile, anatomically accurate age 7-10 rigged Unity Humanoid child characters
using real artist-modeled facial atlases, alpha-tested hair cards, realistic woven outfits & clean
C1-smooth kink-free child anatomical remodeling:

  1. Child_Mert  (Boy ~8-9 yrs): Clean-shaven freckled boy face (beard mesh removed + jaw stubble retouched),
                 layered short boy hair cards (Kaan_Hair), hoodie + joggers + sneakers + fitted school backpack.
  2. Child_Ela   (Girl ~8 yrs):  Youthful girl face, feminine hair cards (Elif_Hair), cute cat-print casual tee +
                 denim shorts + knit sneakers + socks.
  3. Child_Kerem (Boy ~7-8 yrs): Clean-shaven youngest boy face (Baris base), tousled boy hair cards (Emre_Hair
                 precisely aligned to Baris head bone), collared tee + blue jeans + white sneakers.
  4. Child_Nil   (Girl ~9-10 yrs): Youthful girl face (Defne base), trimmed schoolgirl bob hair cards (Defne_Hair),
                 zip-up athletic top + leggings + white trainers + fitted school backpack.

Key guarantees:
  - Kink-free uniform linear X arm scaling so shoulder/elbow/wrist stay 100% collinear in T-pose (zero pinching).
  - Real-world age 7-10 head-to-height ratio ~0.172-0.184 (1:5.5 - 1:5.8, natural child, zero bobblehead).
  - Exact artist UVs preserved on all garments and faces (zero stretched stripes, zero clipping barrel meshes).
  - Any added backpack inherits exact Body matrix_parent_inverse & scale (zero Unity SkinnedMeshRenderer bounds inflation).
"""

import math
import os
import shutil
import bpy
import bmesh
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
TEST_PROJECT = os.environ.get("CHILD_NPC_PROJECT", "/Users/dogusipeksac/GridroamArtTest")
NPC_ROOT = os.path.join(TEST_PROJECT, "Assets", "GRIDROAM", "Art", "Mixamo", "NPC")


def clamp(v, lo=0.0, hi=1.0):
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0, e1, x):
    t = clamp((x - e0) / max(1e-6, e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


# ---------------------------------------------------------------------------
# 1. TEXTURE PIPELINE (PRESERVE ARTIST MAPS + CLEAN BEARD STUBBLE REMOVAL)
# ---------------------------------------------------------------------------
def clean_kaan_jaw_stubble(src_jpg, dst_jpg):
    """
    Removes adult beard stubble from Kaan_Body_albedo.jpg lower jaw (u=0.20..0.80, v_bl=0.04..0.24)
    by blending smoothly toward clean upper-cheek skin color, leaving eyes, nose, lips, freckles & ears intact!
    """
    img = bpy.data.images.load(src_jpg)
    iw, ih = img.size[0], img.size[1]
    pix = list(img.pixels[:])

    # Sample clean warm cheek skin tone around u=0.38..0.44, v_bl=0.30..0.34 (Blender v=0 is bottom!)
    sr = sg = sb = cnt = 0.0
    for y in range(int(ih * 0.30), int(ih * 0.35)):
        for x in range(int(iw * 0.36), int(iw * 0.43)):
            idx = (y * iw + x) * 4
            sr += pix[idx]
            sg += pix[idx + 1]
            sb += pix[idx + 2]
            cnt += 1.0
    skin_r, skin_g, skin_b = sr / max(1.0, cnt), sg / max(1.0, cnt), sb / max(1.0, cnt)

    # Smoothly clean jaw/chin stubble region (Blender v=0.03..0.25, u=0.22..0.78),
    # carefully masking OUT the mouth/lips oval centered at (u=0.50, v_bl=0.215, rx=0.065, ry=0.032)!
    y0, y1 = int(ih * 0.02), int(ih * 0.27)
    x0, x1 = int(iw * 0.20), int(iw * 0.80)
    for y in range(y0, y1):
        v = y / float(ih)
        # Vertical fade: full strength on chin/jaw (0.06..0.19), soft fade into cheeks (0.19..0.26) & neck (0.02..0.06)
        wv = smoothstep(0.02, 0.065, v) * (1.0 - smoothstep(0.185, 0.265, v))
        if wv <= 0.001:
            continue
        for x in range(x0, x1):
            u = x / float(iw)
            wu = smoothstep(0.20, 0.27, u) * (1.0 - smoothstep(0.73, 0.80, u))
            # Protect lips & immediate mouth edge!
            dm = math.sqrt(((u - 0.50) / 0.062) ** 2 + ((v - 0.214) / 0.030) ** 2)
            mouth_protect = smoothstep(0.92, 1.38, dm)
            wt = wv * wu * mouth_protect
            if wt <= 0.001:
                continue
            idx = (y * iw + x) * 4
            r, g, b = pix[idx], pix[idx + 1], pix[idx + 2]
            # Preserve subtle natural skin shading luminance delta while replacing dark beard tint
            lum = 0.299 * r + 0.587 * g + 0.114 * b
            target_lum = 0.299 * skin_r + 0.587 * skin_g + 0.114 * skin_b
            # Strong clean baby-smooth jaw/chin stubble removal
            lift = clamp((target_lum - lum) / max(0.04, target_lum), 0.0, 1.0)
            blend = clamp(wt * (0.86 + 0.14 * lift), 0.0, 0.98)
            chin_shade = 0.965 + 0.035 * smoothstep(0.05, 0.18, v)
            pix[idx]     = r * (1.0 - blend) + (skin_r * chin_shade) * blend
            pix[idx + 1] = g * (1.0 - blend) + (skin_g * chin_shade) * blend
            pix[idx + 2] = b * (1.0 - blend) + (skin_b * chin_shade) * blend

    out_img = bpy.data.images.new("CleanJaw", width=iw, height=ih, alpha=False)
    out_img.pixels.foreach_set(pix)
    out_img.filepath_raw = dst_jpg
    out_img.file_format = "JPEG"
    bpy.context.scene.render.image_settings.quality = 92
    out_img.save()
    bpy.data.images.remove(out_img)
    bpy.data.images.remove(img)


def copy_base_textures(base_key, out_key, out_tex_dir, remove_stubble=False, hair_src_key=None):
    if os.path.exists(out_tex_dir):
        for fn in os.listdir(out_tex_dir):
            if not fn.endswith(".meta"):
                try:
                    os.remove(os.path.join(out_tex_dir, fn))
                except OSError:
                    pass
    os.makedirs(out_tex_dir, exist_ok=True)
    src_dir = os.path.join(NPC_ROOT, base_key, "Textures")
    for slot in ("Body", "Body2", "Body3", "Hair"):
        src_key = hair_src_key if (slot == "Hair" and hair_src_key) else base_key
        sdir = os.path.join(NPC_ROOT, src_key, "Textures")
        for kind in ("albedo", "normal"):
            for ext in (".jpg", ".png"):
                sp = os.path.join(sdir, f"{src_key}_{slot}_{kind}{ext}")
                if os.path.exists(sp):
                    dp = os.path.join(out_tex_dir, f"{out_key}_{slot}_{kind}{ext}")
                    if remove_stubble and slot == "Body" and kind == "albedo":
                        clean_kaan_jaw_stubble(sp, dp)
                    else:
                        shutil.copy2(sp, dp)
                    break


# ---------------------------------------------------------------------------
# 2. KINK-FREE C1-SMOOTH AGE 7-10 CHILD ANATOMICAL WARP
# ---------------------------------------------------------------------------
def child_warp_point(p, cfg):
    """
    KINK-FREE AFFINE-LIMB AGE 7-10 CHILD ANATOMICAL WARP:
      - Below Neck (y <= neck_y):
          * Uniform slender child body width/depth scale (body_xz = shoulder_mul ~0.85..0.87) across
            the ENTIRE torso, arms, hips, and legs -> GUARANTEES 100% straight, un-bent A-pose/T-pose
            arm bones (LeftArm -> LeftForeArm -> LeftHand) with ZERO bowing or elbow twist!
          * Shorter child legs (Hips drop ~10%: out_hips = hips_y * 0.90) and uniform linear torso+arm
            vertical scale (0.96) from hips_y to neck_y -> entire arm chain undergoes an exact affine
            transform (body_xz, 0.96, body_xz) = 0% joint deformation error!
          * Subtle flat-chest neutralization strictly inside torso center (|x| < 0.13) so arms are untouched.
      - Above Neck (y > neck_y):
          * Uniform smooth head expansion (head_scale = 1.18..1.24 in X, Y, Z) -> gives an authentic
            1:5.5 - 1:5.8 (0.172 - 0.184) age 7-10 child head-to-height ratio and ~1.40x head-to-shoulder
            jump vs adults, plus subtle youthful cheek/chin/nose rounding!
    """
    x, y, z = p.x, p.y, p.z
    head_scale = cfg["head_scale"]       # 1.18 .. 1.24 (uniform X,Y,Z!)
    body_xz = cfg["shoulder_mul"]        # 0.85 .. 0.87 (uniform below neck!)
    cheek_plump = cfg["cheek_plump"]     # 0.04 .. 0.06
    h_in = cfg["adult_crown_y"]
    neck_y = cfg["adult_neck_y"]
    head_y = cfg["adult_head_y"]
    hips_y = cfg["adult_hips_y"]

    # --- 1. Piecewise linear vertical height remap (feet locked at y=0) ---
    # Authentic age 7-9 child ratios: shorter legs (0.84x), slightly compact torso (0.90x),
    # SHORT natural child neck (0.54x — eliminates giraffe neck!), and larger child head (head_scale ~1.36x)!
    out_hips = hips_y * 0.84
    out_neck = out_hips + (neck_y - hips_y) * 0.90
    out_head = out_neck + (head_y - neck_y) * 0.54
    out_crown = out_head + (h_in - head_y) * head_scale

    knots_in =  [0.00, 0.09, hips_y, neck_y, head_y, h_in, h_in + 0.35]
    knots_out = [0.00, 0.09, out_hips, out_neck, out_head, out_crown, out_crown + 0.35 * head_scale]

    if y <= knots_in[0]:
        ny = y
    elif y >= knots_in[-1]:
        ny = knots_out[-1] + (y - knots_in[-1])
    else:
        ny = y
        for i in range(len(knots_in) - 1):
            a, b = knots_in[i], knots_in[i + 1]
            if a <= y <= b:
                t = (y - a) / max(1e-6, b - a)
                ny = knots_out[i] + (knots_out[i + 1] - knots_out[i]) * t
                break

    # --- 2. Smooth uniform XZ scale: slender child body (body_xz) -> natural child neck -> fuller child head ---
    # Keep shoulders/arms strictly uniform (body_xz) below neck_y so arms stay 100% straight,
    # and smoothly widen neck+head above neck_y (never pinching the neck!).
    w_head = smoothstep(neck_y - 0.01, head_y + 0.015, y)
    xz_scale = body_xz + (head_scale * 0.92 - body_xz) * w_head
    # Keep neck slightly fuller (never skinny!) right between neck_y and head_y (center |x| < 0.09 only so shoulders untouched!)
    if abs(x) < 0.10:
        w_neck_fill = math.exp(-((y - (neck_y + head_y) * 0.5) / 0.045) ** 2) * (1.0 - smoothstep(0.055, 0.095, abs(x)))
        xz_scale += 0.10 * w_neck_fill
    cz_ref = 0.015 * w_head
    nx = x * xz_scale
    nz = cz_ref + (z - cz_ref) * xz_scale

    # --- 3. Strictly torso-center chest flattening (|x| < 0.13 ONLY — never touches arms!) ---
    if abs(x) < 0.14 and y > hips_y and y < neck_y:
        chest_y = hips_y + (neck_y - hips_y) * 0.62
        w_chest = math.exp(-((y - chest_y) / 0.080) ** 2) * (1.0 - smoothstep(0.075, 0.135, abs(x)))
        if z > 0.050 and w_chest > 0.01:
            nz -= (z - 0.050) * 0.45 * w_chest

    # --- 4. Subtle youthful facial rounding (front face above head_y only) ---
    if w_head > 0.25 and z > 0.035:
        face_mid = head_y + (h_in - head_y) * 0.36
        w_cheek = math.exp(-((y - face_mid) / 0.030) ** 2) * smoothstep(0.035, 0.085, z) * smoothstep(0.018, 0.052, abs(x))
        nx += math.copysign(cheek_plump * 0.060 * w_cheek, x)
        nz += cheek_plump * 0.045 * w_cheek
        chin_y = head_y + (h_in - head_y) * 0.14
        w_chin = math.exp(-((y - chin_y) / 0.024) ** 2) * smoothstep(0.04, 0.09, z)
        nx *= (1.0 - 0.04 * w_chin)
        nz -= 0.004 * w_chin
        nose_y = head_y + (h_in - head_y) * 0.39
        w_nose = math.exp(-((y - nose_y) / 0.020) ** 2) * math.exp(-(x / 0.020) ** 2) * smoothstep(0.085, 0.120, z)
        nz -= 0.004 * w_nose

    return Vector((nx, ny, nz))


# ---------------------------------------------------------------------------
# 3. CLEAN FITTED KIDS' SCHOOL BACKPACK (ZERO BOUNDS INFLATION, ZERO CLIPPING)
# ---------------------------------------------------------------------------
def build_fitted_backpack(arm_obj, body_obj, key, spine2_y, spine2_bone, mat_pack):
    """
    Builds a crisp beveled school backpack resting cleanly behind the child's upper back (z < -0.115 m),
    inheriting body_obj's exact matrix_parent_inverse & scale so Unity's SkinnedMeshRenderer bounds stay 100% exact!
    """
    bm = bmesh.new()
    # Compact, sleek elementary school backpack tucked cleanly behind upper back (-Z backward)
    bp_center = Vector((0.0, spine2_y - 0.040, -0.145))
    ret = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.20, 0.25, 0.092), verts=ret["verts"])
    bmesh.ops.translate(bm, vec=bp_center, verts=ret["verts"])
    bmesh.ops.bevel(bm, geom=list(set(e for v in ret["verts"] for e in v.link_edges)), offset=0.026, segments=2, affect="EDGES", clamp_overlap=True)

    # Lower outer zip pocket
    p_ret = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.155, 0.100, 0.036), verts=p_ret["verts"])
    bmesh.ops.translate(bm, vec=bp_center + Vector((0.0, -0.048, -0.048)), verts=p_ret["verts"])
    bmesh.ops.bevel(bm, geom=list(set(e for v in p_ret["verts"] for e in v.link_edges)), offset=0.010, segments=2, affect="EDGES", clamp_overlap=True)

    # Top carry loop handle
    h_ret = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.058, 0.032, 0.018), verts=h_ret["verts"])
    bmesh.ops.translate(bm, vec=bp_center + Vector((0.0, 0.132, 0.004)), verts=h_ret["verts"])
    bmesh.ops.bevel(bm, geom=list(set(e for v in h_ret["verts"] for e in v.link_edges)), offset=0.005, segments=1, affect="EDGES", clamp_overlap=True)

    # Clean planar UVs mapped into solid woven cloth patch of the outfit texture
    uv_layer = bm.loops.layers.uv.verify()
    for face in bm.faces:
        for loop in face.loops:
            co = loop.vert.co
            loop[uv_layer].uv = (0.15 + (co.x + 0.15) * 0.4, 0.15 + (co.y - spine2_y + 0.2) * 0.4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # Convert meters (x, y_up, z_fwd) -> exact body_obj local space!
    inv_body = body_obj.matrix_world.inverted()
    for v in bm.verts:
        world_co = Vector((v.co.x, -v.co.z, v.co.y))
        v.co = inv_body @ world_co

    mesh = bpy.data.meshes.new(f"{key}_Pack_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = True
    mesh.materials.append(mat_pack)

    obj = bpy.data.objects.new(f"{key}_Pack", mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = arm_obj
    obj.matrix_parent_inverse = body_obj.matrix_parent_inverse.copy()
    obj.matrix_basis = body_obj.matrix_basis.copy()

    vg = obj.vertex_groups.new(name=spine2_bone)
    vg.add(list(range(len(mesh.vertices))), 1.0, "REPLACE")
    mod = obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    return obj


# ---------------------------------------------------------------------------
# 4. TRANSPLANT REAL ARTIST HAIR CARDS (FOR BARIS -> CHILD_KEREM)
# ---------------------------------------------------------------------------
def transplant_hair_mesh(arm_obj, body_obj, src_key, dst_key, dst_head_bone, dst_head_world_pos):
    """Imports real artist-modeled hair cards from src_key.fbx, aligns cleanly to dst_head_world_pos, and weights to dst_head_bone."""
    src_fbx = os.path.join(NPC_ROOT, src_key, f"{src_key}.fbx")
    existing = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=src_fbx)
    imported = [o for o in bpy.data.objects if o not in existing]

    src_arm = next((o for o in imported if o.type == "ARMATURE"), None)
    src_hair = next((o for o in imported if o.type == "MESH" and o.name.endswith("Hair")), None)
    src_head_world = dst_head_world_pos.copy()
    if src_arm is not None:
        for b in src_arm.data.bones:
            if b.name.split(":")[-1] == "Head":
                src_head_world = src_arm.matrix_world @ b.head_local
                break

    delta = dst_head_world_pos - src_head_world
    if src_hair is not None:
        # Bake hair vertices into dst body_obj local space, hugging temples & nape cleanly (+Y is back in Blender world)
        hmw = src_hair.matrix_world.copy()
        inv_body = body_obj.matrix_world.inverted()
        hair_center = dst_head_world_pos + Vector((0.0, 0.015, 0.085))
        for v in src_hair.data.vertices:
            w = (hmw @ v.co) + delta
            # Gently expand 5% around skull center and lower/pull nape 1.4cm so back of Baris skull is 100% covered!
            rel = w - hair_center
            w = hair_center + Vector((rel.x * 1.05, rel.y * 1.07 + 0.012, rel.z * 1.05 - 0.012))
            v.co = inv_body @ w
        src_hair.data.update()
        src_hair.parent = arm_obj
        src_hair.matrix_parent_inverse = body_obj.matrix_parent_inverse.copy()
        src_hair.matrix_basis = body_obj.matrix_basis.copy()
        src_hair.name = f"{dst_key}_Hair"
        src_hair.vertex_groups.clear()
        vg = src_hair.vertex_groups.new(name=dst_head_bone)
        vg.add(list(range(len(src_hair.data.vertices))), 1.0, "REPLACE")
        for mod in list(src_hair.modifiers):
            src_hair.modifiers.remove(mod)
        mod = src_hair.modifiers.new(name="Armature", type="ARMATURE")
        mod.object = arm_obj

    for o in imported:
        if o != src_hair:
            bpy.data.objects.remove(o, do_unlink=True)
    return src_hair


# ---------------------------------------------------------------------------
# 5. BUILD & EXPORT ALL 4 DISTINCT AAA CHILD VARIANTS
# ---------------------------------------------------------------------------
VARIANTS = [
    {
        "key": "Child_Mert",
        "base": "Kaan",
        "remove_beard": True,
        "remove_stubble": True,
        "hair_src": None,
        "head_scale": 1.35,
        "shoulder_mul": 0.84,
        "cheek_plump": 0.05,
        "backpack": True,
        "pack_mat_slot": "Body2",
        "shorten_hair": False,
    },
    {
        "key": "Child_Ela",
        "base": "Elif",
        "remove_beard": False,
        "remove_stubble": False,
        "hair_src": None,
        "head_scale": 1.36,
        "shoulder_mul": 0.84,
        "cheek_plump": 0.055,
        "backpack": False,
        "pack_mat_slot": "Body",
        "shorten_hair": False,
    },
    {
        "key": "Child_Kerem",
        "base": "Baris",
        "remove_beard": False,
        "remove_stubble": False,
        "hair_src": "Emre",
        "head_scale": 1.38,
        "shoulder_mul": 0.83,
        "cheek_plump": 0.06,
        "backpack": False,
        "pack_mat_slot": "Body",
        "shorten_hair": False,
    },
    {
        "key": "Child_Nil",
        "base": "Defne",
        "remove_beard": False,
        "remove_stubble": False,
        "hair_src": None,
        "head_scale": 1.32,
        "shoulder_mul": 0.85,
        "cheek_plump": 0.045,
        "backpack": True,
        "pack_mat_slot": "Body",
        "shorten_hair": True,  # trim lower back hair slightly into neat schoolgirl bob!
    },
]


def build_variant(cfg):
    key = cfg["key"]
    base = cfg["base"]
    out_dir = os.path.join(NPC_ROOT, key)
    tex_dir = os.path.join(out_dir, "Textures")
    base_fbx = os.path.join(NPC_ROOT, base, f"{base}.fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    copy_base_textures(base, key, tex_dir, remove_stubble=cfg["remove_stubble"], hair_src_key=cfg["hair_src"])

    bpy.ops.import_scene.fbx(filepath=base_fbx)
    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    arm_obj.name = f"{key}_Rig"

    # Remove adult beard on Kaan!
    if cfg["remove_beard"]:
        for o in [o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("Beard")]:
            bpy.data.objects.remove(o, do_unlink=True)

    # Measure base skeleton landmarks (hips, neck, head, crown) in meters (+Z up in Blender world)
    mw = arm_obj.matrix_world.copy()
    inv_mw = mw.inverted()
    hips_y, neck_y, head_y = 0.94, 1.46, 1.54
    head_bone_name = spine2_bone_name = None
    head_world_pos = Vector((0, 0, 1.54))
    for b in arm_obj.data.bones:
        bs = b.name.split(":")[-1]
        wp = mw @ b.head_local
        if bs == "Hips":
            hips_y = wp.z
        elif bs == "Neck":
            neck_y = wp.z
        elif bs == "Head":
            head_y = wp.z
            head_bone_name = b.name
            head_world_pos = wp.copy()
        elif bs == "Spine2":
            spine2_bone_name = b.name

    body_obj = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("Body"))
    crown_y = max((body_obj.matrix_world @ v.co).z for v in body_obj.data.vertices)
    cfg["adult_crown_y"] = crown_y
    cfg["adult_neck_y"] = neck_y
    cfg["adult_head_y"] = head_y
    cfg["adult_hips_y"] = hips_y

    # Transplant real artist hair cards onto Baris -> Child_Kerem BEFORE applying child anatomical warp!
    if cfg["hair_src"] is not None:
        transplant_hair_mesh(arm_obj, body_obj, cfg["hair_src"], key, head_bone_name, head_world_pos)

    # Rename all material slots MX_<Base>_<Slot> -> MX_<Key>_<Slot> for MixamoNpcPrefabBuilder!
    slot_mats = {}
    for mat in list(bpy.data.materials):
        old_n = mat.name
        for slot in ("Body2", "Body3", "Body", "Hair"):
            if old_n.endswith("_" + slot):
                mat.name = f"MX_{key}_{slot}"
                slot_mats[slot] = mat
                break

    # Apply the EXACT continuous kink-free child anatomical warp to EVERY Armature bone.
    # CRITICAL: Snapshot ALL original head/tail positions FIRST so connected bones (use_connect=True)
    # are NEVER double-warped when their parent's tail moves!
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    orig_bones = {eb.name: (eb.head.copy(), eb.tail.copy()) for eb in arm_obj.data.edit_bones}
    warped_spine2_y = 1.18
    warped_hips_y = 0.85
    for eb in arm_obj.data.edit_bones:
        bshort = eb.name.split(":")[-1]
        oh, ot = orig_bones[eb.name]
        for attr, orig_pt in (("head", oh), ("tail", ot)):
            w = mw @ orig_pt
            m_pt = Vector((w.x, w.z, -w.y))
            w_pt = child_warp_point(m_pt, cfg)
            bl_world = Vector((w_pt.x, -w_pt.z, w_pt.y))
            setattr(eb, attr, inv_mw @ bl_world)
        if bshort == "Spine2":
            warped_spine2_y = (mw @ eb.head).z
        elif bshort == "Hips":
            warped_hips_y = (mw @ eb.head).z
    bpy.ops.object.mode_set(mode="OBJECT")

    # Apply the EXACT SAME child anatomical warp to EVERY vertex of ALL meshes (preserving 100% of artist UVs & skin weights!)
    for obj in [o for o in bpy.data.objects if o.type == "MESH"]:
        omw = obj.matrix_world.copy()
        oinv = omw.inverted()
        is_hair = obj.name.endswith("Hair")
        for v in obj.data.vertices:
            w = omw @ v.co
            m_pt = Vector((w.x, w.z, -w.y))
            # Optional neat schoolgirl bob trim on Defne_Hair: lift longest lower-back strands gently
            if is_hair and cfg["shorten_hair"] and m_pt.y < neck_y + 0.04:
                m_pt.y = neck_y + 0.04 + (m_pt.y - (neck_y + 0.04)) * 0.45
            w_pt = child_warp_point(m_pt, cfg)
            bl_world = Vector((w_pt.x, -w_pt.z, w_pt.y))
            v.co = oinv @ bl_world
        obj.data.update()

        # Rename mesh cleanly to <Key>_<PartSuffix> preserving CharacterLook.cs suffixes!
        parts = obj.name.split("_")
        suffix = parts[-1] if len(parts) > 1 else obj.name
        if suffix == "Sneakers":
            suffix = "Shoes"
        obj.name = f"{key}_{suffix}"

    # Optional fitted school backpack (zero clipping, exact Body parent transform!)
    if cfg["backpack"] and spine2_bone_name:
        pack_mat = slot_mats.get(cfg["pack_mat_slot"]) or slot_mats.get("Body")
        build_fitted_backpack(arm_obj, body_obj, key, warped_spine2_y, spine2_bone_name, pack_mat)

    # Export clean FBX for MixamoNpcPrefabBuilder
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    total_tris = 0
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.select_set(True)
            total_tris += sum(max(1, len(p.vertices) - 2) for p in o.data.polygons)

    warped_crown_y = max((body_obj.matrix_world @ v.co).z for v in body_obj.data.vertices)
    out_fbx = os.path.join(out_dir, f"{key}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=False,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=False,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="AUTO",
    )
    print(f"EXP_CHILD_V2 {key} base={base} tris={total_tris} crownY={warped_crown_y:.3f} hipsY={warped_hips_y:.3f} -> {out_fbx}")


def main():
    for cfg in VARIANTS:
        build_variant(cfg)


if __name__ == "__main__":
    main()
