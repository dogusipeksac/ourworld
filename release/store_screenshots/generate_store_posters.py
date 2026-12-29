#!/usr/bin/env python3
"""
Our World / Bizim Dünyamız — Next-Gen Store Marketing Poster, Header & Search Studio
Generates ultra-vibrant, Search-optimized store screenshots & headers across ALL mobile & tablet sizes
in BOTH Turkish (tr) and English (en-US):
  - Google Play Phone (1920 x 1080)
  - Apple App Store 6.9" iPhone (2868 x 1320)
  - Apple App Store 6.7" iPhone (2796 x 1290)
  - Apple App Store 6.5" iPhone (2688 x 1242)
  - Apple App Store 13" iPad Pro (2752 x 2064)
  - Apple App Store 12.9" iPad Pro (2732 x 2048)
  - Google Play 7" Tablet (1920 x 1200)
  - Google Play 10" Tablet (2560 x 1600)
  - Google Play Feature Graphic / Store Header (1024 x 500 RGB — TR & EN + synced to StoreAssets/)

Usage:
  python3 release/store_screenshots/generate_store_posters.py --lang tr
  python3 release/store_screenshots/generate_store_posters.py --lang en
"""

import math
import os
import random
import shutil
import sys
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
RAW_DIR = os.path.join(SCRIPT_DIR, "raw")
ICON_PATH = os.path.join(PROJECT_DIR, "StoreAssets", "AppStore_Icon_1024.png")
OUT_FEATURE = os.path.join(SCRIPT_DIR, "google_play_feature")
STORE_FEATURE_DST = os.path.join(PROJECT_DIR, "StoreAssets", "GooglePlay_FeatureGraphic_1024x500.png")

TARGETS = {
    "google_play_phone":     {"w": 1920, "h": 1080, "is_tablet": False},
    "app_store_6.9":         {"w": 2868, "h": 1320, "is_tablet": False},
    "app_store_6.7":         {"w": 2796, "h": 1290, "is_tablet": False},
    "app_store_6.5":         {"w": 2688, "h": 1242, "is_tablet": False},
    "app_store_ipad_13":     {"w": 2752, "h": 2064, "is_tablet": True},
    "app_store_ipad_12.9":   {"w": 2732, "h": 2048, "is_tablet": True},
    "google_play_tablet_7":  {"w": 1920, "h": 1200, "is_tablet": True},
    "google_play_tablet_10": {"w": 2560, "h": 1600, "is_tablet": True},
}

FONT_BOLD_CANDIDATES = [
    "/System/Library/Fonts/Supplemental/Arial Black.ttf",
    "/System/Library/Fonts/Supplemental/Arial Bold.ttf",
    "/System/Library/Fonts/Helvetica.ttc",
    "/System/Library/Fonts/SFNS.ttf",
]
FONT_MED_CANDIDATES = [
    "/System/Library/Fonts/Supplemental/Arial Bold.ttf",
    "/System/Library/Fonts/Helvetica.ttc",
    "/System/Library/Fonts/SFNS.ttf",
]
FONT_BOLD_PATH = next((p for p in FONT_BOLD_CANDIDATES if os.path.exists(p)), "")
FONT_MED_PATH = next((p for p in FONT_MED_CANDIDATES if os.path.exists(p)), FONT_BOLD_PATH)

_FONT_CACHE = {}
_RAW_CACHE = {}


def get_font(path, size):
    key = (path, max(10, int(size)))
    if key not in _FONT_CACHE:
        try:
            _FONT_CACHE[key] = ImageFont.truetype(path, max(10, int(size)))
        except Exception:
            _FONT_CACHE[key] = ImageFont.load_default()
    return _FONT_CACHE[key]


def fit_font(path, text, size, max_w, min_size=14):
    s = int(size)
    f = get_font(path, s)
    while (f.getbbox(text)[2] - f.getbbox(text)[0]) > max_w and s > min_size:
        s -= 2
        f = get_font(path, s)
    return f


def load_and_grade_screenshot(raw_path, crop_bottom_px=0, warm_night_boost=False, cockpit_lift=False, underwater_boost=False):
    """Loads a raw 2.5K gameplay capture and applies vibrant OLED studio color grading
    tailored to sunlit, sunset, night, cockpit interior, or underwater scenes."""
    cache_key = (raw_path, crop_bottom_px, warm_night_boost, cockpit_lift, underwater_boost)
    if cache_key in _RAW_CACHE:
        return _RAW_CACHE[cache_key]

    if not os.path.exists(raw_path):
        raise FileNotFoundError(f"Missing raw screenshot: {raw_path}")

    im = Image.open(raw_path).convert("RGB")
    w, h = im.size
    if w == 2622 and h == 1206:
        im = im.crop((175, 0, w, h))
    elif w == 2424 and h == 1080:
        im = im.crop((145, 138, 2424, 1080))

    if crop_bottom_px > 0 and im.size[1] > crop_bottom_px + 200:
        cw, ch = im.size
        im = im.crop((0, 0, cw, ch - crop_bottom_px))

    if cockpit_lift:
        # Lift dark interior dashboard cleanly so gauges, steering wheel & sunlit avenue all shine!
        im = im.point([round(255 * (v / 255) ** 0.62) for v in range(256)] * 3)
        im = ImageEnhance.Contrast(im).enhance(1.12)
        im = ImageEnhance.Color(im).enhance(1.26)
        im = ImageEnhance.Sharpness(im).enhance(1.25)
        rgba = im.convert("RGBA")
    elif underwater_boost:
        # Vivid turquoise clarity + sunlit god-ray pop without washing out deep blues
        im = im.point([round(255 * (v / 255) ** 0.72) for v in range(256)] * 3)
        im = ImageEnhance.Contrast(im).enhance(1.16)
        im = ImageEnhance.Color(im).enhance(1.30)
        im = ImageEnhance.Sharpness(im).enhance(1.24)
        rgba = im.convert("RGBA")
    elif warm_night_boost:
        # Lift dark night asphalt/buildings cleanly while saturating warm evening amber & red traffic lights
        im = ImageEnhance.Brightness(im).enhance(1.34)
        im = ImageEnhance.Contrast(im).enhance(1.16)
        im = ImageEnhance.Color(im).enhance(1.34)
        im = ImageEnhance.Sharpness(im).enhance(1.22)
        rgba = im.convert("RGBA")
        glow = Image.new("RGBA", rgba.size, (0, 0, 0, 0))
        gdraw = ImageDraw.Draw(glow)
        gw, gh = rgba.size
        for lx, ly, lr in [(0.45, 0.32, 0.08), (0.62, 0.42, 0.07), (0.34, 0.66, 0.14)]:
            cx, cy, r = int(gw * lx), int(gh * ly), int(gw * lr)
            gdraw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(255, 198, 92, 56))
        glow = glow.filter(ImageFilter.GaussianBlur(max(12, gw // 24)))
        rgba = Image.alpha_composite(rgba, glow)
    else:
        # Vibrant, crisp sunlit OLED store color grade
        im = im.point([round(255 * (v / 255) ** 0.76) for v in range(256)] * 3)
        im = ImageEnhance.Contrast(im).enhance(1.10)
        im = ImageEnhance.Color(im).enhance(1.26)
        im = ImageEnhance.Sharpness(im).enhance(1.24)
        rgba = im.convert("RGBA")
        sun = Image.new("RGBA", rgba.size, (0, 0, 0, 0))
        sdraw = ImageDraw.Draw(sun)
        sw, sh = rgba.size
        sdraw.ellipse([int(sw * 0.52), -int(sh * 0.32), int(sw * 1.25), int(sh * 0.52)], fill=(255, 224, 150, 28))
        sun = sun.filter(ImageFilter.GaussianBlur(max(16, sw // 18)))
        rgba = Image.alpha_composite(rgba, sun)

    _RAW_CACHE[cache_key] = rgba
    return rgba


def load_rounded_icon(size_px):
    if not os.path.exists(ICON_PATH):
        return None
    ic = Image.open(ICON_PATH).convert("RGBA").resize((size_px, size_px), Image.Resampling.LANCZOS)
    mask = Image.new("L", (size_px, size_px), 0)
    mdraw = ImageDraw.Draw(mask)
    r = int(size_px * 0.225)
    mdraw.rounded_rectangle([0, 0, size_px, size_px], radius=r, fill=255)
    out = Image.new("RGBA", (size_px, size_px), (0, 0, 0, 0))
    out.paste(ic, (0, 0), mask)
    # Crisp luminous rim
    odraw = ImageDraw.Draw(out)
    odraw.rounded_rectangle([1, 1, size_px - 2, size_px - 2], radius=r, outline=(255, 255, 255, 145), width=max(2, size_px // 42))
    return out


def create_vibrant_backdrop(width, height, c_tl, c_br, glow_a, glow_b, bg_shot=None, seed=42):
    """Builds a rich, vibrant multi-stop diagonal studio gradient with atmospheric blurred gameplay depth,
    luminous twin glows, sunlit volumetric rays, and bokeh sparkles."""
    # Smooth diagonal 2D gradient via low-res bilinear upscale (super fast & silky smooth!)
    gw, gh = 64, 36
    grad = Image.new("RGBA", (gw, gh))
    px = grad.load()
    for y in range(gh):
        ty = y / float(gh - 1)
        for x in range(gw):
            tx = x / float(gw - 1)
            t = min(1.0, max(0.0, tx * 0.45 + ty * 0.55))
            r = int(c_tl[0] * (1 - t) + c_br[0] * t)
            g = int(c_tl[1] * (1 - t) + c_br[1] * t)
            b = int(c_tl[2] * (1 - t) + c_br[2] * t)
            px[x, y] = (r, g, b, 255)
    canvas = grad.resize((width, height), Image.Resampling.BICUBIC)

    # Subtle blurred atmospheric world image blended underneath glows (eliminates dead flat background!)
    if bg_shot is not None:
        bw, bh = bg_shot.size
        scale = max(width / float(bw), height / float(bh))
        nw, nh = int(bw * scale), int(bh * scale)
        bg = bg_shot.resize((nw, nh), Image.Resampling.BILINEAR)
        ox, oy = (nw - width) // 2, (nh - height) // 2
        bg = bg.crop((ox, oy, ox + width, oy + height))
        bg = bg.filter(ImageFilter.GaussianBlur(max(18, width // 55)))
        bg_alpha = Image.new("L", (width, height), 58)
        bg.putalpha(bg_alpha)
        canvas = Image.alpha_composite(canvas, bg)

    # Twin luminous radiant glows (inspired by the App Icon's cyan + warm gold energy rings!)
    glow = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    gdraw = ImageDraw.Draw(glow)

    r1 = int(width * 0.42)
    gdraw.ellipse([int(width * 0.14) - r1, int(height * 0.22) - r1, int(width * 0.14) + r1, int(height * 0.22) + r1], fill=glow_a)

    r2 = int(width * 0.44)
    gdraw.ellipse([int(width * 0.84) - r2, int(height * 0.72) - r2, int(width * 0.84) + r2, int(height * 0.72) + r2], fill=glow_b)

    r3 = int(width * 0.36)
    center_glow = (
        min(255, (glow_a[0] + glow_b[0]) // 2 + 20),
        min(255, (glow_a[1] + glow_b[1]) // 2 + 20),
        min(255, (glow_a[2] + glow_b[2]) // 2 + 20),
        75,
    )
    gdraw.ellipse([width // 2 - r3, int(height * 0.56) - r3, width // 2 + r3, int(height * 0.56) + r3], fill=center_glow)

    glow = glow.filter(ImageFilter.GaussianBlur(max(24, width // 14)))
    canvas = Image.alpha_composite(canvas, glow)

    # Diagonal sunlit light beams + glowing bokeh orbs
    fx = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    fdraw = ImageDraw.Draw(fx)
    beam_w = int(width * 0.09)
    for frac, alpha in [(-0.08, 18), (0.28, 14), (0.68, 16)]:
        x0 = int(width * frac)
        pts = [
            (x0, 0),
            (x0 + beam_w, 0),
            (x0 - int(height * 0.35) + beam_w, height),
            (x0 - int(height * 0.35), height),
        ]
        fdraw.polygon(pts, fill=(255, 255, 255, alpha))

    # Soft decorative curved luminous accent arc (echoes the app icon's iconic orbital rings!)
    rng = random.Random(seed)
    for _ in range(28):
        px_x = rng.randint(int(width * 0.02), int(width * 0.98))
        px_y = rng.randint(int(height * 0.03), int(height * 0.96))
        pr = rng.randint(max(3, int(width * 0.0025)), max(8, int(width * 0.009)))
        col = glow_a[:3] if rng.random() < 0.55 else glow_b[:3]
        pa = rng.randint(45, 130)
        fdraw.ellipse([px_x - pr, px_y - pr, px_x + pr, px_y + pr], fill=col + (pa,))
        # Tiny bright core sparkle
        cr = max(1, pr // 3)
        fdraw.ellipse([px_x - cr, px_y - cr, px_x + cr, px_y + cr], fill=(255, 255, 255, min(220, pa + 70)))

    canvas = Image.alpha_composite(canvas, fx)

    # Gentle edge contrast vignette to keep the center & header razor-sharp
    vig = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    vdraw = ImageDraw.Draw(vig)
    vdraw.rectangle([0, 0, width, int(height * 0.24)], fill=(6, 12, 26, 72))
    vig = vig.filter(ImageFilter.GaussianBlur(max(14, height // 18)))
    return Image.alpha_composite(canvas, vig)


def render_floating_screen(content_img, target_w, target_h, accent_rgb, scale=1.0):
    """Renders a sleek, crisp modern floating display card with luminous rim glow & soft realistic drop shadow."""
    bezel = max(7, int(10 * scale))
    corner = max(22, int(34 * scale))
    pad = max(26, int(44 * scale))
    fw = target_w + bezel * 2
    fh = target_h + bezel * 2

    frame = Image.new("RGBA", (fw + pad * 2, fh + pad * 2), (0, 0, 0, 0))

    # Soft multi-pass ambient shadow + outer color glow
    shadow_layer = Image.new("RGBA", frame.size, (0, 0, 0, 0))
    sdraw = ImageDraw.Draw(shadow_layer)
    sdraw.rounded_rectangle(
        [pad - 4, pad + int(12 * scale), pad + fw + 4, pad + fh + int(18 * scale)],
        radius=corner + 6,
        fill=(4, 8, 18, 175),
    )
    shadow_layer = shadow_layer.filter(ImageFilter.GaussianBlur(max(10, int(18 * scale))))
    frame = Image.alpha_composite(frame, shadow_layer)

    glow_layer = Image.new("RGBA", frame.size, (0, 0, 0, 0))
    gdraw = ImageDraw.Draw(glow_layer)
    gdraw.rounded_rectangle(
        [pad - 3, pad - 3, pad + fw + 3, pad + fh + 3],
        radius=corner + 3,
        outline=accent_rgb + (155,),
        width=max(4, int(7 * scale)),
    )
    glow_layer = glow_layer.filter(ImageFilter.GaussianBlur(max(6, int(10 * scale))))
    frame = Image.alpha_composite(frame, glow_layer)

    fdraw = ImageDraw.Draw(frame)
    # Sleek anodized midnight frame + bright specular inner rim
    fdraw.rounded_rectangle(
        [pad, pad, pad + fw, pad + fh],
        radius=corner,
        fill=(10, 16, 28, 255),
        outline=accent_rgb + (245,),
        width=max(2, int(3.5 * scale)),
    )
    fdraw.rounded_rectangle(
        [pad + 2, pad + 2, pad + fw - 2, pad + fh - 2],
        radius=max(6, corner - 2),
        outline=(255, 255, 255, 95),
        width=max(1, int(1.6 * scale)),
    )

    # Rounded viewport content
    mask = Image.new("L", (target_w, target_h), 0)
    mdraw = ImageDraw.Draw(mask)
    mdraw.rounded_rectangle([0, 0, target_w, target_h], radius=max(10, corner - bezel), fill=255)
    resized = content_img.resize((target_w, target_h), Image.Resampling.LANCZOS)
    frame.paste(resized, (pad + bezel, pad + bezel), mask)

    # Subtle diagonal glass highlight across upper-left corner
    gloss = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    gl_draw = ImageDraw.Draw(gloss)
    gl_draw.polygon([(0, 0), (int(target_w * 0.34), 0), (0, int(target_h * 0.28))], fill=(255, 255, 255, 16))
    frame.paste(gloss, (pad + bezel, pad + bezel), gloss)

    return frame


def ui_scale(width, height, is_tablet=False):
    s = min(width / 2350.0, height / 1080.0) * 0.84
    return s * (1.16 if is_tablet else 1.0)


def draw_text_with_glow(draw, x, y, text, font, fill, shadow_col=(4, 10, 22, 240), sh_off=5, stroke_w=0):
    # Clean crisp drop shadow + optional dark keyline stroke for instant readability at small Store Search sizes
    for ox, oy in [(sh_off, sh_off + 1), (0, sh_off + 2), (-sh_off // 2, sh_off)]:
        draw.text((x + ox, y + oy), text, font=font, fill=shadow_col, stroke_width=stroke_w, stroke_fill=shadow_col)
    if stroke_w > 0:
        draw.text((x, y), text, font=font, fill=fill, stroke_width=stroke_w, stroke_fill=(6, 12, 26, 235))
    else:
        draw.text((x, y), text, font=font, fill=fill)


def draw_modern_header(canvas, width, height, spec, is_tablet=False, show_icon=False):
    """High-impact, Search-legible poster header with luminous badge pill, huge bold headline,
    vibrant accent color highlight, and crisp subtitle."""
    draw = ImageDraw.Draw(canvas)
    s = ui_scale(width, height, is_tablet)
    accent = spec["accent_rgb"]
    accent2 = spec["accent2_rgb"]
    max_w = width * (0.88 if not show_icon else 0.78)

    y = int(height * 0.028)

    # Top glowing pill badge (auto-sized dynamically so text NEVER overflows!)
    f_badge = fit_font(FONT_MED_PATH, spec["badge"], int(27 * s), max_w * 0.90, 14)
    bb = f_badge.getbbox(spec["badge"])
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    pad_x = int(34 * s)
    bw, bh = tw + pad_x * 2, th + int(20 * s)
    bx = (width - bw) // 2
    draw.rounded_rectangle(
        [bx, y, bx + bw, y + bh],
        radius=bh // 2,
        fill=(10, 20, 42, 225),
        outline=accent + (245,),
        width=max(2, int(3 * s)),
    )
    dot_r = max(4, int(5.5 * s))
    draw.ellipse([bx + int(16 * s) - dot_r, y + bh // 2 - dot_r, bx + int(16 * s) + dot_r, y + bh // 2 + dot_r], fill=accent2 + (255,))
    draw.ellipse([bx + bw - int(16 * s) - dot_r, y + bh // 2 - dot_r, bx + bw - int(16 * s) + dot_r, y + bh // 2 + dot_r], fill=accent2 + (255,))
    draw.text((bx + (bw - tw) // 2 - bb[0], y + (bh - th) // 2 - bb[1]), spec["badge"], font=f_badge, fill=(242, 250, 255, 255))
    y += bh + int(16 * s)

    # Giant Search-stopping Headline (split highlight word in golden/accent tint with crisp outline!)
    title = spec["title"]
    f_title = fit_font(FONT_BOLD_PATH, title, int(102 * s), max_w, 32)
    tbb = f_title.getbbox(title)
    title_w, title_h = tbb[2] - tbb[0], tbb[3] - tbb[1]

    icon_sz = int(title_h * 1.18) if show_icon else 0
    icon_gap = int(20 * s) if show_icon else 0
    total_row_w = title_w + (icon_sz + icon_gap if show_icon else 0)
    start_x = (width - total_row_w) // 2

    if show_icon:
        ic = load_rounded_icon(icon_sz)
        if ic is not None:
            canvas.paste(ic, (start_x, y - int(title_h * 0.08)), ic)
            start_x += icon_sz + icon_gap

    tx = start_x - tbb[0]
    ty = y - tbb[1]
    highlight = spec.get("highlight", "")
    sh = max(4, int(6 * s))
    sw_title = max(2, int(3.5 * s))
    if highlight and highlight in title:
        before, after = title.split(highlight, 1)
        cur_x = tx
        if before:
            draw_text_with_glow(draw, cur_x, ty, before, f_title, (255, 255, 255, 255), sh_off=sh, stroke_w=sw_title)
            cur_x += int(draw.textlength(before, font=f_title))
        draw_text_with_glow(draw, cur_x, ty, highlight, f_title, accent2 + (255,), sh_off=sh, stroke_w=sw_title)
        cur_x += int(draw.textlength(highlight, font=f_title))
        if after:
            draw_text_with_glow(draw, cur_x, ty, after, f_title, (255, 255, 255, 255), sh_off=sh, stroke_w=sw_title)
    else:
        draw_text_with_glow(draw, tx, ty, title, f_title, (255, 255, 255, 255), sh_off=sh, stroke_w=sw_title)

    y += title_h + int(28 * s)

    # Crisp legible subtitle
    sub = spec["sub"]
    f_sub = fit_font(FONT_MED_PATH, sub, int(48 * s), width * 0.88, 16)
    sbb = f_sub.getbbox(sub)
    sw, sh_h = sbb[2] - sbb[0], sbb[3] - sbb[1]
    sx = (width - sw) // 2 - sbb[0]
    draw_text_with_glow(draw, sx, y - sbb[1], sub, f_sub, (238, 248, 255, 255), shadow_col=(4, 10, 22, 235), sh_off=max(2, int(3.5 * s)), stroke_w=max(1, int(1.6 * s)))
    return y + sh_h + int(16 * s)


def draw_footer_chips(canvas, width, height, chips, accent_rgb, accent2_rgb, is_tablet=False):
    """Draws 3 crisp, modern pill feature chips at the bottom instead of one long plain bar."""
    draw = ImageDraw.Draw(canvas)
    s = ui_scale(width, height, is_tablet)
    f_chip = get_font(FONT_MED_PATH, int(25 * s))
    gap = int(18 * s)
    pad_x = int(28 * s)
    pad_y = int(12 * s)

    chip_dims = []
    total_w = 0
    for text in chips:
        bb = f_chip.getbbox(text)
        cw = (bb[2] - bb[0]) + pad_x * 2
        ch = (bb[3] - bb[1]) + pad_y * 2
        chip_dims.append((text, bb, cw, ch))
        total_w += cw
    total_w += gap * max(0, len(chips) - 1)

    # Scale font slightly down if needed on narrow aspects
    if total_w > width * 0.90:
        scale_fix = (width * 0.90) / float(total_w)
        f_chip = get_font(FONT_MED_PATH, max(13, int(25 * s * scale_fix)))
        chip_dims = []
        total_w = 0
        for text in chips:
            bb = f_chip.getbbox(text)
            cw = (bb[2] - bb[0]) + int(pad_x * scale_fix) * 2
            ch = (bb[3] - bb[1]) + int(pad_y * scale_fix) * 2
            chip_dims.append((text, bb, cw, ch))
            total_w += cw
        total_w += gap * max(0, len(chips) - 1)

    max_h = max(c[3] for c in chip_dims)
    by = height - max_h - int(height * 0.022)
    cx = (width - total_w) // 2

    for idx, (text, bb, cw, ch) in enumerate(chip_dims):
        rim = accent_rgb if idx % 2 == 0 else accent2_rgb
        draw.rounded_rectangle(
            [cx, by, cx + cw, by + ch],
            radius=ch // 2,
            fill=(10, 18, 36, 228),
            outline=rim + (235,),
            width=max(2, int(2.6 * s)),
        )
        tw, th = bb[2] - bb[0], bb[3] - bb[1]
        draw.text((cx + (cw - tw) // 2 - bb[0], by + (ch - th) // 2 - bb[1]), text, font=f_chip, fill=(244, 250, 255, 255))
        cx += cw + gap

    return by - int(14 * s)


def _frame_extra(s):
    return (max(7, int(10 * s)) + max(26, int(44 * s))) * 2


def _fit_box(raw, max_w, max_h, s):
    ex = _frame_extra(s)
    ar = raw.size[0] / float(raw.size[1])
    h = max_h - ex
    w = int(h * ar)
    if w > max_w - ex:
        w = max_w - ex
        h = int(w / ar)
    return max(200, w), max(112, h)


def compose_single(canvas, width, height, top_y, bot_y, raw_img, accent_rgb, is_tablet=False):
    s = ui_scale(width, height, is_tablet)
    avail_h = bot_y - top_y
    w, h = _fit_box(raw_img, int(width * (0.90 if is_tablet else 0.86)), int(avail_h * 1.04), s)
    dev = render_floating_screen(raw_img, w, h, accent_rgb, s)
    canvas.paste(dev, ((width - dev.size[0]) // 2, top_y + (avail_h - dev.size[1]) // 2), dev)


def compose_dual(canvas, width, height, top_y, bot_y, front_img, back_img, accent_rgb, accent2_rgb, is_tablet=False):
    s = ui_scale(width, height, is_tablet)
    avail_h = bot_y - top_y

    fw, fh = _fit_box(front_img, int(width * 0.64), int(avail_h * 1.02), s)
    bw, bh = int(fw * 0.86), int(fh * 0.86)
    dev_f = render_floating_screen(front_img, fw, fh, accent_rgb, s)
    dev_b = render_floating_screen(back_img, bw, bh, accent2_rgb, s * 0.88)

    tilted_b = dev_b.rotate(-4.5, resample=Image.Resampling.BICUBIC, expand=True)
    bx = width - tilted_b.size[0] - int(width * 0.022)
    by = top_y + (avail_h - tilted_b.size[1]) // 2 + int(10 * s)

    fx = int(width * 0.036)
    fy = top_y + (avail_h - dev_f.size[1]) // 2 - int(4 * s)

    canvas.paste(tilted_b, (bx, by), tilted_b)
    canvas.paste(dev_f, (fx, fy), dev_f)


def _cover_crop(img, width, height, x_bias=0.5, y_bias=0.5):
    """Scales and crops an image to fill (width, height) edge-to-edge with crisp LANCZOS resampling."""
    iw, ih = img.size
    scale = max(width / float(iw), height / float(ih))
    nw, nh = max(width, int(round(iw * scale))), max(height, int(round(ih * scale)))
    resized = img.resize((nw, nh), Image.Resampling.LANCZOS)
    ox = int((nw - width) * x_bias)
    oy = int((nh - height) * y_bias)
    return resized.crop((ox, oy, ox + width, oy + height))


def _apply_cinematic_scrims(canvas, accent_rgb, accent2_rgb):
    """Adds sleek top/bottom cinematic readability scrims + subtle edge vignette so full-bleed
    gameplay stays bright & vibrant in the center while store headlines pop at thumbnail size."""
    w, h = canvas.size
    scrim = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = scrim.load()
    top_end = int(h * 0.30)
    bot_start = int(h * 0.78)
    for y in range(h):
        if y < top_end:
            t = 1.0 - (y / float(top_end))
            a = int(205 * (t ** 1.35))
            col = (6, 12, 26, a)
            for x in range(w):
                px[x, y] = col
        elif y > bot_start:
            t = (y - bot_start) / float(h - bot_start)
            a = int(195 * (t ** 1.25))
            col = (6, 12, 26, a)
            for x in range(w):
                px[x, y] = col
    out = Image.alpha_composite(canvas, scrim)

    # Subtle twin corner ambient light leak for modern OLED poster polish
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    r = int(w * 0.28)
    gd.ellipse([-r // 2, -r // 2, r, r], fill=accent_rgb + (42,))
    gd.ellipse([w - r, h - r, w + r // 2, h + r // 2], fill=accent2_rgb + (38,))
    glow = glow.filter(ImageFilter.GaussianBlur(max(24, w // 22)))
    return Image.alpha_composite(out, glow)


def _compose_fullbleed_dual_split(front_img, back_img, width, height, accent_rgb, accent2_rgb, left_x=0.42, right_x=0.56, left_focus=None, right_focus=None):
    """Full-bleed AAA diagonal split-screen showing two live gameplay views separated by a glowing beam.
    When left_focus / right_focus (0..1 horizontal subject anchor) is given, places each subject squarely
    in the visual center of its half (~27% and ~74%) while guaranteeing 100% edge-to-edge fill."""
    x_top = int(width * 0.54)
    x_bot = int(width * 0.46)

    if left_focus is not None:
        iw, ih = front_img.size
        scale = max(height / float(ih), (x_top + 40) / float(iw))
        nw, nh = max(x_top + 40, int(round(iw * scale))), max(height, int(round(ih * scale)))
        res = front_img.resize((nw, nh), Image.Resampling.LANCZOS)
        # Keep x=0 covered (paste_x <= 0) AND x=x_top covered (paste_x + nw >= x_top)
        paste_x = int(width * 0.27 - nw * left_focus)
        paste_x = min(0, max(x_top - nw, paste_x))
        oy = max(0, (nh - height) // 2)
        left_full = Image.new("RGBA", (width, height), (8, 14, 24, 255))
        left_full.paste(res.crop((0, oy, nw, oy + height)), (paste_x, 0))
    else:
        left_full = _cover_crop(front_img, width, height, x_bias=left_x, y_bias=0.52)

    if right_focus is not None:
        iw, ih = back_img.size
        min_w = width - x_bot + 40
        scale = max(height / float(ih), min_w / float(iw))
        nw, nh = max(min_w, int(round(iw * scale))), max(height, int(round(ih * scale)))
        res = back_img.resize((nw, nh), Image.Resampling.LANCZOS)
        # Keep x=x_bot covered (paste_x <= x_bot) AND x=width covered (paste_x + nw >= width)
        paste_x = int(width * 0.74 - nw * right_focus)
        paste_x = min(x_bot, max(width - nw, paste_x))
        oy = max(0, (nh - height) // 2)
        right_full = Image.new("RGBA", (width, height), (8, 14, 24, 255))
        right_full.paste(res.crop((0, oy, nw, oy + height)), (paste_x, 0))
    else:
        right_full = _cover_crop(back_img, width, height, x_bias=right_x, y_bias=0.52)

    mask = Image.new("L", (width, height), 0)
    md = ImageDraw.Draw(mask)
    md.polygon([(x_top, 0), (width, 0), (width, height), (x_bot, height)], fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(1.5))

    canvas = left_full.copy()
    canvas.paste(right_full, (0, 0), mask)

    # Glowing diagonal divider beam
    beam = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    bd = ImageDraw.Draw(beam)
    lw = max(8, width // 180)
    bd.line([(x_top, 0), (x_bot, height)], fill=accent_rgb + (225,), width=lw * 3)
    beam = beam.filter(ImageFilter.GaussianBlur(max(8, lw * 2)))
    canvas = Image.alpha_composite(canvas, beam)

    core = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    cd = ImageDraw.Draw(core)
    cd.line([(x_top, 0), (x_bot, height)], fill=(255, 255, 255, 240), width=max(3, lw // 2))
    return Image.alpha_composite(canvas, core)


def _crop_portrait_panel(img, panel_w, panel_h, focus_x=0.52, focus_y=0.36):
    """Crops a 16:9 hero character shot cleanly into a tall triptych showcase panel centered on the character."""
    iw, ih = img.size
    # Scale slightly taller than target so character fills vertical frame dramatically with headroom
    scale = max(panel_h / float(ih), panel_w / float(iw * 0.58))
    nw, nh = max(panel_w, int(round(iw * scale))), max(panel_h, int(round(ih * scale)))
    resized = img.resize((nw, nh), Image.Resampling.LANCZOS)
    cx = int(nw * focus_x)
    cy = int(nh * focus_y)
    ox = max(0, min(nw - panel_w, cx - panel_w // 2))
    oy = max(0, min(nh - panel_h, cy - int(panel_h * 0.44)))
    return resized.crop((ox, oy, ox + panel_w, oy + panel_h))


def _compose_fullbleed_triptych(left_img, mid_img, right_img, width, height, accent_rgb, accent2_rgb):
    """3-panel AAA diagonal hero showcase for 3D luxury outfits separated by twin luminous beams."""
    # Each panel gets an oversized slice so diagonal cuts stay filled edge-to-edge
    pw = int(width * 0.48)
    p_left = _crop_portrait_panel(left_img, pw, height, focus_x=0.50, focus_y=0.40)
    p_mid = _crop_portrait_panel(mid_img, pw, height, focus_x=0.50, focus_y=0.40)
    p_right = _crop_portrait_panel(right_img, pw, height, focus_x=0.50, focus_y=0.40)

    canvas = Image.new("RGBA", (width, height), (8, 14, 24, 255))
    # Paste Left panel anchored left
    canvas.paste(p_left, (-int(width * 0.04), 0))

    # Diagonal dividers at ~36%/30% and ~70%/64%
    x1_t, x1_b = int(width * 0.365), int(width * 0.305)
    x2_t, x2_b = int(width * 0.695), int(width * 0.635)

    # Center panel (Neon Cyber Jacket!)
    mid_layer = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    mid_layer.paste(p_mid, ((width - pw) // 2, 0))
    m_mid = Image.new("L", (width, height), 0)
    ImageDraw.Draw(m_mid).polygon([(x1_t, 0), (x2_t, 0), (x2_b, height), (x1_b, height)], fill=255)
    m_mid = m_mid.filter(ImageFilter.GaussianBlur(1.5))
    canvas.paste(mid_layer, (0, 0), m_mid)

    # Right panel (GT Racer!)
    right_layer = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    right_layer.paste(p_right, (width - pw + int(width * 0.05), 0))
    m_right = Image.new("L", (width, height), 0)
    ImageDraw.Draw(m_right).polygon([(x2_t, 0), (width, 0), (width, height), (x2_b, height)], fill=255)
    m_right = m_right.filter(ImageFilter.GaussianBlur(1.5))
    canvas.paste(right_layer, (0, 0), m_right)

    # Twin glowing diagonal energy beams
    lw = max(7, width // 190)
    for (xt, xb, col) in [(x1_t, x1_b, accent_rgb), (x2_t, x2_b, accent2_rgb)]:
        beam = Image.new("RGBA", (width, height), (0, 0, 0, 0))
        ImageDraw.Draw(beam).line([(xt, 0), (xb, height)], fill=col + (225,), width=lw * 3)
        beam = beam.filter(ImageFilter.GaussianBlur(max(7, lw * 2)))
        canvas = Image.alpha_composite(canvas, beam)
        core = Image.new("RGBA", (width, height), (0, 0, 0, 0))
        ImageDraw.Draw(core).line([(xt, 0), (xb, height)], fill=(255, 255, 255, 240), width=max(3, lw // 2))
        canvas = Image.alpha_composite(canvas, core)

    return canvas


def build_poster(spec, width, height, is_tablet=False):
    if spec["layout"] == "triptych":
        l_img = load_and_grade_screenshot(spec["left_raw"])
        m_img = load_and_grade_screenshot(spec["mid_raw"], warm_night_boost=True)
        r_img = load_and_grade_screenshot(spec["right_raw"])
        canvas = _compose_fullbleed_triptych(l_img, m_img, r_img, width, height, spec["accent_rgb"], spec["accent2_rgb"])
    elif spec["layout"] == "dual":
        front_img = load_and_grade_screenshot(
            spec["front_raw"],
            spec.get("front_crop_bot", 0),
            spec.get("front_night", False),
            cockpit_lift=spec.get("front_cockpit", False),
            underwater_boost=spec.get("underwater", False),
        )
        back_img = load_and_grade_screenshot(
            spec["back_raw"],
            spec.get("back_crop_bot", 0),
            spec.get("back_night", False),
            cockpit_lift=spec.get("back_cockpit", False),
            underwater_boost=spec.get("underwater", False),
        )
        canvas = _compose_fullbleed_dual_split(
            front_img, back_img, width, height, spec["accent_rgb"], spec["accent2_rgb"],
            left_x=spec.get("left_x", 0.42), right_x=spec.get("right_x", 0.56),
            left_focus=spec.get("left_focus"), right_focus=spec.get("right_focus"),
        )
    else:
        front_img = load_and_grade_screenshot(
            spec["raw"],
            spec.get("crop_bot", 0),
            spec.get("night", False),
            underwater_boost=spec.get("underwater", False),
        )
        canvas = _cover_crop(front_img, width, height, x_bias=spec.get("x_bias", 0.50), y_bias=spec.get("y_bias", 0.52))

    canvas = _apply_cinematic_scrims(canvas, spec["accent_rgb"], spec["accent2_rgb"])
    draw_modern_header(canvas, width, height, spec, is_tablet=is_tablet, show_icon=spec.get("show_icon", False))
    draw_footer_chips(canvas, width, height, spec["chips"], spec["accent_rgb"], spec["accent2_rgb"], is_tablet=is_tablet)
    return canvas


def build_feature_graphic(lang="tr"):
    """Generates a razor-sharp, luminous 1024x500 Google Play Store Header / Feature Graphic
    combining Golden Sunset Bosphorus Bridge & Hero Open World Street with glowing brand logo."""
    os.makedirs(OUT_FEATURE, exist_ok=True)
    w, h = 1024, 500

    left_bg = load_and_grade_screenshot(os.path.join(RAW_DIR, "hero_bridge_sunset.png"))
    right_bg = load_and_grade_screenshot(os.path.join(RAW_DIR, "hero_drive_action.png"))
    fg = _compose_fullbleed_dual_split(left_bg, right_bg, w, h, SUN, TEAL, left_focus=0.58, right_focus=0.55)

    scrim = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sc_px = scrim.load()
    for x in range(w):
        a = int(228 * max(0.0, 1.0 - x / (w * 0.68)) ** 0.78)
        for y in range(h):
            sc_px[x, y] = (6, 14, 34, a)
    fg = Image.alpha_composite(fg, scrim)

    logo = Image.open(os.path.join(PROJECT_DIR, "Assets/GRIDROAM/Resources/UI/Branding", "ourworld_logo_en.png" if lang == "en" else "ourworld_logo_tr.png")).convert("RGBA")
    logo = logo.crop(logo.getbbox())
    logo = logo.resize((580, round(logo.height * 580 / logo.width)), Image.Resampling.LANCZOS)
    fg.alpha_composite(logo, (28, 36))
    draw = ImageDraw.Draw(fg)
    line = "Drive  •  Dive  •  Farm  •  Style" if lang == "en" else "Sür  •  Dal  •  Çiftlik  •  Stil"
    draw_text_with_glow(draw, 42, 412, line, get_font(FONT_BOLD_PATH, 34), (255, 224, 140, 255), sh_off=3, stroke_w=2)
    is_en = lang == "en"

    fname = "feature_graphic_en_1024x500.png" if is_en else "feature_graphic_1024x500.png"
    out_file = os.path.join(OUT_FEATURE, fname)
    fg.convert("RGB").save(out_file, "PNG", optimize=True)
    if not is_en:
        shutil.copyfile(out_file, STORE_FEATURE_DST)
    print(f"  -> Saved {out_file} (1024x500)")
    return out_file


def _spec(id_, lang, tr, en, accent, accent2, raw=None, front=None, back=None, triptych=None, night=False, icon=False, **extra):
    """One poster. tr / en are (badge, title, highlighted words, subtitle, three chips)."""
    badge, title, highlight, sub, chips = en if lang == "en" else tr
    p = lambda n: os.path.join(RAW_DIR, n + ".png")
    spec = {"id": id_, "badge": badge, "title": title, "highlight": highlight, "sub": sub, "chips": chips, "show_icon": icon,
            "accent_rgb": accent, "accent2_rgb": accent2}
    if triptych:
        spec.update({"layout": "triptych", "left_raw": p(triptych[0]), "mid_raw": p(triptych[1]), "right_raw": p(triptych[2])})
    elif raw:
        spec.update({"layout": "single", "raw": p(raw), "night": night})
    else:
        spec.update({"layout": "dual", "front_raw": p(front), "back_raw": p(back)})
    spec.update(extra)
    return spec


TEAL, SUN, LEAF, CORAL, CYAN_NEON = (48, 232, 216), (255, 204, 72), (86, 240, 142), (255, 126, 82), (82, 224, 255)


def poster_specs(lang):
    return [
        _spec("01_world", lang,
              ("BİZİM DÜNYAMIZ · AÇIK DÜNYA", "KENDİ HAYATINI YAŞA", "YAŞA", "Mahallende yürü, arabana atla, işini kur ve şehri keşfet", ["DEV AÇIK DÜNYA", "ÖZGÜR KEŞİF", "ÇEVRİMDIŞI"]),
              ("OUR WORLD · OPEN WORLD", "LIVE YOUR OWN WORLD", "OWN WORLD", "Roam the streets, drive any car, start businesses & explore", ["HUGE OPEN WORLD", "EXPLORE FREELY", "OFFLINE"]),
              TEAL, SUN, raw="hero_world", icon=True, x_bias=0.45, y_bias=0.46),
        _spec("02_drive", lang,
              ("GERÇEKÇİ SÜRÜŞ & KOKPİT", "DİREKSİYONA GEÇ, SÜR", "SÜR", "Detaylı 3D araç iç mekânı, canlı trafik ve yarış pistleri", ["3D KOKPİT İÇ MEKÂN", "CANLI TRAFİK", "YARIŞ & PARK"]),
              ("REALISTIC DRIVING & COCKPIT", "TAKE THE WHEEL & DRIVE", "DRIVE", "Detailed 3D car interiors, live city traffic & race circuits", ["3D CAR COCKPIT", "LIVE TRAFFIC", "RACING & PARKING"]),
              CYAN_NEON, SUN, front="hero_cockpit", back="hero_drive_action", front_cockpit=True, left_focus=0.42, right_focus=0.54),
        _spec("03_diving", lang,
              ("30 M DERİN BOĞAZ DALIŞI", "DEV BALIKLAR & RESİFLER", "RESİFLER", "Çekiç başlı köpekbalığı, dev kartal vatoz ve batıklarla yüz", ["30 M DERİN RESİF", "8 DEV DENİZ CANLISI", "ÖZEL DALIŞ TÜPÜ"]),
              ("30 M DEEP BOSPHORUS DIVING", "SWIM WITH SEA GIANTS", "SEA GIANTS", "Dive beside Hammerhead sharks, Eagle Rays & sunken wrecks", ["30 M DEEP REEF", "8 SEA GIANTS", "1-HR SCUBA TANK"]),
              TEAL, SUN, raw="hero_dive_coral_giants", underwater=True, x_bias=0.52, y_bias=0.58),
        _spec("04_istanbul", lang,
              ("İSTANBUL & BOĞAZ", "KÖPRÜYÜ GEÇ, KEŞFET", "KEŞFET", "Gün batımında Boğaz Köprüsü, vapurlar ve Galata Kulesi", ["BOĞAZ KÖPRÜSÜ", "VAPUR & TEKNE", "GALATA KULESİ"]),
              ("ISTANBUL & BOSPHORUS", "CROSS THE BRIDGE", "BRIDGE", "Golden sunset Bosphorus Bridge, ferries & Galata Tower", ["BOSPHORUS BRIDGE", "FERRIES & BOATS", "GALATA TOWER"]),
              SUN, TEAL, front="hero_bridge_sunset", back="hero_galata_golden", left_x=0.54, right_x=0.48),
        _spec("05_style", lang,
              ("8 ÖZEL 3D LÜKS KOLEKSİYON", "TARZINI YARAT, PARLA", "PARLA", "VIP smokin, ışıklı siber ceket, GT kaskı ve altın saatler", ["3D LÜKS KIYAFETLER", "GECE PARLAYAN STİL", "BERBER & BUTİK"]),
              ("8 BESPOKE 3D LUXURY OUTFITS", "STAND OUT IN 3D STYLE", "3D STYLE", "VIP tuxedo, glowing cyber jacket, GT helmet & gold watches", ["3D LUXURY OUTFITS", "NEON NIGHT STYLE", "BARBER & BOUTIQUE"]),
              CYAN_NEON, SUN, triptych=("hero_outfit_tux", "hero_outfit_cyber", "hero_outfit_racer")),
        _spec("06_farm", lang,
              ("AYDOS ÇİFTLİĞİ", "TRAKTÖRLE EK VE BİÇ", "EK VE BİÇ", "Biçerdöver sür, hayvan besle, inşaat ustalarıyla büyü", ["TRAKTÖR & BİÇERDÖVER", "İNŞAAT USTALARI", "HAYVANCILIK"]),
              ("AYDOS FARM", "PLOUGH, SOW & HARVEST", "HARVEST", "Drive tractors & combines, raise animals & grow your farm", ["TRACTOR & COMBINE", "BUILD CREW", "LIVESTOCK"]),
              LEAF, SUN, raw="hero_farm_action", x_bias=0.50, y_bias=0.50),
        _spec("07_garage", lang,
              ("OTO SERVİS & MODİFİYE", "TAMİR ET, İŞİNİ BÜYÜT", "İŞİNİ BÜYÜT", "Aracını hidrolik lifte kaldır, modifiye et ve kâr kazan", ["HİDROLİK LİFT", "MODİFİYE & BOYA", "OTO YIKAMA"]),
              ("GARAGE, TUNING & CAR WASH", "BUILD YOUR CAR EMPIRE", "CAR EMPIRE", "Lift cars on the hoist, tune engines & grow your business", ["HYDRAULIC LIFT", "TUNING & PAINT", "CAR WASH"]),
              CORAL, SUN, raw="hero_garage_lift", x_bias=0.52, y_bias=0.50),
        _spec("08_night", lang,
              ("GECE HAYATI & 5 SPOR", "ŞEHİRDE HEYECAN DURMAZ", "DURMAZ", "Trafik ışıkları, gece sokakları, halı saha ve basketbol", ["TRAFİK IŞIKLARI", "GECE ATMOSFERİ", "5 CANLI SPOR"]),
              ("NIGHT LIFE & 5 LIVE SPORTS", "NON-STOP CITY ACTION", "CITY ACTION", "Glowing traffic lights, night cruising, football & basketball", ["TRAFFIC LIGHTS", "NIGHT CRUISING", "5 LIVE SPORTS"]),
              SUN, CORAL, front="hero_night_traffic", back="hero_football", front_night=True, left_x=0.38, right_x=0.56),
    ]


def main():
    active_lang = "tr"
    if "--lang" in sys.argv:
        idx = sys.argv.index("--lang")
        if idx + 1 < len(sys.argv):
            active_lang = sys.argv[idx + 1].lower()

    posters = poster_specs(active_lang)
    root_dir = os.path.join(SCRIPT_DIR, "en-US") if active_lang == "en" else SCRIPT_DIR

    # Remove stale poster filenames from previous versions so sets stay clean & exact (6 files)
    valid_ids = {f"{p['id']}.png" for p in posters}

    total = 0
    for target_name, cfg in TARGETS.items():
        w, h, is_tab = cfg["w"], cfg["h"], cfg["is_tablet"]
        out_dir = os.path.join(root_dir, target_name)
        os.makedirs(out_dir, exist_ok=True)
        for existing in os.listdir(out_dir):
            if existing.endswith(".png") and existing not in valid_ids:
                os.remove(os.path.join(out_dir, existing))

        print(f"=== Generating [{active_lang}] {target_name} ({w} x {h}, tablet={is_tab}) ===")
        for spec in posters:
            img = build_poster(spec, w, h, is_tab)
            if target_name.startswith("app_store"):
                img = img.convert("RGB")
            out_file = os.path.join(out_dir, f"{spec['id']}.png")
            img.save(out_file, "PNG", optimize=True)
            total += 1
            print(f"  -> {out_file}")

    print(f"=== Generating Google Play Header / Feature Graphic ({active_lang}, 1024 x 500) ===")
    build_feature_graphic(active_lang)
    total += 1

    print(f"=== Generated {total} Vibrant Store Marketing Assets ({active_lang})! ===")


if __name__ == "__main__":
    main()
