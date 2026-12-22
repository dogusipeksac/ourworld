#!/usr/bin/env python3
"""Generates the App Store (iOS 27+) Product Page "Header and Search Results" creative.

One Universal asset per locale (16:9, 5244 x 2950, PNG, no alpha) is used by App Store Connect for
both the product page header (21:9 crop) and the search results card (3:2 crop). The logo and the
phrase stay inside Apple's Universal Art Safe Area (1402 x 962 px at x=1921, y=660); the rest is
gameplay that may be cropped. Upload with release/upload_ourworld_header.rb.
Output: release/store_screenshots/app_store_header/<locale>/universal_5244x2950.png
"""
import os

from PIL import Image, ImageDraw

import generate_store_posters as gp

W, H = 5244, 2950
SAFE_X, SAFE_Y, SAFE_W, SAFE_H = 1921, 660, 1402, 962
SAFE_CX = SAFE_X + SAFE_W // 2
MID_Y = 1300  # seam between the upper and lower side pictures: both stay visible in the 21:9 header
SLANT = 260   # how far the side seams lean over the full height
OUT_ROOT = os.path.join(gp.SCRIPT_DIR, "app_store_header")
BRANDING = os.path.join(gp.PROJECT_DIR, "Assets/GRIDROAM/Resources/UI/Branding")

LOCALES = {
    "tr": ("ourworld_logo_tr.png", "İstanbul'da Kendi Hayatını Yaşa"),
    "en-US": ("ourworld_logo_en.png", "Live Your Own Istanbul Life"),
}

# picture, box (left, top, right, bottom), horizontal and vertical crop position
PANELS = [
    ("drive_day", (0, 0, 1900, MID_Y), 0.5, 0.72),
    ("farm_tractor", (0, MID_Y, 1900, H), 0.42, 0.7),
    ("football", (3344, 0, W, MID_Y), 0.2, 0.75),
    ("dive_0", (3344, MID_Y, W, H), 0.4, 0.75),
]


def shot(name):
    return gp.load_and_grade_screenshot(os.path.join(gp.RAW_DIR, name + ".png")).convert("RGBA")


def build(locale):
    logo_file, phrase = LOCALES[locale]
    town = shot("aerial_town")
    town = town.crop((0, int(town.height * 0.26), town.width, town.height))  # rooftops only, no grey sky
    canvas = gp._cover_crop(town, W, H, 0.62, 0.5)

    # Side pictures behind slanted seams
    left = [(0, 0), (1740 + SLANT // 2, 0), (1740 - SLANT // 2, H), (0, H)]
    right = [(W, 0), (3504 + SLANT // 2, 0), (3504 - SLANT // 2, H), (W, H)]
    sides = Image.new("RGBA", (W, H))
    for name, (x0, y0, x1, y1), bx, by in PANELS:
        sides.paste(gp._cover_crop(shot(name), x1 - x0, y1 - y0, bx, by), (x0, y0))
    mask = Image.new("L", (W, H), 0)
    md = ImageDraw.Draw(mask)
    md.polygon(left, fill=255)
    md.polygon(right, fill=255)
    canvas.paste(sides, (0, 0), mask)

    # Deep blue over the middle panel, strongest behind the logo and lighter towards the bottom
    stops = [(0, 205), (SAFE_Y, 225), (SAFE_Y + SAFE_H, 205), (H, 60)]
    column = Image.new("L", (1, H))
    for y in range(H):
        (y0, a0), (y1, a1) = next((p, q) for p, q in zip(stops, stops[1:]) if y <= q[0])
        column.putpixel((0, y), round(a0 + (a1 - a0) * (y - y0) / (y1 - y0)))
    tint = Image.new("RGBA", (W, H), (10, 38, 92, 255))
    tint.putalpha(Image.composite(Image.new("L", (W, H), 0), column.resize((W, H)), mask))
    canvas.alpha_composite(tint)

    # Seams
    lines = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lines)
    seams = [(left[1], left[2]), (right[1], right[2])]
    x_at = lambda a, b, y: a[0] + (b[0] - a[0]) * y / H
    seams += [((0, MID_Y), (x_at(*seams[0], MID_Y), MID_Y)), ((x_at(*seams[1], MID_Y), MID_Y), (W, MID_Y))]
    for a, b in seams:
        ld.line([a, b], fill=(255, 255, 255, 255), width=22)
    canvas.alpha_composite(lines)

    # Safe area: logo and phrase
    logo = Image.open(os.path.join(BRANDING, logo_file)).convert("RGBA")
    logo = logo.crop(logo.getbbox())
    k = min((SAFE_W - 20) / logo.width, 780 / logo.height)
    logo = logo.resize((round(logo.width * k), round(logo.height * k)), Image.Resampling.LANCZOS)
    font = gp.fit_font(gp.FONT_BOLD_PATH, phrase, 96, SAFE_W - 60, 60)
    bb = font.getbbox(phrase)
    top = SAFE_Y + (SAFE_H - (logo.height + 40 + bb[3] - bb[1])) // 2
    canvas.alpha_composite(logo, (SAFE_CX - logo.width // 2, top))
    gp.draw_text_with_glow(ImageDraw.Draw(canvas), SAFE_CX - (bb[2] - bb[0]) // 2 - bb[0], top + logo.height + 40 - bb[1],
                           phrase, font, (255, 224, 140, 255), sh_off=6)
    return canvas.convert("RGB")


def main():
    for locale in LOCALES:
        out_file = os.path.join(OUT_ROOT, locale, "universal_5244x2950.png")
        os.makedirs(os.path.dirname(out_file), exist_ok=True)
        img = build(locale)
        assert img.size == (W, H) and img.mode == "RGB"
        img.save(out_file, "PNG", optimize=True)
        print(f"-> {out_file} ({os.path.getsize(out_file) / 1e6:.1f} MB)")


if __name__ == "__main__":
    main()
