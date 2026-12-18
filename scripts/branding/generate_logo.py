#!/usr/bin/env python3
"""Generates the Bizim Dünyamız / Our World main-menu brand logos & emblem
matching the exact in-game OurWorldUiKit / MainMenuController dark-glass UI system:
  - PanelDark:    #0D1420 (13, 20, 32)
  - PanelGlass:   #14202F (20, 32, 47)
  - BorderActive: #33D1BF (51, 209, 191) — glowing turquoise hairline
  - AccentTeal:   #1EC4B2 (30, 196, 178)
  - AccentGold:   #FAC247 (250, 194, 71)
  - TextPrimary:  #F5F8FC (245, 248, 252)

Outputs (transparent PNG):
  Assets/GRIDROAM/Resources/UI/Branding/ourworld_logo_tr.png
  Assets/GRIDROAM/Resources/UI/Branding/ourworld_logo_en.png
  Assets/GRIDROAM/Resources/UI/Branding/ourworld_emblem.png   (512x512 UI-framed crest)
"""
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FONTS = os.path.join(ROOT, "Assets/GRIDROAM/Resources/UI/Fonts")
OUT = os.path.join(ROOT, "Assets/GRIDROAM/Resources/UI/Branding")
ICON = os.path.join(ROOT, "Assets/GRIDROAM/Art/Store/AppIcon_1024.png")

SORA = os.path.join(FONTS, "Sora-Bold.ttf")
HANKEN = os.path.join(FONTS, "HankenGrotesk-Bold.ttf")

# Exact OurWorldUiKit / MainMenuController color tokens
PANEL_DARK = (13, 20, 32, 246)
PANEL_GLASS = (20, 32, 47, 238)
EDGE_INK = (7, 12, 22, 255)
BORDER_TEAL = (51, 209, 191, 235)
ACCENT_TEAL = (30, 196, 178)
ACCENT_GOLD = (250, 194, 71)
GOLD_LIGHT = (255, 238, 176)
GOLD_DEEP = (224, 144, 26)
TEXT_PRIMARY = (245, 248, 252)
TEXT_COOL = (208, 223, 240)

SS = 2  # 2x supersampling for razor-sharp UI edges


def vertical_gradient(size, stops):
    """stops: list of (t, (r,g,b))"""
    w, h = size
    grad = Image.new("RGBA", (1, max(1, h)))
    px = grad.load()
    for y in range(max(1, h)):
        t = y / max(1, h - 1)
        for i in range(len(stops) - 1):
            t0, c0 = stops[i]
            t1, c1 = stops[i + 1]
            if t0 <= t <= t1:
                k = (t - t0) / max(1e-6, (t1 - t0))
                px[0, y] = tuple(int(c0[j] + (c1[j] - c0[j]) * k) for j in range(3)) + (255,)
                break
    return grad.resize((max(1, w), max(1, h)))


def text_mask(text, font, tracking, size):
    w, h = size
    mask = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(mask)
    x = 0
    asc, desc = font.getmetrics()
    for ch in text:
        d.text((x, 0), ch, font=font, fill=255)
        x += font.getlength(ch) + tracking
    x -= tracking
    bbox = mask.getbbox() or (0, 0, 1, 1)
    return mask.crop((0, 0, max(2, int(x) + 4), asc + desc)), bbox


def dilate(mask, radius):
    if radius <= 0:
        return mask
    out = mask
    remaining = radius
    while remaining > 0:
        step = min(remaining, 5)
        out = out.filter(ImageFilter.MaxFilter(step * 2 + 1))
        remaining -= step
    return out


def make_emblem(size_px):
    """Sleek dark-glass rounded-squircle UI crest matching OurWorldUiKit cards."""
    d = size_px * SS
    pad = int(d * 0.04)
    box = (pad, pad, d - 1 - pad, d - 1 - pad)
    rad = int((d - 2 * pad) * 0.24)

    badge = Image.new("RGBA", (d, d), (0, 0, 0, 0))

    # Outer dark-glass card base
    outer_mask = Image.new("L", (d, d), 0)
    ImageDraw.Draw(outer_mask).rounded_rectangle(box, radius=rad, fill=255)
    badge.paste(Image.new("RGBA", (d, d), PANEL_DARK), (0, 0), outer_mask)

    # Inner artwork inset with subtle dark-slate framing margin
    inset = pad + int(d * 0.042)
    ibox = (inset, inset, d - 1 - inset, d - 1 - inset)
    irad = max(8, int((d - 2 * inset) * 0.205))
    inner_mask = Image.new("L", (d, d), 0)
    ImageDraw.Draw(inner_mask).rounded_rectangle(ibox, radius=irad, fill=255)

    icon = Image.open(ICON).convert("RGBA")
    iw, ih = icon.size
    crop_m = int(min(iw, ih) * 0.04)
    art = icon.crop((crop_m, crop_m, iw - crop_m, ih - crop_m)).resize(
        (ibox[2] - ibox[0] + 1, ibox[3] - ibox[1] + 1), Image.LANCZOS
    )
    art_layer = Image.new("RGBA", (d, d), (0, 0, 0, 0))
    art_layer.paste(art, (ibox[0], ibox[1]))
    badge.paste(art_layer, (0, 0), inner_mask)

    # Subtle dark-glass edge vignette inside artwork so borders pop crisply
    vig = Image.new("L", (d, d), 0)
    ImageDraw.Draw(vig).rounded_rectangle(
        (ibox[0] + int(d * 0.04), ibox[1] + int(d * 0.04), ibox[2] - int(d * 0.04), ibox[3] - int(d * 0.04)),
        radius=max(4, irad - int(d * 0.03)),
        fill=255,
    )
    vig = vig.filter(ImageFilter.GaussianBlur(d * 0.045))
    edge_dark = ImageChops.subtract(inner_mask, vig)
    edge_dark = edge_dark.point(lambda p: int(p * 0.42))
    badge = Image.alpha_composite(
        badge,
        Image.merge("RGBA", (
            Image.new("L", (d, d), 8),
            Image.new("L", (d, d), 14),
            Image.new("L", (d, d), 26),
            edge_dark,
        )),
    )

    # Soft top UI glass sheen (matches OurWorldUiKit.AddSoftTopGlow)
    sheen = Image.new("L", (d, d), 0)
    ImageDraw.Draw(sheen).rounded_rectangle(
        (ibox[0], ibox[1], ibox[2], ibox[1] + int((ibox[3] - ibox[1]) * 0.36)),
        radius=irad,
        fill=38,
    )
    sheen = sheen.filter(ImageFilter.GaussianBlur(d * 0.025))
    sheen = ImageChops.multiply(sheen, inner_mask)
    badge = Image.alpha_composite(
        badge,
        Image.merge("RGBA", (
            Image.new("L", (d, d), 220),
            Image.new("L", (d, d), 255),
            Image.new("L", (d, d), 250),
            sheen,
        )),
    )

    # Dual crisp UI hairline borders via smooth mask subtraction (avoids Pillow arc-join seams!)
    def ring_from_box(b, r, thickness):
        m_out = Image.new("L", (d, d), 0)
        ImageDraw.Draw(m_out).rounded_rectangle(b, radius=r, fill=255)
        b_in = (b[0] + thickness, b[1] + thickness, b[2] - thickness, b[3] - thickness)
        m_in = Image.new("L", (d, d), 0)
        ImageDraw.Draw(m_in).rounded_rectangle(b_in, radius=max(2, r - thickness), fill=255)
        return ImageChops.subtract(m_out, m_in)

    gold_ring_mask = ring_from_box(ibox, irad, max(2, int(d * 0.008)))
    gold_ring = Image.merge("RGBA", (
        Image.new("L", (d, d), ACCENT_GOLD[0]),
        Image.new("L", (d, d), ACCENT_GOLD[1]),
        Image.new("L", (d, d), ACCENT_GOLD[2]),
        gold_ring_mask.point(lambda p: int(p * 0.72)),
    ))
    badge = Image.alpha_composite(badge, gold_ring)

    teal_t = max(3, int(d * 0.013))
    teal_box = (pad - teal_t // 2, pad - teal_t // 2, d - 1 - pad + teal_t // 2, d - 1 - pad + teal_t // 2)
    teal_ring_mask = ring_from_box(teal_box, rad + teal_t // 2, teal_t)
    teal_ring = Image.merge("RGBA", (
        Image.new("L", (d, d), BORDER_TEAL[0]),
        Image.new("L", (d, d), BORDER_TEAL[1]),
        Image.new("L", (d, d), BORDER_TEAL[2]),
        teal_ring_mask,
    ))
    badge = Image.alpha_composite(badge, teal_ring)
    return badge.resize((size_px, size_px), Image.LANCZOS)


def sleek_word(text, font, tracking, fill_stops, edge_px, shadow_blur, shadow_y):
    """Clean modern UI display typography — crisp razor edge + soft glass shadow (no cartoon bubble!)."""
    mask, _ = text_mask(text, font, tracking, (font.size * (len(text) + 2), int(font.size * 1.55)))
    pad = edge_px + shadow_blur * 2 + shadow_y + 10 * SS
    w, h = mask.size
    W, H = w + pad * 2, h + pad * 2
    m = Image.new("L", (W, H), 0)
    m.paste(mask, (pad, pad))

    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    edged = dilate(m, edge_px)

    # Soft ambient dark-glass drop shadow (readable over any bright sky or night scene)
    soft = edged.filter(ImageFilter.GaussianBlur(shadow_blur))
    soft_alpha = soft.point(lambda p: min(255, int(p * 0.78)))
    sh_layer = Image.merge("RGBA", (
        Image.new("L", (W, H), 5),
        Image.new("L", (W, H), 10),
        Image.new("L", (W, H), 20),
        soft_alpha,
    ))
    tmp = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    tmp.paste(sh_layer, (0, shadow_y))
    out = Image.alpha_composite(out, tmp)

    # Subtle 2px crisp dark depth lip (sleek modern UI contrast, NOT comic extrusion)
    lip = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    lip.paste(Image.new("RGBA", (W, H), EDGE_INK), (0, max(2, edge_px)), edged)
    out = Image.alpha_composite(out, lip)

    # Razor-thin clean dark edge
    ol = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ol.paste(Image.new("RGBA", (W, H), EDGE_INK), (0, 0), edged)
    out = Image.alpha_composite(out, ol)

    # Satin gradient fill
    bbox = m.getbbox()
    gh = max(1, bbox[3] - bbox[1])
    grad = vertical_gradient((W, gh), fill_stops)
    fill_canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    fill_canvas.paste(grad, (0, bbox[1]))
    fl = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    fl.paste(fill_canvas, (0, 0), m)
    out = Image.alpha_composite(out, fl)

    # Fine 1.5px top specular rim highlight
    shifted = Image.new("L", (W, H), 0)
    shifted.paste(m, (0, 2 * SS))
    spec = ImageChops.subtract(m, shifted)
    spec_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    spec_layer.paste(Image.new("RGBA", (W, H), (255, 255, 255, 135)), (0, 0), spec)
    out = Image.alpha_composite(out, spec_layer)

    return out.crop(out.getbbox())


def ui_glass_pill(text, height_px):
    """Exact OurWorldUiKit dark-slate glass pill with hairline turquoise border & gold live dot."""
    h = height_px * SS
    font = ImageFont.truetype(HANKEN, int(h * 0.46))
    tracking = int(h * 0.085)
    tw = sum(font.getlength(c) + tracking for c in text) - tracking

    dot_r = int(h * 0.115)
    dot_gap = int(h * 0.28)
    padx = int(h * 0.56)
    w = int(padx * 2 + dot_r * 2 + dot_gap + tw)

    pad = 10 * SS
    W, H = w + pad * 2, h + pad * 2
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    box = (pad, pad, pad + w, pad + h)

    # Soft shadow
    m = Image.new("L", (W, H), 0)
    ImageDraw.Draw(m).rounded_rectangle(box, radius=h // 2, fill=255)
    sh = m.filter(ImageFilter.GaussianBlur(5 * SS)).point(lambda p: int(p * 0.65))
    sh_layer = Image.merge("RGBA", (
        Image.new("L", (W, H), 5),
        Image.new("L", (W, H), 10),
        Image.new("L", (W, H), 20),
        sh,
    ))
    tmp = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    tmp.paste(sh_layer, (0, 3 * SS))
    img = Image.alpha_composite(img, tmp)

    # Dark-slate glass body gradient (#14202F -> #0D1420)
    grad = vertical_gradient((W, H), [(0.0, (22, 36, 54)), (1.0, (12, 19, 31))])
    grad.putalpha(242)
    body = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    body.paste(grad, (0, 0), m)
    img = Image.alpha_composite(img, body)

    # Hairline glowing turquoise border (BorderActive #33D1BF)
    border = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bd = ImageDraw.Draw(border)
    bd.rounded_rectangle(box, radius=h // 2, outline=BORDER_TEAL, width=max(2, int(2.2 * SS)))

    # Glowing AccentGold indicator dot on the left
    cx = pad + padx + dot_r
    cy = pad + h // 2
    dot_glow = Image.new("L", (W, H), 0)
    ImageDraw.Draw(dot_glow).ellipse((cx - dot_r * 2, cy - dot_r * 2, cx + dot_r * 2, cy + dot_r * 2), fill=160)
    dot_glow = dot_glow.filter(ImageFilter.GaussianBlur(3 * SS))
    gl_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gl_layer.paste(Image.new("RGBA", (W, H), ACCENT_GOLD + (255,)), (0, 0), dot_glow)
    img = Image.alpha_composite(img, gl_layer)

    bd.ellipse((cx - dot_r, cy - dot_r, cx + dot_r, cy + dot_r), fill=ACCENT_GOLD + (255,))
    img = Image.alpha_composite(img, border)

    # Tracked crisp white label
    d = ImageDraw.Draw(img)
    x = cx + dot_r + dot_gap
    asc, desc = font.getmetrics()
    y = pad + (h - (asc + desc)) // 2 + int(h * 0.02)
    for c in text:
        d.text((x, y), c, font=font, fill=TEXT_PRIMARY + (255,))
        x += font.getlength(c) + tracking

    return img.crop(img.getbbox())


def build_logo(line1, line2, tag, out_path):
    W, H = 1640 * SS, 620 * SS
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    emblem_d = 396
    emblem = make_emblem(emblem_d).resize((emblem_d * SS, emblem_d * SS), Image.LANCZOS)

    f1 = ImageFont.truetype(SORA, 102 * SS)
    f2 = ImageFont.truetype(SORA, 182 * SS)

    w1 = sleek_word(
        line1, f1, int(15 * SS),
        [(0.0, TEXT_PRIMARY), (1.0, TEXT_COOL)],
        edge_px=3 * SS, shadow_blur=7 * SS, shadow_y=4 * SS,
    )
    w2 = sleek_word(
        line2, f2, int(5 * SS),
        [(0.0, GOLD_LIGHT), (0.48, ACCENT_GOLD), (1.0, GOLD_DEEP)],
        edge_px=4 * SS, shadow_blur=9 * SS, shadow_y=6 * SS,
    )
    pill = ui_glass_pill(tag, 56)

    # Sleek AccentTeal accent bar AFTER line1 so B/D/Pill share a razor-clean left axis
    bar_w, bar_h = 56 * SS, 8 * SS
    bar = Image.new("RGBA", (bar_w + 8 * SS, bar_h + 8 * SS), (0, 0, 0, 0))
    ImageDraw.Draw(bar).rounded_rectangle(
        (4 * SS, 4 * SS, 4 * SS + bar_w, 4 * SS + bar_h),
        radius=bar_h // 2,
        fill=ACCENT_TEAL + (255,),
    )

    text_w = max(w1.width + bar.width + 16 * SS, w2.width, pill.width)
    gap = 34 * SS
    total_w = emblem.width + gap + text_w
    scale = min(1.0, (W - 48 * SS) / total_w)
    if scale < 1.0:
        emblem = emblem.resize((int(emblem.width * scale), int(emblem.height * scale)), Image.LANCZOS)
        w1 = w1.resize((int(w1.width * scale), int(w1.height * scale)), Image.LANCZOS)
        w2 = w2.resize((int(w2.width * scale), int(w2.height * scale)), Image.LANCZOS)
        pill = pill.resize((int(pill.width * scale), int(pill.height * scale)), Image.LANCZOS)
        bar = bar.resize((int(bar.width * scale), int(bar.height * scale)), Image.LANCZOS)
        gap = int(gap * scale)

    stack_h = w1.height + w2.height + pill.height - 26 * SS
    x0 = 24 * SS
    ey = (H - emblem.height) // 2
    tx = x0 + emblem.width + gap
    ty = (H - stack_h) // 2

    # Subtle ambient turquoise + gold UI glow behind the dark-glass crest
    glow = Image.new("L", (W, H), 0)
    ImageDraw.Draw(glow).rounded_rectangle(
        (x0 + 4 * SS, ey + 4 * SS, x0 + emblem.width - 4 * SS, ey + emblem.height - 4 * SS),
        radius=int(emblem.width * 0.24),
        fill=95,
    )
    glow = glow.filter(ImageFilter.GaussianBlur(22 * SS))
    gl = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gl.paste(Image.new("RGBA", (W, H), ACCENT_TEAL + (255,)), (0, 0), glow)
    canvas = Image.alpha_composite(canvas, gl)

    canvas.alpha_composite(emblem, (x0, ey))
    canvas.alpha_composite(w1, (tx + 2 * SS, ty))
    canvas.alpha_composite(bar, (tx + w1.width + 14 * SS, ty + (w1.height - bar.height) // 2 + 2 * SS))
    canvas.alpha_composite(w2, (tx, ty + w1.height - 22 * SS))
    canvas.alpha_composite(pill, (tx + 2 * SS, ty + w1.height + w2.height - 24 * SS))

    canvas = canvas.crop(canvas.getbbox())
    final = canvas.resize((canvas.width // SS, canvas.height // SS), Image.LANCZOS)
    final.save(out_path, optimize=True)
    print("wrote", out_path, final.size)


def main():
    os.makedirs(OUT, exist_ok=True)
    build_logo("BİZİM", "DÜNYAMIZ", "YAŞAYAN AÇIK DÜNYA  ·  ADA HAYATI", os.path.join(OUT, "ourworld_logo_tr.png"))
    build_logo("OUR", "WORLD", "LIVING OPEN WORLD  ·  ISLAND LIFE", os.path.join(OUT, "ourworld_logo_en.png"))
    em = make_emblem(512)
    em.save(os.path.join(OUT, "ourworld_emblem.png"), optimize=True)
    print("wrote emblem", em.size)


if __name__ == "__main__":
    main()
