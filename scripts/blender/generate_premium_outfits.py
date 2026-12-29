"""GRIDROAM Premium Luxury Outfits — 8 AAA-quality 3D Blender wearable gear sets
+ bespoke 512x512 Remy UV clothing PBR textures + 256x256 studio-lit portrait UI icons + QA sheet.

Coordinate contract (verified against SpecialScubaTank & MixamoPoseRetargeter.Wear):
  - World-meter scale (1.0 unit = 1 meter), +Y = FORWARD, +Z = UP, +X = RIGHT.
  - Exported with axis_forward='Z', axis_up='Y', bake_space_transform=True -> Unity +Z fwd, +Y up.
  - Each OutfitGear_<key>.fbx holds clean named child meshes:
      MountHead       (origin at HumanBodyBones.Head)
      MountChest      (origin at HumanBodyBones.UpperChest / Spine2)
      MountLeftWrist  (origin at HumanBodyBones.LeftHand, +Z along forearm toward elbow)
  - Each mesh uses semantic PBR material slots upgraded at runtime to URP/Lit metallic/smooth/emissive.

Usage:
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/generate_premium_outfits.py -- [preview_dir]
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "../.."))
REMY_FBX = os.path.join(REPO, "Assets/GRIDROAM/Art/Mixamo/Remy.fbx")
REMY_TEX_DIR = os.path.join(REPO, "Assets/GRIDROAM/Art/Mixamo/Textures")
OUTFIT_OUT = os.path.join(REPO, "Assets/GRIDROAM/Resources/Outfits")
TEX_OUT = os.path.join(OUTFIT_OUT, "Textures")
ICON_OUT = os.path.join(REPO, "Assets/GRIDROAM/Resources/UI/Items")
BLEND_DIR = os.path.join(HERE, "blend_sources")

for _d in (OUTFIT_OUT, TEX_OUT, ICON_OUT, BLEND_DIR):
    os.makedirs(_d, exist_ok=True)

sin, cos, pi, tau = math.sin, math.cos, math.pi, math.tau

try:
    import bpy
    import bmesh
    from mathutils import Vector, Matrix, Euler
    HAS_BPY = True
except ImportError:
    HAS_BPY = False

try:
    from PIL import Image, ImageDraw
    HAS_PIL = True
except ImportError:
    HAS_PIL = False


# =============================================================================
# 1. BESPOKE 512x512 REMY UV CLOTHING PBR TEXTURE GENERATOR (PIL)
# =============================================================================
# Verified Remy_Top_Diffuse.png UV regions (512x512, PIL y=0 at top):
#   Front torso:  x in [16..256], y in [66..390], centerline x=134, V-neck dip y=144
#   Back torso:   x in [272..502], y in [66..390], centerline x=387
#   Right sleeve: x in [16..246], y in [408..496]
#   Left sleeve:  x in [266..502], y in [408..496]

def _load_base_luma(filename, size=512):
    p = os.path.join(REMY_TEX_DIR, filename)
    im = Image.open(p).convert("RGB").resize((size, size), Image.Resampling.LANCZOS)
    px = im.load()
    luma = [[0.0] * size for _ in range(size)]
    s = 0.0
    n = 0
    for y in range(size):
        for x in range(size):
            r, g, b = px[x, y]
            l = 0.299 * r + 0.587 * g + 0.114 * b
            luma[y][x] = l
            if l > 8:
                s += l
                n += 1
    mean = s / max(1, n)
    # Normalize fold/weave detail around 1.0 (range 0.72..1.28) so original Remy creases survive!
    detail = [[max(0.70, min(1.28, (luma[y][x] + 10.0) / (mean + 10.0))) for x in range(size)] for y in range(size)]
    return im, detail


def _tint_with_weave(detail, base_rgb, contrast=0.75, size=512):
    im = Image.new("RGB", (size, size))
    px = im.load()
    r0, g0, b0 = base_rgb
    for y in range(size):
        row = detail[y]
        for x in range(size):
            f = 1.0 + (row[x] - 1.0) * contrast
            # Subtle diagonal tailor fabric micro-weave
            w = 1.0 + (0.025 if ((x + y) & 3) == 0 else -0.012)
            m = f * w
            px[x, y] = (
                max(6, min(252, int(r0 * m))),
                max(6, min(252, int(g0 * m))),
                max(6, min(252, int(b0 * m))),
            )
    return im


def _apply_weave_multiply(img, detail, strength=0.45):
    size = img.width
    px = img.load()
    for y in range(size):
        row = detail[y]
        for x in range(size):
            r, g, b = px[x, y]
            f = 1.0 + (row[x] - 1.0) * strength
            px[x, y] = (
                max(4, min(254, int(r * f))),
                max(4, min(254, int(g * f))),
                max(4, min(254, int(b * f))),
            )
    return img


def _recolor_shoes(shoes_orig, upper_rgb, accent_rgb, sole_rgb, lace_rgb):
    im = shoes_orig.copy()
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            lum = (0.3 * r + 0.59 * g + 0.11 * b) / 255.0
            if lum > 0.72:
                # Sole & bright trim
                k = 0.85 + 0.15 * lum
                px[x, y] = tuple(max(8, min(252, int(c * k))) for c in sole_rgb)
            elif lum > 0.42:
                # Collar lining / lace accents
                k = 0.78 + 0.35 * (lum - 0.42)
                px[x, y] = tuple(max(8, min(252, int(c * k))) for c in lace_rgb)
            elif lum > 0.16:
                # Structural overlays & stripes
                k = 0.80 + 0.55 * (lum - 0.16)
                px[x, y] = tuple(max(8, min(252, int(c * k))) for c in accent_rgb)
            else:
                # Main mesh / leather upper
                k = 0.82 + 0.90 * lum
                px[x, y] = tuple(max(6, min(250, int(c * k))) for c in upper_rgb)
    return im


def generate_all_outfit_textures():
    print("[Outfits] Baking 8 bespoke 512x512 UV-aligned PBR clothing texture sets...")
    _, top_d = _load_base_luma("Remy_Top_Diffuse.png", 512)
    _, bot_d = _load_base_luma("Remy_Bottom_Diffuse.png", 512)
    shoes_orig, _ = _load_base_luma("Remy_Shoes_Diffuse.png", 512)

    GOLD = (228, 184, 68)
    GOLD_HI = (252, 220, 120)
    GOLD_DK = (152, 114, 34)
    SILVER = (205, 212, 224)
    WHITE = (242, 240, 236)
    BLACK = (20, 21, 25)
    SATIN = (38, 40, 48)
    CYAN = (38, 228, 250)
    MAGENTA = (245, 58, 168)
    CRIMSON = (182, 24, 32)
    NAVY = (22, 34, 62)
    EMERALD = (18, 86, 62)
    CREAM = (232, 224, 206)

    def paint_tuxedo():
        top = _tint_with_weave(top_d, (22, 23, 28), 0.55)
        dr = ImageDraw.Draw(top)
        # Crisp white dress shirt V-placket on front chest (x center = 134)
        dr.polygon([(92, 76), (176, 76), (150, 248), (118, 248)], fill=WHITE)
        # Pleated shirt vertical micro-lines + black/gold onyx shirt studs
        for sx in (110, 120, 148, 158):
            dr.line([(sx, 95), (sx, 230)], fill=(216, 216, 222), width=1)
        for sy in (148, 178, 208):
            dr.ellipse([130, sy - 4, 138, sy + 4], fill=GOLD, outline=BLACK)
        # Tailored gloss satin peak lapels + gold trim piping
        dr.polygon([(66, 76), (96, 76), (124, 252), (104, 252), (76, 162), (62, 138)], fill=SATIN, outline=GOLD)
        dr.polygon([(202, 76), (172, 76), (144, 252), (164, 252), (192, 162), (206, 138)], fill=SATIN, outline=GOLD)
        # Center jacket closure + 2 gold tuxedo buttons + satin welt pocket & gold pocket square
        dr.line([(134, 248), (134, 392)], fill=(10, 10, 12), width=3)
        for by in (272, 316):
            dr.ellipse([126, by - 7, 142, by + 7], fill=GOLD, outline=GOLD_DK)
        dr.rectangle([166, 168, 212, 177], fill=SATIN, outline=GOLD)
        dr.polygon([(174, 168), (190, 150), (206, 168)], fill=GOLD_HI)
        # Waist pocket satin welts
        dr.rectangle([48, 318, 106, 328], fill=SATIN, outline=GOLD_DK)
        dr.rectangle([162, 318, 220, 328], fill=SATIN, outline=GOLD_DK)
        # Back tailored center seam + subtle gold crest at upper back (x=387)
        dr.line([(387, 74), (387, 392)], fill=(12, 13, 16), width=2)
        dr.polygon([(387, 120), (404, 138), (387, 156), (370, 138)], outline=GOLD, fill=(28, 28, 34))
        # Gold cufflinks & sleeve satin trim
        for sx0, sx1 in ((18, 244), (268, 498)):
            dr.rectangle([sx0, 470, sx1, 492], fill=SATIN)
            dr.line([(sx0, 470), (sx1, 470)], fill=GOLD, width=3)
            for cx in range(sx0 + 36, sx1 - 24, 22):
                dr.ellipse([cx - 4, 477, cx + 4, 485], fill=GOLD)
        _apply_weave_multiply(top, top_d, 0.35)

        bot = _tint_with_weave(bot_d, (20, 21, 26), 0.50)
        bdr = ImageDraw.Draw(bot)
        # Gold-edged satin tuxedo outer-leg side-stripes & cummerbund waistband (outer seams at x=138, x=379)
        bdr.rectangle([20, 124, 492, 158], fill=SATIN)
        bdr.line([(20, 158), (492, 158)], fill=GOLD, width=3)
        for sx in (138, 379):
            bdr.rectangle([sx - 8, 160, sx + 8, 505], fill=SATIN)
            bdr.line([(sx - 8, 160), (sx - 8, 505)], fill=GOLD_DK, width=2)
            bdr.line([(sx + 8, 160), (sx + 8, 505)], fill=GOLD_DK, width=2)
        shoes = _recolor_shoes(shoes_orig, (16, 16, 20), GOLD, (28, 28, 32), GOLD_HI)
        return top, bot, shoes, None

    def paint_cyber():
        top = _tint_with_weave(top_d, (24, 27, 35), 0.55)
        dr = ImageDraw.Draw(top)
        em = Image.new("RGB", (512, 512), (0, 0, 0))
        edr = ImageDraw.Draw(em)
        # Techwear carbon-panel torso & diagonal cyber harness seams
        dr.polygon([(40, 88), (228, 88), (210, 232), (58, 232)], fill=(34, 38, 48), outline=(54, 62, 78))
        # Neon cyan glowing chest circuits & V-tech chevron
        for target, col in ((dr, CYAN), (edr, CYAN)):
            target.line([(72, 108), (134, 178), (196, 108)], fill=col, width=5)
            target.line([(134, 178), (134, 378)], fill=col, width=4)
            target.line([(52, 238), (112, 274)], fill=col, width=4)
            target.line([(216, 238), (156, 274)], fill=col, width=4)
            # Back cyber spine reactor lines (x=387)
            target.polygon([(387, 114), (424, 152), (387, 212), (350, 152)], outline=col, width=5)
            target.line([(387, 212), (387, 368)], fill=col, width=5)
            # Sleeve glowing strips
            target.line([(24, 434), (240, 434)], fill=col, width=4)
            target.line([(272, 434), (492, 434)], fill=col, width=4)
        # Magenta accent micro-bars
        for target, col in ((dr, MAGENTA), (edr, MAGENTA)):
            target.rectangle([118, 218, 150, 226], fill=col)
            target.rectangle([372, 146, 402, 156], fill=col)
            target.line([(24, 456), (240, 456)], fill=col, width=3)
            target.line([(272, 456), (492, 456)], fill=col, width=3)
        _apply_weave_multiply(top, top_d, 0.30)

        bot = _tint_with_weave(bot_d, (22, 24, 32), 0.55)
        bdr = ImageDraw.Draw(bot)
        bdr.rectangle([20, 126, 492, 160], fill=(38, 42, 56))
        bdr.line([(20, 144), (492, 144)], fill=CYAN, width=4)
        for sx in (138, 379):
            bdr.line([(sx, 162), (sx, 504)], fill=CYAN, width=5)
            bdr.line([(sx + 9, 220), (sx + 9, 410)], fill=MAGENTA, width=3)
        shoes = _recolor_shoes(shoes_orig, (20, 22, 30), CYAN, (18, 220, 240), MAGENTA)
        return top, bot, shoes, em

    def paint_captain():
        top = _tint_with_weave(top_d, (240, 242, 246), 0.40)
        dr = ImageDraw.Draw(top)
        # Crisp white yacht-captain double-breasted maritime jacket + navy collar trim + 2x4 brass buttons
        dr.polygon([(88, 72), (180, 72), (134, 178)], fill=NAVY, outline=GOLD)
        dr.polygon([(126, 94), (142, 94), (138, 168), (130, 168)], fill=GOLD)  # Gold tie
        for bx in (96, 172):
            for by in (198, 246, 294, 342):
                dr.ellipse([bx - 8, by - 8, bx + 8, by + 8], fill=GOLD, outline=GOLD_DK)
                dr.ellipse([bx - 3, by - 3, bx + 3, by + 3], fill=GOLD_HI)
        # Gold anchor crest on chest pocket
        dr.rectangle([168, 148, 214, 158], fill=NAVY, outline=GOLD)
        dr.ellipse([184, 118, 198, 132], outline=GOLD, width=3)
        dr.line([(191, 128), (191, 146)], fill=GOLD, width=3)
        dr.arc([179, 132, 203, 147], 15, 165, fill=GOLD, width=3)
        # Back tailored navy maritime yoke + subtle gold compass emblem
        dr.rectangle([280, 78, 494, 112], fill=NAVY)
        dr.line([(280, 112), (494, 112)], fill=GOLD, width=3)
        dr.ellipse([365, 138, 409, 182], outline=GOLD, width=3)
        # 4-stripe captain gold rank bands on both sleeves
        for sx0, sx1 in ((18, 244), (268, 498)):
            dr.rectangle([sx0, 444, sx1, 494], fill=NAVY)
            for ry in (452, 463, 474, 485):
                dr.rectangle([sx0, ry, sx1, ry + 5], fill=GOLD)
        _apply_weave_multiply(top, top_d, 0.30)

        bot = _tint_with_weave(bot_d, (238, 240, 245), 0.40)
        bdr = ImageDraw.Draw(bot)
        bdr.rectangle([20, 126, 492, 160], fill=NAVY)
        bdr.line([(20, 158), (492, 158)], fill=GOLD, width=4)
        for sx in (138, 379):
            bdr.line([(sx, 160), (sx, 505)], fill=NAVY, width=8)
            bdr.line([(sx, 160), (sx, 505)], fill=GOLD, width=2)
        shoes = _recolor_shoes(shoes_orig, (242, 242, 245), NAVY, (238, 236, 228), GOLD)
        return top, bot, shoes, None

    def paint_gt_racer():
        top = _tint_with_weave(top_d, CRIMSON, 0.48)
        dr = ImageDraw.Draw(top)
        # Carbon fiber side panels + white/gold Italian GT racing stripes + checkered waist trim
        dr.polygon([(18, 120), (62, 120), (74, 388), (18, 388)], fill=(28, 30, 36))
        dr.polygon([(250, 120), (206, 120), (194, 388), (250, 388)], fill=(28, 30, 36))
        # Twin vertical white + gold center stripes down chest
        dr.rectangle([118, 76, 128, 390], fill=WHITE)
        dr.rectangle([140, 76, 150, 390], fill=WHITE)
        dr.rectangle([131, 76, 137, 390], fill=GOLD)
        # Sponsor chest patch
        dr.rectangle([72, 146, 196, 184], fill=(22, 24, 30), outline=GOLD, width=3)
        dr.rectangle([82, 158, 186, 172], fill=WHITE)
        dr.rectangle([112, 158, 156, 172], fill=GOLD)
        # Back "01" / GT racing chevron shield
        dr.polygon([(387, 108), (446, 156), (424, 248), (350, 248), (328, 156)], fill=(24, 26, 32), outline=GOLD, width=4)
        dr.rectangle([377, 134, 397, 224], fill=WHITE)
        # Checkered cuffs on sleeves
        for sx0, sx1 in ((18, 244), (268, 498)):
            dr.rectangle([sx0, 412, sx1, 444], fill=(26, 28, 34))
            dr.line([(sx0, 444), (sx1, 444)], fill=GOLD, width=4)
            for cx in range(sx0, sx1, 16):
                c1 = WHITE if ((cx // 16) % 2 == 0) else BLACK
                c2 = BLACK if ((cx // 16) % 2 == 0) else WHITE
                dr.rectangle([cx, 466, cx + 16, 480], fill=c1)
                dr.rectangle([cx, 480, cx + 16, 494], fill=c2)
        _apply_weave_multiply(top, top_d, 0.34)

        bot = _tint_with_weave(bot_d, (26, 28, 34), 0.50)
        bdr = ImageDraw.Draw(bot)
        bdr.rectangle([20, 126, 492, 164], fill=CRIMSON)
        bdr.line([(20, 162), (492, 162)], fill=GOLD, width=4)
        for sx in (138, 379):
            bdr.rectangle([sx - 14, 164, sx + 14, 505], fill=CRIMSON)
            bdr.line([(sx, 164), (sx, 505)], fill=WHITE, width=4)
        shoes = _recolor_shoes(shoes_orig, CRIMSON, (22, 24, 28), WHITE, GOLD)
        return top, bot, shoes, None

    def paint_street_king():
        top = _tint_with_weave(top_d, (20, 20, 24), 0.50)
        dr = ImageDraw.Draw(top)
        # Luxury obsidian designer streetwear with subtle gold diamond monogram grid & bold gold hem bands
        for y in range(90, 360, 26):
            for x in range(28, 492, 26):
                if 252 <= x <= 268:
                    continue
                if ((x + y) // 26) % 2 == 0:
                    dr.polygon([(x, y - 5), (x + 5, y), (x, y + 5), (x - 5, y)], outline=(112, 92, 36))
        # Gold geometric chest crown emblem + luxury gold piping at shoulders & waist hem
        dr.polygon([(102, 186), (112, 146), (134, 172), (156, 146), (166, 186)], fill=GOLD, outline=GOLD_HI, width=2)
        dr.rectangle([100, 186, 168, 198], fill=GOLD_HI)
        # Back oversized gold sovereign crest
        dr.polygon([(334, 214), (350, 146), (387, 192), (424, 146), (440, 214)], fill=GOLD, outline=GOLD_HI, width=3)
        dr.rectangle([332, 214, 442, 232], fill=GOLD_HI)
        dr.rectangle([18, 364, 250, 386], fill=GOLD)
        dr.rectangle([272, 364, 502, 386], fill=GOLD)
        # Sleeve twin gold luxury stripes
        for sx0, sx1 in ((18, 244), (268, 498)):
            dr.rectangle([sx0, 448, sx1, 460], fill=GOLD)
            dr.rectangle([sx0, 468, sx1, 476], fill=WHITE)
        _apply_weave_multiply(top, top_d, 0.34)

        bot = _tint_with_weave(bot_d, (22, 22, 26), 0.52)
        bdr = ImageDraw.Draw(bot)
        bdr.rectangle([20, 126, 492, 160], fill=GOLD_DK)
        bdr.line([(20, 142), (492, 142)], fill=GOLD_HI, width=5)
        for sx in (138, 379):
            bdr.rectangle([sx - 9, 160, sx + 9, 505], fill=GOLD)
            bdr.line([(sx, 160), (sx, 505)], fill=BLACK, width=3)
        shoes = _recolor_shoes(shoes_orig, WHITE, GOLD, WHITE, GOLD_HI)
        return top, bot, shoes, None

    def paint_biker():
        top = _tint_with_weave(top_d, (24, 22, 25), 0.65)
        dr = ImageDraw.Draw(top)
        # Quilted diamond leather shoulder yokes + silver diagonal moto zipper + crimson inner lining trim
        for y in range(74, 152, 14):
            dr.line([(24, y), (248, y + 32)], fill=(48, 46, 52), width=2)
            dr.line([(24, y + 32), (248, y)], fill=(48, 46, 52), width=2)
        # Asymmetric chrome biker zipper + lapel snaps
        dr.line([(162, 86), (118, 386)], fill=SILVER, width=6)
        for zy in range(96, 380, 10):
            zx = int(162 - (zy - 86) * (44.0 / 300.0))
            dr.line([(zx - 5, zy), (zx + 5, zy)], fill=(240, 244, 250), width=2)
        # Diagonal zip chest pockets + crimson accent stitching
        dr.line([(56, 178), (112, 206)], fill=SILVER, width=4)
        dr.line([(162, 214), (218, 186)], fill=SILVER, width=4)
        dr.line([(56, 184), (112, 212)], fill=CRIMSON, width=2)
        dr.line([(162, 220), (218, 192)], fill=CRIMSON, width=2)
        # Heavy leather waist belt with chrome buckle
        dr.rectangle([18, 348, 502, 386], fill=(16, 15, 18), outline=SILVER, width=2)
        dr.rectangle([114, 344, 154, 390], fill=SILVER, outline=BLACK, width=3)
        # Back winged skull/eagle silver chevron emblem
        dr.polygon([(387, 132), (452, 154), (424, 192), (387, 232), (350, 192), (322, 154)], outline=SILVER, fill=(36, 34, 40), width=3)
        dr.polygon([(387, 148), (422, 166), (387, 208), (352, 166)], fill=CRIMSON)
        # Sleeves with chrome elbow ribs & cuff zips
        for sx0, sx1 in ((18, 244), (268, 498)):
            for ry in (428, 440, 452):
                dr.line([(sx0, ry), (sx1, ry)], fill=(54, 52, 58), width=3)
            dr.line([(sx0, 476), (sx1, 476)], fill=SILVER, width=4)
        _apply_weave_multiply(top, top_d, 0.35)

        bot = _tint_with_weave(bot_d, (20, 20, 24), 0.60)
        bdr = ImageDraw.Draw(bot)
        bdr.rectangle([20, 126, 492, 164], fill=(14, 14, 18))
        for bx in range(36, 488, 28):
            bdr.ellipse([bx - 4, 140, bx + 4, 148], fill=SILVER)
        # Moto knee ribbing
        for ky in (310, 322, 334, 346):
            bdr.line([(60, ky), (220, ky)], fill=(46, 46, 54), width=3)
            bdr.line([(292, ky), (452, ky)], fill=(46, 46, 54), width=3)
        shoes = _recolor_shoes(shoes_orig, (18, 18, 20), SILVER, (26, 24, 26), CRIMSON)
        return top, bot, shoes, None

    def paint_royal_ottoman():
        top = _tint_with_weave(top_d, EMERALD, 0.55)
        dr = ImageDraw.Draw(top)
        # Rich royal emerald velvet kaftan coat with burgundy inner robe + ornate Ottoman gold brocade straps!
        dr.rectangle([108, 76, 160, 392], fill=(104, 18, 32))
        dr.line([(108, 76), (108, 392)], fill=GOLD, width=6)
        dr.line([(160, 76), (160, 392)], fill=GOLD, width=6)
        # Horizontal Ottoman imperial gold frog-clasps (çaprast) across chest
        for cy in (132, 174, 216, 258, 300):
            dr.line([(72, cy), (196, cy)], fill=GOLD, width=6)
            dr.ellipse([66, cy - 6, 78, cy + 6], fill=GOLD_HI, outline=GOLD_DK)
            dr.ellipse([190, cy - 6, 202, cy + 6], fill=GOLD_HI, outline=GOLD_DK)
            dr.ellipse([128, cy - 5, 140, cy + 5], fill=GOLD_HI)
        # Ornate gold filigree border along hem & back medallion (Seljuk 8-point star)
        dr.rectangle([18, 358, 502, 392], fill=(104, 18, 32))
        dr.line([(18, 358), (502, 358)], fill=GOLD, width=5)
        dr.line([(18, 378), (502, 378)], fill=GOLD_HI, width=3)
        # Back 8-point Seljuk star
        cx, cy = 387, 178
        for a in range(0, 360, 45):
            r1 = 56
            rad = math.radians(a)
            dr.polygon([
                (cx, cy),
                (cx + cos(rad - 0.28) * 26, cy + sin(rad - 0.28) * 26),
                (cx + cos(rad) * r1, cy + sin(rad) * r1),
                (cx + cos(rad + 0.28) * 26, cy + sin(rad + 0.28) * 26),
            ], fill=GOLD, outline=GOLD_HI)
        dr.ellipse([cx - 18, cy - 18, cx + 18, cy + 18], fill=(104, 18, 32), outline=GOLD_HI, width=3)
        # Sleeves gold brocade cuffs
        for sx0, sx1 in ((18, 244), (268, 498)):
            dr.rectangle([sx0, 452, sx1, 494], fill=(104, 18, 32))
            dr.line([(sx0, 452), (sx1, 452)], fill=GOLD, width=5)
            dr.line([(sx0, 474), (sx1, 474)], fill=GOLD_HI, width=3)
        _apply_weave_multiply(top, top_d, 0.32)

        bot = _tint_with_weave(bot_d, (26, 22, 28), 0.50)
        bdr = ImageDraw.Draw(bot)
        bdr.rectangle([20, 126, 492, 166], fill=(104, 18, 32))
        bdr.line([(20, 144), (492, 144)], fill=GOLD, width=6)
        for sx in (138, 379):
            bdr.line([(sx, 166), (sx, 505)], fill=GOLD, width=6)
        shoes = _recolor_shoes(shoes_orig, (92, 18, 30), GOLD, (34, 24, 20), GOLD_HI)
        return top, bot, shoes, None

    def paint_riviera_boss():
        top = _tint_with_weave(top_d, CREAM, 0.42)
        dr = ImageDraw.Draw(top)
        # Luxury cream-ivory Mediterranean blazer over crisp navy silk polo + gold buttons & silk pocket square
        dr.polygon([(96, 72), (172, 72), (154, 260), (114, 260)], fill=NAVY)
        dr.line([(134, 90), (134, 168)], fill=(40, 56, 92), width=3)
        # Tailored cream lapels with warm tan-gold pick stitching
        dr.polygon([(68, 76), (98, 76), (116, 262), (96, 262), (72, 152)], fill=(244, 238, 224), outline=(194, 168, 120))
        dr.polygon([(200, 76), (170, 76), (152, 262), (172, 262), (196, 152)], fill=(244, 238, 224), outline=(194, 168, 120))
        # Gold blazer buttons + navy-gold silk pocket square
        for by in (276, 322):
            dr.ellipse([126, by - 7, 142, by + 7], fill=GOLD, outline=GOLD_DK)
        dr.rectangle([168, 162, 212, 172], fill=(214, 204, 184), outline=(180, 152, 102))
        dr.polygon([(176, 162), (190, 144), (204, 162)], fill=NAVY, outline=GOLD)
        # Back clean tailored seam & gold collar tab
        dr.line([(387, 74), (387, 390)], fill=(208, 198, 180), width=2)
        dr.rectangle([364, 86, 410, 98], fill=NAVY, outline=GOLD)
        # Sleeve cuff gold buttons
        for sx0, sx1 in ((18, 244), (268, 498)):
            dr.line([(sx0, 472), (sx1, 472)], fill=(202, 186, 154), width=3)
            for cx in range(sx0 + 36, sx1 - 24, 24):
                dr.ellipse([cx - 4, 478, cx + 4, 486], fill=GOLD)
        _apply_weave_multiply(top, top_d, 0.30)

        bot = _tint_with_weave(bot_d, NAVY, 0.48)
        bdr = ImageDraw.Draw(bot)
        # Tan Italian leather belt with gold buckle
        bdr.rectangle([20, 126, 492, 160], fill=(138, 86, 42))
        bdr.rectangle([232, 124, 280, 162], fill=GOLD, outline=GOLD_DK, width=2)
        shoes = _recolor_shoes(shoes_orig, (152, 98, 52), GOLD, (242, 238, 230), (222, 192, 140))
        return top, bot, shoes, None

    painters = {
        "gold_tuxedo": paint_tuxedo,
        "cyber_street": paint_cyber,
        "bosphorus_captain": paint_captain,
        "gt_racer": paint_gt_racer,
        "street_king": paint_street_king,
        "obsidian_biker": paint_biker,
        "royal_ottoman": paint_royal_ottoman,
        "riviera_boss": paint_riviera_boss,
    }
    paths = {}
    for key, fn in painters.items():
        top, bot, shoes, em = fn()
        p_top = os.path.join(TEX_OUT, f"Outfit_{key}_Top.png")
        p_bot = os.path.join(TEX_OUT, f"Outfit_{key}_Bottom.png")
        p_sho = os.path.join(TEX_OUT, f"Outfit_{key}_Shoes.png")
        top.save(p_top)
        bot.save(p_bot)
        shoes.save(p_sho)
        p_em = None
        if em is not None:
            p_em = os.path.join(TEX_OUT, f"Outfit_{key}_Top_Emissive.png")
            em.save(p_em)
        paths[key] = (p_top, p_bot, p_sho, p_em)
    print(f"[Outfits] Saved {len(paths)} complete 512x512 UV texture packs to {TEX_OUT}")
    return paths


# =============================================================================
# 2. BLENDER HARD-SURFACE PBR MATERIALS & GEOMETRY PRIMITIVES
# =============================================================================
MAT_SPECS = {
    "Mat_Gold":            ((0.96, 0.76, 0.24, 1.0), 0.96, 0.16, None),
    "Mat_RoseGold":        ((0.92, 0.62, 0.48, 1.0), 0.94, 0.18, None),
    "Mat_SilverChrome":    ((0.86, 0.90, 0.95, 1.0), 0.96, 0.12, None),
    "Mat_Carbon":          ((0.10, 0.11, 0.14, 1.0), 0.30, 0.32, None),
    "Mat_ObsidianLeather": ((0.06, 0.06, 0.07, 1.0), 0.06, 0.40, None),
    "Mat_BlackSatin":      ((0.04, 0.04, 0.06, 1.0), 0.08, 0.26, None),
    "Mat_CrimsonLacquer":  ((0.76, 0.05, 0.07, 1.0), 0.32, 0.14, None),
    "Mat_EmeraldVelvet":   ((0.04, 0.32, 0.20, 1.0), 0.04, 0.72, None),
    "Mat_BurgundyVelvet":  ((0.36, 0.04, 0.09, 1.0), 0.04, 0.68, None),
    "Mat_NavyWool":        ((0.05, 0.10, 0.24, 1.0), 0.02, 0.64, None),
    "Mat_WhiteSilk":       ((0.92, 0.93, 0.95, 1.0), 0.04, 0.36, None),
    "Mat_IvoryLinen":      ((0.88, 0.83, 0.72, 1.0), 0.02, 0.58, None),
    "Mat_DarkGlass":       ((0.03, 0.05, 0.09, 1.0), 0.35, 0.06, None),
    "Mat_MirrorVisor":     ((0.10, 0.18, 0.30, 1.0), 0.82, 0.05, None),
    "Mat_Tortoise":        ((0.28, 0.14, 0.06, 1.0), 0.12, 0.20, None),
    "Mat_WatchFace":       ((0.04, 0.06, 0.10, 1.0), 0.20, 0.08, None),
    "Mat_NeonCyan":        ((0.14, 0.92, 1.00, 1.0), 0.10, 0.15, (0.14, 0.95, 1.00, 1.0)),
    "Mat_NeonMagenta":     ((0.98, 0.20, 0.68, 1.0), 0.10, 0.15, (0.98, 0.20, 0.68, 1.0)),
    "Mat_EmeraldGem":      ((0.05, 0.78, 0.42, 1.0), 0.20, 0.06, (0.04, 0.38, 0.20, 1.0)),
    "Mat_RubyGem":         ((0.86, 0.06, 0.14, 1.0), 0.20, 0.06, (0.42, 0.03, 0.06, 1.0)),
}


def get_mat(name):
    m = bpy.data.materials.get(name)
    if m is not None:
        return m
    col, met, rough, emis = MAT_SPECS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Base Color'].default_value = col
    bsdf.inputs['Metallic'].default_value = met
    bsdf.inputs['Roughness'].default_value = rough
    if emis is not None:
        bsdf.inputs['Emission Color'].default_value = emis
        bsdf.inputs['Emission Strength'].default_value = 3.2
    return m


class GearBuilder:
    """Clean multi-material bmesh builder for hard-surface wearable luxury gear."""
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []
        self.mat_idx = {}

    def slot(self, mat_name):
        if mat_name not in self.mat_idx:
            self.mat_idx[mat_name] = len(self.mats)
            self.mats.append(mat_name)
        return self.mat_idx[mat_name]

    def _tag_new(self, old_f, mat_name, smooth=True):
        si = self.slot(mat_name)
        new_f = [f for f in self.bm.faces if f not in old_f]
        if new_f:
            bmesh.ops.recalc_face_normals(self.bm, faces=new_f)
            for f in new_f:
                f.material_index = si
                f.smooth = smooth
        return new_f

    def box(self, center, size, mat_name, rot=(0, 0, 0), bevel=0.002, seg=2):
        old_f = set(self.bm.faces)
        old_e = set(self.bm.edges)
        mat = Matrix.Translation(center) @ Euler(rot, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        bmesh.ops.create_cube(self.bm, size=1.0, matrix=mat)
        if bevel > 0.0:
            new_e = [e for e in self.bm.edges if e not in old_e]
            bmesh.ops.bevel(self.bm, geom=new_e, offset=bevel, segments=seg, affect='EDGES', clamp_overlap=True)
        self._tag_new(old_f, mat_name)

    def cyl(self, center, radius, depth, mat_name, seg=20, rot=(0, 0, 0), r2=None):
        old_f = set(self.bm.faces)
        mat = Matrix.Translation(center) @ Euler(rot, 'XYZ').to_matrix().to_4x4()
        bmesh.ops.create_cone(
            self.bm, cap_ends=True, cap_tris=False, segments=seg,
            radius1=radius, radius2=(radius if r2 is None else r2), depth=depth, matrix=mat
        )
        self._tag_new(old_f, mat_name)

    def sphere(self, center, scale, mat_name, seg=18, rings=10, rot=(0, 0, 0)):
        old_f = set(self.bm.faces)
        mat = Matrix.Translation(center) @ Euler(rot, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        bmesh.ops.create_uvsphere(self.bm, u_segments=seg, v_segments=rings, radius=1.0, matrix=mat)
        self._tag_new(old_f, mat_name)

    def torus(self, center, major_r, minor_r, mat_name, seg_u=24, seg_v=10, rot=(0, 0, 0), scale=(1, 1, 1), arc=tau, start=0.0, closed=True):
        old_f = set(self.bm.faces)
        xf = Matrix.Translation(center) @ Euler(rot, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        rings = []
        steps = seg_u if closed else seg_u + 1
        for i in range(steps):
            u = start + (arc * i / seg_u)
            cu, su = cos(u), sin(u)
            ring = []
            for j in range(seg_v):
                v = tau * j / seg_v
                r = major_r + minor_r * cos(v)
                p = Vector((r * cu, r * su, minor_r * sin(v)))
                ring.append(self.bm.verts.new(xf @ p))
            rings.append(ring)
        n = len(rings)
        pairs = [(rings[i], rings[(i + 1) % n]) for i in range(n)] if closed else list(zip(rings, rings[1:]))
        for a, b in pairs:
            for j in range(seg_v):
                self.bm.faces.new((a[j], a[(j + 1) % seg_v], b[(j + 1) % seg_v], b[j]))
        if not closed:
            self.bm.faces.new(rings[0][::-1])
            self.bm.faces.new(rings[-1])
        self._tag_new(old_f, mat_name)

    def pipe(self, pts, rad, mat_name, seg=10, flat=1.0, ref=(0, 0, 1), cap=True):
        old_f = set(self.bm.faces)
        P = [Vector(p) for p in pts]
        rings = []
        for i, p in enumerate(P):
            d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
            r = Vector(ref) if abs(d.dot(Vector(ref))) < 0.94 else Vector((0, 1, 0))
            a = d.cross(r).normalized()
            b = a.cross(d)
            w = rad(i / max(1, len(P) - 1)) if callable(rad) else rad
            rings.append([self.bm.verts.new(p + a * cos(tau * j / seg) * w + b * sin(tau * j / seg) * w * flat) for j in range(seg)])
        for a, b in zip(rings, rings[1:]):
            for j in range(seg):
                self.bm.faces.new((a[j], a[(j + 1) % seg], b[(j + 1) % seg], b[j]))
        if cap:
            self.bm.faces.new(rings[0][::-1])
            self.bm.faces.new(rings[-1])
        self._tag_new(old_f, mat_name)

    def loft_rings(self, ring_pts, mat_name, cap_start=True, cap_end=True):
        old_f = set(self.bm.faces)
        R = [[self.bm.verts.new(Vector(p)) for p in r] for r in ring_pts]
        n = len(R[0])
        for a, b in zip(R, R[1:]):
            for j in range(n):
                self.bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]))
        if cap_start:
            self.bm.faces.new(R[0][::-1])
        if cap_end:
            self.bm.faces.new(R[-1])
        self._tag_new(old_f, mat_name)

    def finish(self, parent=None):
        loose = [v for v in self.bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(self.bm, geom=loose, context='VERTS')
        uv_layer = self.bm.loops.layers.uv.new("UVMap")
        for f in self.bm.faces:
            for lp in f.loops:
                co = lp.vert.co
                lp[uv_layer].uv = (co.x * 2.5 + 0.5, co.z * 2.5 + 0.5)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for mn in self.mats:
            me.materials.append(get_mat(mn))
        obj = bpy.data.objects.new(self.name, me)
        bpy.context.collection.objects.link(obj)
        if parent is not None:
            obj.parent = parent
        return obj


def _catmull(pts, n):
    P = [Vector(p) for p in pts]
    Q = [P[0] * 2.0 - P[1]] + P + [P[-1] * 2.0 - P[-2]]
    out = []
    for i in range(n + 1):
        t = i / n * (len(P) - 1)
        k = min(int(t), len(P) - 2)
        t -= k
        a, b, c, d = Q[k:k + 4]
        out.append(0.5 * (2.0 * b + (c - a) * t + (2.0 * a - 5.0 * b + 4.0 * c - d) * t * t + (3.0 * b - a - 3.0 * c + d) * t ** 3))
    return out


# =============================================================================
# 3. REUSABLE LUXURY 3D ACCESSORIES (HEAD / CHEST / WRIST)
# =============================================================================
def add_luxury_aviators(gb, frame_mat="Mat_Gold", lens_mat="Mat_DarkGlass", y_fwd=0.108, z_eye=0.071):
    """Sculpted curved teardrop aviator sunglasses with thin metallic bridge, brow bar & temples."""
    for sx in (-1.0, 1.0):
        # Teardrop lens & beveled outer rim
        cx = sx * 0.041
        gb.sphere((cx, y_fwd + 0.002, z_eye - 0.003), (0.032, 0.006, 0.024), lens_mat, seg=16, rings=8, rot=(0.06, 0.0, sx * -0.14))
        gb.torus((cx, y_fwd + 0.002, z_eye - 0.003), 0.031, 0.0028, frame_mat, seg_u=22, seg_v=8, rot=(pi / 2 + 0.06, 0.0, sx * -0.14), scale=(1.04, 0.78, 1.0))
        # Temple arm sweeping over ear
        arm = _catmull([
            (sx * 0.073, y_fwd - 0.002, z_eye + 0.007),
            (sx * 0.095, y_fwd - 0.032, z_eye + 0.008),
            (sx * 0.099, 0.010, z_eye + 0.006),
            (sx * 0.095, -0.028, z_eye - 0.014),
        ], 10)
        gb.pipe(arm, 0.0028, frame_mat, seg=8)
    # Double aviator nose bridge + top brow bar
    gb.pipe([(-0.014, y_fwd + 0.006, z_eye + 0.004), (0.0, y_fwd + 0.012, z_eye + 0.006), (0.014, y_fwd + 0.006, z_eye + 0.004)], 0.0024, frame_mat, seg=8)
    gb.pipe([(-0.056, y_fwd + 0.004, z_eye + 0.020), (0.0, y_fwd + 0.013, z_eye + 0.022), (0.056, y_fwd + 0.004, z_eye + 0.020)], 0.0026, frame_mat, seg=8)


def add_luxury_watch(gb, metal_mat="Mat_Gold", strap_mat="Mat_Gold", dial_mat="Mat_WatchFace", accent_mat="Mat_Gold"):
    """Sculpted 3D luxury chronograph watch wrapping cleanly around the left wrist (+Z = toward elbow)."""
    # Positioned at z=+0.028 m above LeftHand joint, hugging Remy's wrist (r ~ 0.033 m)
    z0 = 0.028
    # Beveled metallic link bracelet wrapping around wrist
    gb.torus((0.0, 0.0, z0), 0.034, 0.0062, strap_mat, seg_u=24, seg_v=8, scale=(1.05, 0.88, 1.45))
    # Watch case + fluted bezel + sapphire crystal dial + crown button on outer wrist (+Y/+X side)
    gb.cyl((0.0, 0.032, z0), 0.019, 0.010, metal_mat, seg=22, rot=(pi / 2, 0.0, 0.0))
    gb.torus((0.0, 0.037, z0), 0.0185, 0.0028, accent_mat, seg_u=22, seg_v=8, rot=(pi / 2, 0.0, 0.0))
    gb.cyl((0.0, 0.037, z0), 0.0155, 0.003, dial_mat, seg=20, rot=(pi / 2, 0.0, 0.0))
    # Tiny glowing/gold watch hands + side winder crown
    gb.box((0.004, 0.039, z0 + 0.002), (0.011, 0.0018, 0.0022), accent_mat, rot=(0.0, 0.4, 0.0), bevel=0.0003)
    gb.cyl((0.021, 0.032, z0), 0.0035, 0.005, metal_mat, seg=10, rot=(0.0, pi / 2, 0.0))


# =============================================================================
# 4. THE 8 PREMIUM OUTFIT 3D GEAR BUILDERS (FITTED TO REMY MEASUREMENTS)
# =============================================================================
# Reference Remy bounds in world meters:
#   Head bone: Eyes fwd=+0.095, z=+0.078 | Hair x=[-0.128,+0.112], fwd=[-0.116,+0.119], z=[-0.039,+0.210]
#   Spine2 (UpperChest):
#     dz=+0.00: x=+-0.195, fwd=+0.145
#     dz=+0.06: x=+-0.218, fwd=+0.129
#     dz=+0.10: x=+-0.213, fwd=+0.108
#     dz=+0.14: x=+-0.222, fwd=+0.083
#     dz=+0.17: x=+-0.212, fwd=+0.057

def build_gear_gold_tuxedo(root):
    # Head: Gold-rim luxury aviators
    gh = GearBuilder("MountHead")
    add_luxury_aviators(gh, "Mat_Gold", "Mat_DarkGlass")
    gh.finish(root)

    # Chest: Sculpted black satin bow tie + gold clasp + sculpted tuxedo lapel collar + gold rose lapel pin
    gc = GearBuilder("MountChest")
    # Satin bow tie sitting right at collar throat (0, +0.092, +0.162)
    gc.box((0.0, 0.094, 0.164), (0.018, 0.014, 0.022), "Mat_Gold", bevel=0.003)
    for sx in (-1.0, 1.0):
        # Sculpted double-wing bow tie ribbon
        pts = [
            [(sx * 0.008, 0.092, 0.164 + 0.009), (sx * 0.008, 0.082, 0.164 + 0.008), (sx * 0.008, 0.082, 0.164 - 0.008), (sx * 0.008, 0.092, 0.164 - 0.009)],
            [(sx * 0.052, 0.086, 0.164 + 0.022), (sx * 0.052, 0.072, 0.164 + 0.020), (sx * 0.052, 0.072, 0.164 - 0.020), (sx * 0.052, 0.086, 0.164 - 0.022)],
        ]
        gc.loft_rings(pts, "Mat_BlackSatin")
        # Gold satin collar trim sweeping around neck
        collar = _catmull([
            (sx * 0.015, 0.088, 0.160),
            (sx * 0.082, 0.068, 0.175),
            (sx * 0.092, -0.022, 0.184),
            (sx * 0.045, -0.078, 0.182),
            (0.0, -0.088, 0.180),
        ], 12)
        gc.pipe(collar, 0.010, "Mat_BlackSatin", seg=8, flat=0.55)
        # Gold lapel piping down chest
        lapel = _catmull([
            (sx * 0.075, 0.074, 0.166),
            (sx * 0.092, 0.108, 0.118),
            (sx * 0.065, 0.132, 0.062),
            (sx * 0.018, 0.146, 0.005),
        ], 10)
        gc.pipe(lapel, 0.0055, "Mat_Gold", seg=8)
    # Sculpted gold rose lapel pin on left chest
    gc.sphere((0.084, 0.120, 0.102), (0.014, 0.008, 0.014), "Mat_Gold", seg=14, rings=8)
    gc.sphere((0.084, 0.126, 0.102), (0.006, 0.005, 0.006), "Mat_RubyGem", seg=10, rings=6)
    gc.finish(root)

    # Wrist: Gold luxury chronograph watch
    gw = GearBuilder("MountLeftWrist")
    add_luxury_watch(gw, "Mat_Gold", "Mat_Gold", "Mat_WatchFace", "Mat_Gold")
    gw.finish(root)


def build_gear_cyber_street(root):
    # Head: Sleek wrap-around futuristic cyber visor seated cleanly over eyes + glowing cyan rim & carbon temple pods
    gh = GearBuilder("MountHead")
    visor_arc = _catmull([
        (-0.098, 0.018, 0.072),
        (-0.088, 0.088, 0.072),
        (-0.046, 0.118, 0.070),
        (0.0,    0.128, 0.068),
        (0.046,  0.118, 0.070),
        (0.088,  0.088, 0.072),
        (0.098,  0.018, 0.072),
    ], 18)
    gh.pipe(visor_arc, 0.020, "Mat_MirrorVisor", seg=10, flat=0.32, ref=(0, 0, 1))
    top_bar = [p + Vector((0, 0.004, 0.020)) for p in visor_arc[2:-2]]
    bot_bar = [p + Vector((0, 0.004, -0.018)) for p in visor_arc[3:-3]]
    gh.pipe(top_bar, 0.0036, "Mat_NeonCyan", seg=8)
    gh.pipe(bot_bar, 0.0026, "Mat_NeonMagenta", seg=8)
    for sx in (-1.0, 1.0):
        gh.box((sx * 0.103, 0.012, 0.073), (0.018, 0.046, 0.032), "Mat_Carbon", bevel=0.004)
        gh.box((sx * 0.112, 0.014, 0.073), (0.004, 0.026, 0.009), "Mat_NeonCyan", bevel=0.001)
    gh.finish(root)

    # Chest: Solid sculpted cyberpunk samurai padded high collar (closed wall!) + matte carbon shoulder pauldrons + chest core
    gc = GearBuilder("MountChest")
    # Build solid U-shaped flared samurai tech collar hugging shoulders & rising behind neck (open in front V)
    collar_pts = []
    n_seg = 18
    for i in range(n_seg + 1):
        # Sweep from left front collarbone (+55 deg) around back (-180 deg) to right front collarbone (-55 deg)
        # In (x, y) where +Y is front, -Y is back: theta=0 is BACK (-Y), theta=+-125 deg is FRONT-SIDE
        th = -math.radians(122.0) + math.radians(244.0) * (i / n_seg)
        backness = max(0.0, cos(th))
        x_b, y_b = 0.110 * sin(th), -0.098 * cos(th) + 0.002
        z_b = 0.148 + 0.010 * backness
        x_t, y_t = 0.126 * sin(th), -0.114 * cos(th) - 0.006
        z_t = 0.178 + 0.056 * backness  # dramatic high tech collar behind neck, tapers to collarbone in front!
        collar_pts.append((x_b, y_b, z_b, x_t, y_t, z_t))

    # Solid thick lofted collar wall (bottom outer -> top outer -> top inner -> bottom inner)
    col_rings = []
    for xb, yb, zb, xt, yt, zt in collar_pts:
        col_rings.append([
            (xb * 1.07, yb * 1.07, zb),
            (xt * 1.06, yt * 1.06, zt),
            (xt * 0.92, yt * 0.92, zt),
            (xb * 0.91, yb * 0.91, zb),
        ])
    gc.loft_rings(col_rings, "Mat_Carbon", cap_start=True, cap_end=True)
    # Recessed glowing cyan LED inner trim strip lining the top edge of the cyber collar
    led_rim = [(xt * 0.98, yt * 0.98, zt + 0.003) for _, _, _, xt, yt, zt in collar_pts[1:-1]]
    gc.pipe(led_rim, 0.0048, "Mat_NeonCyan", seg=8)
    # Sculpted carbon shoulder armor plates resting flush on shoulders with neon strip
    for sx in (-1.0, 1.0):
        gc.box((sx * 0.172, -0.008, 0.168), (0.104, 0.116, 0.022), "Mat_Carbon", rot=(0.0, sx * 0.22, 0.0), bevel=0.006)
        gc.box((sx * 0.178, -0.006, 0.181), (0.078, 0.015, 0.006), "Mat_NeonCyan", rot=(0.0, sx * 0.22, 0.0), bevel=0.002)
    # Glowing chest core module on sternum
    gc.box((0.0, 0.128, 0.088), (0.064, 0.016, 0.032), "Mat_Carbon", rot=(-0.18, 0.0, 0.0), bevel=0.004)
    gc.box((0.0, 0.136, 0.088), (0.042, 0.007, 0.012), "Mat_NeonCyan", rot=(-0.18, 0.0, 0.0), bevel=0.002)
    gc.finish(root)

    # Wrist: Cyber Carbon & Neon Holowatch
    gw = GearBuilder("MountLeftWrist")
    add_luxury_watch(gw, "Mat_Carbon", "Mat_Carbon", "Mat_NeonCyan", "Mat_NeonCyan")
    gw.finish(root)


def build_gear_bosphorus_captain(root):
    # Head: Authentic tailored Bosphorus Yacht Captain Peaked Cap + Gold Aviators
    gh = GearBuilder("MountHead")
    gh.cyl((0.0, -0.006, 0.156), 0.118, 0.040, "Mat_NavyWool", seg=26, r2=0.122)
    gh.cyl((0.0, -0.004, 0.192), 0.122, 0.036, "Mat_WhiteSilk", seg=26, r2=0.134)
    gh.sphere((0.0, -0.004, 0.210), (0.132, 0.136, 0.018), "Mat_WhiteSilk", seg=26, rings=8)
    gh.sphere((0.0, 0.112, 0.140), (0.098, 0.078, 0.011), "Mat_ObsidianLeather", seg=20, rings=8, rot=(0.20, 0.0, 0.0))
    gh.torus((0.0, 0.000, 0.142), 0.120, 0.0052, "Mat_Gold", seg_u=24, seg_v=8, arc=pi * 0.95, start=pi * 0.025, closed=False)
    gh.sphere((0.0, 0.123, 0.178), (0.024, 0.010, 0.022), "Mat_Gold", seg=14, rings=8)
    gh.box((0.0, 0.131, 0.178), (0.006, 0.006, 0.024), "Mat_NavyWool", bevel=0.001)
    add_luxury_aviators(gh, "Mat_Gold", "Mat_DarkGlass")
    gh.finish(root)

    # Chest: Structured Navy & 4-Bar Gold Captain Epaulet Boards + braided officer lanyard
    gc = GearBuilder("MountChest")
    for sx in (-1.0, 1.0):
        gc.box((sx * 0.164, -0.006, 0.176), (0.114, 0.058, 0.016), "Mat_NavyWool", rot=(0.0, sx * 0.18, 0.0), bevel=0.003)
        for bi in range(4):
            bx = sx * (0.124 + bi * 0.022)
            bz = 0.186 - bi * 0.004
            gc.box((bx, -0.006, bz), (0.011, 0.060, 0.007), "Mat_Gold", rot=(0.0, sx * 0.18, 0.0), bevel=0.001)
        gc.sphere((sx * 0.114, -0.006, 0.189), (0.008, 0.008, 0.005), "Mat_Gold", seg=12, rings=6)
    cord = _catmull([(0.162, 0.015, 0.168), (0.148, 0.105, 0.110), (0.088, 0.136, 0.068), (0.032, 0.130, 0.116)], 14)
    gc.pipe(cord, 0.0052, "Mat_Gold", seg=8)
    gc.finish(root)

    gw = GearBuilder("MountLeftWrist")
    add_luxury_watch(gw, "Mat_Gold", "Mat_NavyWool", "Mat_WhiteSilk", "Mat_Gold")
    gw.finish(root)


def build_gear_gt_racer(root):
    # Head: Sleek Aerodynamic MotoGP/F1 Full-Face Composite Racing Helmet (smooth sculpted vertical loft — ZERO mushroom brim!)
    gh = GearBuilder("MountHead")
    # Vertical cross-section profile (z, rx, ry_fwd, ry_back) — true oval egg-shaped racing helmet
    helm_prof = [
        (-0.022, 0.108, 0.118, 0.102),  # neck opening / chin base
        ( 0.006, 0.126, 0.148, 0.116),  # pointed aerodynamic chin guard
        ( 0.038, 0.134, 0.150, 0.126),  # cheek / lower visor edge
        ( 0.080, 0.138, 0.144, 0.134),  # eye port / temples
        ( 0.126, 0.136, 0.138, 0.136),  # forehead brow
        ( 0.172, 0.122, 0.124, 0.126),  # upper dome
        ( 0.212, 0.086, 0.092, 0.098),  # crown curve
        ( 0.232, 0.034, 0.038, 0.042),  # crown apex
    ]
    n_u = 28
    rings = []
    for z, rx, ryf, ryb in helm_prof:
        ring = []
        for j in range(n_u):
            a = tau * j / n_u
            ca, sa = cos(a), sin(a)
            # +Y forward (sa > 0 uses ryf, sa <= 0 uses ryb)
            ry = ryf if sa >= 0.0 else ryb
            # Slight aerodynamic taper on chin front
            x = rx * ca * (0.92 if (z < 0.04 and sa > 0.3) else 1.0)
            y = ry * sa
            ring.append((x, y, z))
        rings.append(ring)
    gh.loft_rings(rings, "Mat_CrimsonLacquer", cap_start=True, cap_end=True)

    # Flush curved dark mirror-tinted racing visor seated smoothly over eye port (z=0.058..0.118)
    v_rings = []
    for vz, r_scale in ((0.054, 1.032), (0.086, 1.045), (0.118, 1.030)):
        vr = []
        for i in range(15):
            ang = math.radians(15.0) + math.radians(150.0) * (i / 14.0)  # sweeps front +Y arc
            vr.append((0.138 * r_scale * cos(ang), 0.146 * r_scale * sin(ang), vz))
        v_rings.append(vr)
    # Give visor clean thickness by sweeping an outer sheet
    gh.loft_rings(v_rings, "Mat_MirrorVisor", cap_start=False, cap_end=False)
    # Top & bottom carbon visor seal trim + side gold quick-release visor pivots
    gh.pipe(v_rings[0], 0.0045, "Mat_Carbon", seg=8)
    gh.pipe(v_rings[-1], 0.0045, "Mat_Carbon", seg=8)
    for sx in (-1.0, 1.0):
        gh.cyl((sx * 0.134, 0.036, 0.086), 0.014, 0.010, "Mat_Gold", seg=14, rot=(0.0, pi / 2, 0.0))

    # Carbon chin intake vent + forehead air scoop + aerodynamic rear winglet spoiler + gold racing stripe
    gh.box((0.0, 0.151, 0.014), (0.048, 0.018, 0.022), "Mat_Carbon", rot=(-0.18, 0.0, 0.0), bevel=0.004)
    gh.box((0.0, 0.072, 0.204), (0.064, 0.044, 0.014), "Mat_Carbon", rot=(0.50, 0.0, 0.0), bevel=0.004)
    gh.box((0.0, -0.136, 0.142), (0.112, 0.056, 0.014), "Mat_Carbon", rot=(-0.22, 0.0, 0.0), bevel=0.004)
    stripe = _catmull([(0.0, 0.112, 0.180), (0.0, 0.042, 0.232), (0.0, -0.052, 0.230), (0.0, -0.134, 0.162)], 14)
    gh.pipe(stripe, 0.014, "Mat_Gold", seg=8, flat=0.26, ref=(1, 0, 0))
    gh.finish(root)

    # Chest: Carbon-Fiber HANS Racing Collar Yoke + Crimson/Gold 4-point harness tabs
    gc = GearBuilder("MountChest")
    hans = _catmull([
        (-0.120, 0.104, 0.115),
        (-0.124, 0.048, 0.174),
        (-0.104, -0.052, 0.194),
        (0.0,    -0.096, 0.212),
        (0.104,  -0.052, 0.194),
        (0.124,  0.048, 0.174),
        (0.120,  0.104, 0.115),
    ], 22)
    gc.pipe(hans, 0.020, "Mat_Carbon", seg=10, flat=0.52, ref=(0, 0, 1))
    for sx in (-1.0, 1.0):
        gc.box((sx * 0.118, 0.108, 0.116), (0.032, 0.016, 0.044), "Mat_CrimsonLacquer", rot=(-0.22, 0.0, 0.0), bevel=0.004)
        gc.box((sx * 0.118, 0.115, 0.104), (0.022, 0.009, 0.013), "Mat_Gold", rot=(-0.22, 0.0, 0.0), bevel=0.002)
    gc.finish(root)

    gw = GearBuilder("MountLeftWrist")
    add_luxury_watch(gw, "Mat_Carbon", "Mat_CrimsonLacquer", "Mat_WatchFace", "Mat_Gold")
    gw.finish(root)


def build_gear_street_king(root):
    # Head: Low-profile Designer Black & Gold Snapback Cap + Sleek Gold-Trim Aviators
    gh = GearBuilder("MountHead")
    gh.sphere((0.0, -0.008, 0.148), (0.126, 0.130, 0.072), "Mat_BlackSatin", seg=24, rings=10)
    gh.box((0.0, 0.108, 0.144), (0.178, 0.102, 0.010), "Mat_BlackSatin", rot=(0.05, 0.0, 0.0), bevel=0.004)
    gh.box((0.0, 0.108, 0.139), (0.172, 0.096, 0.004), "Mat_Gold", rot=(0.05, 0.0, 0.0), bevel=0.002)
    gh.box((0.0, 0.121, 0.174), (0.044, 0.011, 0.022), "Mat_Gold", bevel=0.003)
    gh.sphere((0.0, -0.008, 0.219), (0.012, 0.012, 0.007), "Mat_Gold", seg=12, rings=6)
    add_luxury_aviators(gh, "Mat_Gold", "Mat_DarkGlass")
    gh.finish(root)

    # Chest: Heavy Sculpted Cuban-Link Gold Chain + Beveled Crown Pendant
    gc = GearBuilder("MountChest")
    chain_pts = _catmull([
        (0.0,    -0.088, 0.172),
        (0.086,  -0.045, 0.174),
        (0.106,   0.045, 0.155),
        (0.082,   0.116, 0.098),
        (0.036,   0.140, 0.044),
        (0.0,     0.148, 0.026),
        (-0.036,  0.140, 0.044),
        (-0.082,  0.116, 0.098),
        (-0.106,  0.045, 0.155),
        (-0.086, -0.045, 0.174),
        (0.0,    -0.088, 0.172),
    ], 34)
    for i in range(len(chain_pts) - 1):
        p = chain_pts[i]
        d = (chain_pts[i + 1] - p).normalized()
        q = d.to_track_quat('X', 'Z').to_euler()
        roll = 0.55 if (i % 2 == 0) else -0.55
        gc.torus(p, 0.0115, 0.0046, "Mat_Gold", seg_u=10, seg_v=6, rot=(q.x + roll, q.y, q.z), scale=(1.30, 0.88, 0.85))
    gc.cyl((0.0, 0.152, -0.004), 0.028, 0.009, "Mat_Gold", seg=18, rot=(pi / 2 - 0.12, 0.0, 0.0))
    gc.torus((0.0, 0.155, -0.004), 0.027, 0.004, "Mat_SilverChrome", seg_u=18, seg_v=6, rot=(pi / 2 - 0.12, 0.0, 0.0))
    gc.sphere((0.0, 0.158, -0.004), (0.010, 0.006, 0.010), "Mat_RubyGem", seg=10, rings=6)
    gc.finish(root)

    gw = GearBuilder("MountLeftWrist")
    add_luxury_watch(gw, "Mat_Gold", "Mat_Gold", "Mat_SilverChrome", "Mat_SilverChrome")
    gw.finish(root)


def build_gear_obsidian_biker(root):
    # Head: Razor-sharp Chrome-Frame Biker Aviators seated right over eyes
    gh = GearBuilder("MountHead")
    add_luxury_aviators(gh, "Mat_SilverChrome", "Mat_DarkGlass")
    gh.finish(root)

    # Chest: Bold Folded-Back Obsidian Leather Biker Jacket Lapels, Shoulder Straps, Silver Studs & Silver Chain
    gc = GearBuilder("MountChest")
    for sx in (-1.0, 1.0):
        # Sweeping sculpted biker leather collar lapels framing the V-neck
        lapel = _catmull([
            (0.0,      -0.088, 0.184),
            (sx * 0.084, -0.044, 0.186),
            (sx * 0.094,  0.048, 0.168),
            (sx * 0.106,  0.104, 0.122),
            (sx * 0.072,  0.132, 0.068),
        ], 14)
        gc.pipe(lapel, 0.018, "Mat_ObsidianLeather", seg=8, flat=0.38, ref=(0, 0, 1))
        # Polished chrome lapel snap buttons
        gc.cyl((sx * 0.108, 0.114, 0.130), 0.0075, 0.006, "Mat_SilverChrome", seg=12, rot=(pi / 2 - 0.18, 0.0, 0.0))
        gc.cyl((sx * 0.086, 0.132, 0.082), 0.0075, 0.006, "Mat_SilverChrome", seg=12, rot=(pi / 2 - 0.18, 0.0, 0.0))
        # Leather shoulder epaulet strap with 3 metallic biker studs
        gc.box((sx * 0.166, -0.006, 0.175), (0.102, 0.036, 0.012), "Mat_ObsidianLeather", rot=(0.0, sx * 0.18, 0.0), bevel=0.003)
        for bi in range(3):
            bx = sx * (0.130 + bi * 0.032)
            bz = 0.186 - bi * 0.0055
            gc.cyl((bx, -0.006, bz), 0.0055, 0.008, "Mat_SilverChrome", seg=10, r2=0.001)
    # Gleaming silver biker chain draped cleanly across inner collarbone
    bchain = _catmull([(-0.082, 0.082, 0.148), (-0.042, 0.124, 0.098), (0.0, 0.136, 0.082), (0.042, 0.124, 0.098), (0.082, 0.082, 0.148)], 14)
    gc.pipe(bchain, 0.0055, "Mat_SilverChrome", seg=8)
    gc.finish(root)

    gw = GearBuilder("MountLeftWrist")
    add_luxury_watch(gw, "Mat_SilverChrome", "Mat_ObsidianLeather", "Mat_WatchFace", "Mat_SilverChrome")
    gw.finish(root)


def build_gear_royal_ottoman(root):
    # Head: Sculpted Gold Sovereign Circlet Crown seated snugly on hairline (z=0.162) with emerald & ruby jewels!
    gh = GearBuilder("MountHead")
    gh.torus((0.0, -0.006, 0.162), 0.114, 0.011, "Mat_Gold", seg_u=28, seg_v=10, scale=(1.02, 1.06, 1.30))
    gh.torus((0.0, -0.006, 0.178), 0.116, 0.0048, "Mat_Gold", seg_u=28, seg_v=8, scale=(1.02, 1.06, 1.0))
    gh.sphere((0.0, -0.006, 0.172), (0.106, 0.110, 0.040), "Mat_BurgundyVelvet", seg=22, rings=8)
    for i in range(8):
        ang = pi / 2 + i * (tau / 8.0)
        px = 0.116 * cos(ang)
        py = -0.006 + 0.121 * sin(ang)
        h = 0.056 if i == 0 else (0.044 if i in (1, 7) else 0.034)
        gh.cyl((px, py, 0.174 + h * 0.5), 0.014, h, "Mat_Gold", seg=8, r2=0.003)
        gh.sphere((px, py, 0.176 + h), (0.007, 0.007, 0.007), "Mat_Gold", seg=10, rings=6)
        gem = "Mat_EmeraldGem" if (i % 2 == 0) else "Mat_RubyGem"
        gh.sphere((px * 1.05, py + 0.006 * sin(ang), 0.166), (0.009, 0.009, 0.011), gem, seg=10, rings=6)
    gh.finish(root)

    # Chest: Majestic Sculpted Ottoman Emerald-Gold Royal Mantle Collar + Gold Medallion Clasp!
    gc = GearBuilder("MountChest")
    mantle = _catmull([
        (-0.145, 0.100, 0.105),
        (-0.215, 0.025, 0.155),
        (-0.185, -0.080, 0.178),
        (0.0,    -0.118, 0.195),
        (0.185,  -0.080, 0.178),
        (0.215,  0.025, 0.155),
        (0.145,  0.100, 0.105),
    ], 24)
    gc.pipe(mantle, 0.030, "Mat_EmeraldVelvet", seg=10, flat=0.45, ref=(0, 0, 1))
    gc.pipe([p + Vector((0, 0, 0.018)) for p in mantle], 0.0085, "Mat_Gold", seg=8)
    gc.pipe([(-0.125, 0.112, 0.108), (0.0, 0.132, 0.100), (0.125, 0.112, 0.108)], 0.007, "Mat_Gold", seg=8)
    gc.cyl((0.0, 0.134, 0.100), 0.024, 0.010, "Mat_Gold", seg=16, rot=(pi / 2 - 0.15, 0.0, 0.0))
    gc.sphere((0.0, 0.140, 0.100), (0.014, 0.008, 0.016), "Mat_EmeraldGem", seg=12, rings=8)
    gc.finish(root)

    gw = GearBuilder("MountLeftWrist")
    add_luxury_watch(gw, "Mat_Gold", "Mat_Gold", "Mat_EmeraldGem", "Mat_Gold")
    gw.finish(root)


def build_gear_riviera_boss(root):
    # Head: Tortoiseshell & Rose-Gold Riviera Designer Aviators
    gh = GearBuilder("MountHead")
    add_luxury_aviators(gh, "Mat_Tortoise", "Mat_DarkGlass")
    gh.pipe([(-0.054, 0.113, 0.091), (0.0, 0.122, 0.093), (0.054, 0.113, 0.091)], 0.0032, "Mat_RoseGold", seg=8)
    gh.finish(root)

    # Chest: Tailored Ivory Linen Shawl Blazer Collar + Delicate Rose-Gold Necklace & Lapel Pin (clean Amalfi/Bodrum luxury!)
    gc = GearBuilder("MountChest")
    for sx in (-1.0, 1.0):
        shawl = _catmull([
            (0.0,        -0.088, 0.184),
            (sx * 0.086, -0.040, 0.184),
            (sx * 0.096,  0.058, 0.168),
            (sx * 0.088,  0.114, 0.108),
            (sx * 0.050,  0.140, 0.044),
        ], 14)
        gc.pipe(shawl, 0.016, "Mat_IvoryLinen", seg=8, flat=0.42, ref=(0, 0, 1))
    # Subtle rose-gold necklace chain draped smoothly inside open navy silk collar
    neck_chain = _catmull([(-0.072, 0.086, 0.156), (-0.036, 0.116, 0.116), (0.0, 0.126, 0.102), (0.036, 0.116, 0.116), (0.072, 0.086, 0.156)], 14)
    gc.pipe(neck_chain, 0.0038, "Mat_RoseGold", seg=8)
    # Rose-gold lapel chain & pin on left blazer lapel
    lchain = _catmull([(0.072, 0.120, 0.106), (0.096, 0.128, 0.088), (0.124, 0.118, 0.096)], 10)
    gc.pipe(lchain, 0.0036, "Mat_RoseGold", seg=8)
    gc.sphere((0.072, 0.122, 0.106), (0.007, 0.005, 0.007), "Mat_RoseGold", seg=10, rings=6)
    gc.finish(root)

    gw = GearBuilder("MountLeftWrist")
    add_luxury_watch(gw, "Mat_RoseGold", "Mat_Tortoise", "Mat_WhiteSilk", "Mat_RoseGold")
    gw.finish(root)


OUTFIT_SPECS = [
    ("gold_tuxedo",       "OutfitGoldTuxedo",       build_gear_gold_tuxedo,       (0.08, 0.09, 0.13, 1.0)),
    ("cyber_street",      "OutfitCyberStreet",      build_gear_cyber_street,      (0.05, 0.09, 0.15, 1.0)),
    ("bosphorus_captain", "OutfitBosphorusCaptain", build_gear_bosphorus_captain, (0.07, 0.14, 0.22, 1.0)),
    ("gt_racer",          "OutfitGtRacer",          build_gear_gt_racer,          (0.14, 0.06, 0.08, 1.0)),
    ("street_king",       "OutfitStreetKing",       build_gear_street_king,       (0.11, 0.09, 0.06, 1.0)),
    ("obsidian_biker",    "OutfitObsidianBiker",    build_gear_obsidian_biker,    (0.09, 0.08, 0.10, 1.0)),
    ("royal_ottoman",     "OutfitRoyalOttoman",     build_gear_royal_ottoman,     (0.06, 0.13, 0.10, 1.0)),
    ("riviera_boss",      "OutfitRivieraBoss",      build_gear_riviera_boss,      (0.10, 0.13, 0.16, 1.0)),
]


# =============================================================================
# 5. EXPORT FBX + LIVE REMY STUDIO PORTRAIT ICON RENDERING (256x256 + QA SHEET)
# =============================================================================
def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m, do_unlink=True)
    for a in list(bpy.data.armatures):
        bpy.data.armatures.remove(a, do_unlink=True)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat, do_unlink=True)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)


def export_outfit_gear(key, builder_fn):
    clear_scene()
    root = bpy.data.objects.new(f"OutfitGear_{key}", None)
    bpy.context.collection.objects.link(root)
    builder_fn(root)

    # Audit triangle counts
    total_tris = 0
    for ch in root.children:
        ch.data.calc_loop_triangles()
        t = len(ch.data.loop_triangles)
        total_tris += t
        print(f"  QA {key}/{ch.name}: tris={t} mats={[m.name for m in ch.data.materials]}")
    print(f"QA_OUTFIT {key}: total_tris={total_tris}")

    blend_path = os.path.join(BLEND_DIR, f"outfit_{key}.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path, compress=True)

    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for ch in root.children:
        ch.select_set(True)
    fbx_path = os.path.join(OUTFIT_OUT, f"OutfitGear_{key}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='Z',
        axis_up='Y',
        bake_space_transform=True,
        mesh_smooth_type='OFF',
        add_leaf_bones=False,
        bake_anim=False,
    )
    print(f"EXP_OK OutfitGear_{key}.fbx ({os.path.getsize(fbx_path)} bytes)")
    return fbx_path


def _bind_image_mat(mesh_obj, albedo_path, emissive_path=None, roughness=0.52, metallic=0.04):
    m = bpy.data.materials.new(f"Remy_{mesh_obj.name}")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = roughness
    bsdf.inputs['Metallic'].default_value = metallic
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(albedo_path, check_existing=True)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    if emissive_path and os.path.exists(emissive_path):
        etex = nt.nodes.new('ShaderNodeTexImage')
        etex.image = bpy.data.images.load(emissive_path, check_existing=True)
        nt.links.new(etex.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 3.6
    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(m)


def render_outfit_on_remy(key, icon_name, builder_fn, tex_tuple, prev_dir, bg_col):
    """Mounts the ACTUAL 3D Blender gear & bespoke textures onto Remy.fbx for 1:1 visual QA + 256x256 UI icon!"""
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=REMY_FBX)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    # Scale Remy to exact 1.78m and rotate 180 deg around Z so he faces +Y (1:1 Unity space!)
    k = 1.78 / 3.7860
    arm.scale = (arm.scale.x * k, arm.scale.y * k, arm.scale.z * k)
    arm.rotation_euler.z = pi
    # Pose arms naturally down at sides (relaxed heroic fashion portrait instead of T-pose!)
    for bname, euler in (
        ('mixamorig:LeftArm', (math.radians(66.0), 0.0, math.radians(-8.0))),
        ('mixamorig:RightArm', (math.radians(66.0), 0.0, math.radians(8.0))),
        ('mixamorig:LeftForeArm', (0.0, 0.0, math.radians(-14.0))),
        ('mixamorig:RightForeArm', (0.0, 0.0, math.radians(14.0))),
    ):
        pb = arm.pose.bones.get(bname)
        if pb:
            pb.rotation_mode = 'XYZ'
            pb.rotation_euler = euler
    bpy.context.view_layer.update()

    # Bind bespoke outfit textures onto Remy's Tops, Bottoms, Shoes & original skin/hair textures
    top_p, bot_p, sho_p, em_p = tex_tuple
    body_tex = os.path.join(REMY_TEX_DIR, "Remy_Body_Diffuse.png")
    hair_tex = os.path.join(REMY_TEX_DIR, "Remy_Hair_Diffuse.png")
    for o in bpy.data.objects:
        if o.type != 'MESH':
            continue
        if o.name == 'Tops':
            _bind_image_mat(o, top_p, em_p, roughness=0.40 if key in ("obsidian_biker", "gt_racer", "gold_tuxedo") else 0.56, metallic=0.10 if key == "gold_tuxedo" else 0.04)
        elif o.name == 'Bottoms':
            _bind_image_mat(o, bot_p, None, roughness=0.58, metallic=0.02)
        elif o.name == 'Shoes':
            _bind_image_mat(o, sho_p, None, roughness=0.32, metallic=0.10)
        elif o.name in ('Body', 'Eyes'):
            _bind_image_mat(o, body_tex, None, roughness=0.52, metallic=0.0)
        elif o.name == 'Hair':
            _bind_image_mat(o, hair_tex, None, roughness=0.46, metallic=0.0)
            # Slightly hide hair if wearing full-face GT racing helmet (same as runtime!)
            if key == "gt_racer":
                o.hide_render = True

    # Mount the exact 3D Blender gear at Remy's real Head, Spine2 (UpperChest), and LeftHand joints!
    gear_root = bpy.data.objects.new(f"PreviewGear_{key}", None)
    bpy.context.collection.objects.link(gear_root)
    builder_fn(gear_root)

    head_pos = arm.matrix_world @ arm.data.bones['mixamorig:Head'].head_local
    sp2_pos = arm.matrix_world @ arm.data.bones['mixamorig:Spine2'].head_local
    lhand_pos = arm.matrix_world @ arm.data.bones['mixamorig:LeftHand'].head_local

    for ch in list(gear_root.children):
        ch.parent = None
        if ch.name == "MountHead":
            ch.location = head_pos
        elif ch.name == "MountChest":
            ch.location = sp2_pos
        elif ch.name == "MountLeftWrist":
            ch.location = lhand_pos
            ch.rotation_euler = (0.0, pi / 2, 0.0)

    # Studio 3-point luxury fashion lighting
    s = bpy.context.scene
    s.render.engine = 'BLENDER_EEVEE'
    s.view_settings.view_transform = 'Standard'

    w = s.world or bpy.data.worlds.new('World')
    s.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = bg_col
    bg.inputs[1].default_value = 0.85

    def add_sun(name, energy, col, rot):
        l = bpy.data.objects.new(name, bpy.data.lights.new(name, 'SUN'))
        l.data.energy = energy
        l.data.color = col
        l.rotation_euler = rot
        s.collection.objects.link(l)

    add_sun("KeyLight", 3.6, (1.0, 0.96, 0.90), (0.95, 0.15, -2.65))
    add_sun("FillLight", 1.5, (0.78, 0.88, 1.0), (0.75, -0.20, 2.35))
    add_sun("RimLight", 2.4, (1.0, 0.86, 0.62), (0.45, 0.0, 0.35))

    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam'))
    s.collection.objects.link(cam)
    s.camera = cam
    cam.data.lens = 68

    # 1) Crisp 256x256 Transparent RGBA Fashion Portrait Icon (full crown/hat/helmet clearance + chest + relaxed shoulders!)
    target = Vector((0.0, 0.0, 1.50))
    cam_pos = Vector((0.30, 1.26, 1.58))
    cam.location = cam_pos
    cam.rotation_euler = (target - cam_pos).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 58
    s.render.film_transparent = True
    s.render.image_settings.file_format = 'PNG'
    s.render.image_settings.color_mode = 'RGBA'
    s.render.resolution_x, s.render.resolution_y = 256, 256
    icon_path = os.path.join(ICON_OUT, f"{icon_name}.png")
    s.render.filepath = icon_path
    bpy.ops.render.render(write_still=True)

    # 2) Full-body 3/4 Fashion Studio Preview for QA contact sheet (if prev_dir provided)
    if prev_dir:
        full_target = Vector((0.0, 0.0, 1.16))
        full_pos = Vector((0.50, 2.26, 1.32))
        cam.location = full_pos
        cam.rotation_euler = (full_target - full_pos).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = 52
        s.render.film_transparent = False
        s.render.image_settings.color_mode = 'RGB'
        s.render.resolution_x, s.render.resolution_y = 480, 640
        s.render.filepath = os.path.join(prev_dir, f"full_{key}.png")
        bpy.ops.render.render(write_still=True)


def stitch_qa_sheet(prev_dir):
    if not prev_dir:
        return
    cols, rows = 4, 2
    cw, ch = 360, 480
    hdr = 34
    pad = 12
    canvas = Image.new("RGB", (cols * cw + (cols + 1) * pad, rows * (ch + hdr) + (rows + 1) * pad), (14, 18, 26))
    dr = ImageDraw.Draw(canvas)
    for idx, (key, icon_name, _, _) in enumerate(OUTFIT_SPECS):
        r, c = divmod(idx, cols)
        x = pad + c * (cw + pad)
        y = pad + r * (ch + hdr + pad)
        dr.rectangle([x, y, x + cw, y + hdr], fill=(24, 34, 48))
        dr.text((x + 12, y + 10), f"{idx + 1}. {key}", fill=(242, 224, 160))
        fp = os.path.join(prev_dir, f"full_{key}.png")
        if os.path.exists(fp):
            im = Image.open(fp).convert("RGB").resize((cw, ch), Image.Resampling.LANCZOS)
            canvas.paste(im, (x, y + hdr))
        ip = os.path.join(ICON_OUT, f"{icon_name}.png")
        if os.path.exists(ip):
            ico = Image.open(ip).convert("RGBA").resize((112, 112), Image.Resampling.LANCZOS)
            canvas.paste(ico, (x + cw - 118, y + hdr + ch - 118), ico)
    out = os.path.join(prev_dir, "blender_outfits_qa_sheet.jpg")
    canvas.save(out, "JPEG", quality=90)
    print(f"QA_SHEET {out} ({os.path.getsize(out)} bytes)")


def existing_texture_paths():
    paths = {}
    for key, _, _, _ in OUTFIT_SPECS:
        p_top = os.path.join(TEX_OUT, f"Outfit_{key}_Top.png")
        p_bot = os.path.join(TEX_OUT, f"Outfit_{key}_Bottom.png")
        p_sho = os.path.join(TEX_OUT, f"Outfit_{key}_Shoes.png")
        p_em = os.path.join(TEX_OUT, f"Outfit_{key}_Top_Emissive.png")
        paths[key] = (p_top, p_bot, p_sho, p_em if os.path.exists(p_em) else None)
    return paths


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    mode = "all"
    prev_dir = None
    for a in args:
        if a in ("--textures", "--blender", "--stitch"):
            mode = a[2:]
        else:
            prev_dir = a
    if prev_dir:
        os.makedirs(prev_dir, exist_ok=True)

    if mode in ("all", "textures") and HAS_PIL:
        generate_all_outfit_textures()
    if mode in ("all", "blender") and HAS_BPY:
        tex_map = existing_texture_paths()
        for key, icon_name, builder_fn, bg_col in OUTFIT_SPECS:
            export_outfit_gear(key, builder_fn)
            render_outfit_on_remy(key, icon_name, builder_fn, tex_map[key], prev_dir, bg_col)
    if mode in ("all", "stitch") and HAS_PIL:
        stitch_qa_sheet(prev_dir)


if __name__ == "__main__":
    main()
