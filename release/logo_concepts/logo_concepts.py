import math, os, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = sys.argv[1]
OUT = sys.argv[2]
FONTS = os.path.join(ROOT, "Assets/GRIDROAM/Resources/UI/Fonts")
SORA = os.path.join(FONTS, "Sora-Bold.ttf")
HANKEN = os.path.join(FONTS, "HankenGrotesk-Bold.ttf")
S = 1024  # work size, downsample later

NAVY = (10, 22, 40)
NAVY2 = (16, 44, 70)
TEAL = (30, 196, 178)
TEAL_L = (120, 236, 220)
GOLD = (250, 194, 71)
GOLD_L = (255, 232, 160)
GOLD_D = (214, 132, 20)
WHITE = (245, 248, 252)
RED = (226, 64, 58)


def vgrad(size, top, bottom):
    w, h = size
    g = Image.new("RGB", (1, h))
    for y in range(h):
        t = y / (h - 1)
        g.putpixel((0, y), tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))
    return g.resize((w, h))


def rounded_mask(size, r):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), r, fill=255)
    return m


def glow(img, radius, color, alpha_src):
    g = Image.new("RGBA", img.size, color + (0,))
    a = alpha_src.filter(ImageFilter.GaussianBlur(radius))
    g.putalpha(a)
    return g


def island_scene(d, cx, base, scale, sun=True):
    # sun / moon
    if sun:
        d.ellipse((cx + 120 * scale, base - 430 * scale, cx + 260 * scale, base - 290 * scale), fill=GOLD)
    # island hills
    d.polygon([(cx - 330 * scale, base), (cx - 190 * scale, base - 150 * scale), (cx - 60 * scale, base - 210 * scale),
               (cx + 90 * scale, base - 140 * scale), (cx + 300 * scale, base)], fill=(24, 120, 96))
    d.polygon([(cx - 250 * scale, base), (cx - 120 * scale, base - 95 * scale), (cx + 20 * scale, base - 120 * scale),
               (cx + 220 * scale, base)], fill=(30, 160, 120))
    # lighthouse
    lx = cx - 70 * scale
    top = base - 420 * scale
    d.polygon([(lx - 34 * scale, base - 150 * scale), (lx - 20 * scale, top), (lx + 20 * scale, top),
               (lx + 34 * scale, base - 150 * scale)], fill=WHITE)
    for k in range(3):
        y0 = top + (60 + k * 80) * scale
        d.polygon([(lx - 22 * scale - k * 4 * scale, y0), (lx + 22 * scale + k * 4 * scale, y0),
                   (lx + 25 * scale + k * 4 * scale, y0 + 34 * scale), (lx - 25 * scale - k * 4 * scale, y0 + 34 * scale)], fill=RED)
    d.rectangle((lx - 26 * scale, top - 56 * scale, lx + 26 * scale, top), fill=GOLD_L)
    d.polygon([(lx - 34 * scale, top - 56 * scale), (lx, top - 96 * scale), (lx + 34 * scale, top - 56 * scale)], fill=RED)
    # light beam
    d.polygon([(lx + 20 * scale, top - 40 * scale), (lx + 330 * scale, top - 110 * scale), (lx + 330 * scale, top + 10 * scale)],
              fill=(255, 236, 170))
    # waves
    for k in range(3):
        y = base + (30 + k * 42) * scale
        pts = []
        for x in range(int(cx - 360 * scale), int(cx + 360 * scale), 6):
            pts.append((x, y + math.sin((x - cx) / (34 * scale) + k) * 9 * scale))
        d.line(pts, fill=TEAL_L if k == 0 else TEAL, width=int(14 * scale))


def wordmark(img, top_y, title="BİZİM DÜNYAMIZ"):
    d = ImageDraw.Draw(img)
    w = img.size[0]
    f1 = ImageFont.truetype(SORA, 150)
    a, b = title.split(" ")
    tw = d.textlength(a, font=ImageFont.truetype(SORA, 96))
    d.text(((w - tw) / 2, top_y), a, font=ImageFont.truetype(SORA, 96), fill=WHITE)
    tw2 = d.textlength(b, font=f1)
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    ld.text(((w - tw2) / 2, top_y + 100), b, font=f1, fill=(255, 255, 255, 255))
    grad = vgrad(img.size, GOLD_L, GOLD_D).convert("RGBA")
    grad.putalpha(layer.split()[3])
    shadow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    shadow.paste((0, 0, 0, 160), (0, 0), layer.split()[3].filter(ImageFilter.GaussianBlur(6)))
    img.alpha_composite(shadow, (0, 8))
    img.alpha_composite(grad)


def concept_a():
    """Island crest: rounded tile, night sea, lighthouse island and gold sun."""
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    tile = vgrad((S - 80, S - 80), (18, 56, 92), NAVY).convert("RGBA")
    d = ImageDraw.Draw(tile)
    island_scene(d, (S - 80) // 2, int((S - 80) * .70), 1.15)
    tile.putalpha(rounded_mask(tile.size, 200))
    img.alpha_composite(glow(img, 30, TEAL, Image.new("L", img.size, 0).copy()), (0, 0))
    m = Image.new("L", img.size, 0)
    m.paste(rounded_mask(tile.size, 200), (40, 40))
    img.alpha_composite(glow(img, 26, TEAL, m))
    img.alpha_composite(tile, (40, 40))
    ImageDraw.Draw(img).rounded_rectangle((40, 40, S - 41, S - 41), 200, outline=GOLD, width=16)
    return img


def concept_b():
    """Globe monogram: a teal globe ringed by a gold road with a tiny red car."""
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    c = S // 2
    R = 330
    globe = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gm = Image.new("L", (S, S), 0)
    ImageDraw.Draw(gm).ellipse((c - R, c - R, c + R, c + R), fill=255)
    body = vgrad((S, S), (40, 200, 190), (12, 70, 110)).convert("RGBA")
    globe.paste(body, (0, 0), gm)
    gd = ImageDraw.Draw(globe)
    # continents as soft blobs (island)
    gd.polygon([(c - 200, c - 40), (c - 120, c - 160), (c + 10, c - 180), (c + 60, c - 90), (c - 30, c + 10), (c - 150, c + 40)], fill=(40, 170, 110))
    gd.polygon([(c + 60, c + 60), (c + 190, c + 20), (c + 230, c + 120), (c + 120, c + 200)], fill=(40, 170, 110))
    for k in (-2, -1, 0, 1, 2):
        e = abs(k) * 110
        gd.ellipse((c - R + e, c - R, c + R - e, c + R), outline=(255, 255, 255, 60), width=6)
        y = c + k * 120
        hw = math.sqrt(max(R * R - (k * 120) ** 2, 0))
        gd.line((c - hw, y, c + hw, y), fill=(255, 255, 255, 60), width=6)
    globe.putalpha(Image.composite(globe.split()[3], Image.new("L", (S, S), 0), gm))
    img.alpha_composite(glow(img, 30, TEAL, gm))
    img.alpha_composite(globe)
    # orbit road
    road = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    rd = ImageDraw.Draw(road)
    box = (c - 440, c - 170, c + 440, c + 170)
    rd.ellipse(box, outline=GOLD_D, width=70)
    rd.ellipse(box, outline=GOLD, width=56)
    for a in range(0, 360, 24):
        x = c + 440 * math.cos(math.radians(a)); y = c + 170 * math.sin(math.radians(a))
        rd.ellipse((x - 8, y - 4, x + 8, y + 4), fill=WHITE)
    road = road.rotate(-18, resample=Image.BICUBIC)
    # hide the back half of the ring behind the globe
    back = road.copy()
    back_mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(back_mask).rectangle((0, 0, S, c - 10), fill=255)
    front = Image.composite(road, Image.new("RGBA", (S, S), (0, 0, 0, 0)), Image.eval(back_mask, lambda v: 255 - v))
    behind = Image.composite(back, Image.new("RGBA", (S, S), (0, 0, 0, 0)), back_mask)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.alpha_composite(behind)
    out.alpha_composite(img)
    out.alpha_composite(front)
    # car on the front of the ring
    d = ImageDraw.Draw(out)
    x, y = c + 250, c + 190
    d.rounded_rectangle((x - 70, y - 30, x + 70, y + 12), 16, fill=RED)
    d.rounded_rectangle((x - 40, y - 62, x + 36, y - 24), 14, fill=RED)
    d.rectangle((x - 30, y - 54, x + 26, y - 32), fill=(160, 220, 240))
    d.ellipse((x - 56, y, x - 22, y + 34), fill=(20, 20, 26)); d.ellipse((x + 22, y, x + 56, y + 34), fill=(20, 20, 26))
    d.ellipse((x + 58, y - 22, x + 72, y - 10), fill=GOLD_L)
    return out


def concept_c():
    """Shield crest: island lighthouse on a navy shield, gold rim, ribbon of simulation icons."""
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    m = Image.new("L", (S, S), 0)
    shield = [(160, 120), (S - 160, 120), (S - 160, 560), (S // 2, 920), (160, 560)]
    ImageDraw.Draw(m).polygon(shield, fill=255)
    m = m.filter(ImageFilter.GaussianBlur(1))
    body = vgrad((S, S), (20, 70, 110), NAVY).convert("RGBA")
    d = ImageDraw.Draw(body)
    island_scene(d, S // 2, 640, .9)
    img.alpha_composite(glow(img, 28, GOLD, m))
    img.paste(body, (0, 0), m)
    d = ImageDraw.Draw(img)
    d.line(shield + [shield[0]], fill=GOLD, width=22, joint="curve")
    # ribbon with 5 sim dots
    d.rounded_rectangle((110, 700, S - 110, 800), 50, fill=GOLD_D)
    d.rounded_rectangle((120, 706, S - 120, 790), 44, fill=GOLD)
    cols = [RED, (70, 170, 70), (40, 150, 220), (130, 90, 200), (240, 130, 40)]
    for i, col in enumerate(cols):
        x = 270 + i * 120
        d.ellipse((x - 28, 720, x + 28, 776), fill=col, outline=WHITE, width=6)
    return img


def sheet():
    concepts = [("A · Ada Feneri", concept_a()), ("B · Dünya & Yol", concept_b()), ("C · Simülasyon Kalkanı", concept_c())]
    W = 3 * 560
    out = Image.new("RGBA", (W, 900), (24, 28, 36, 255))
    d = ImageDraw.Draw(out)
    lab = ImageFont.truetype(HANKEN, 34)
    for i, (name, em) in enumerate(concepts):
        cell = Image.new("RGBA", (560, 900), (0, 0, 0, 0))
        e = em.resize((420, 420), Image.LANCZOS)
        cell.alpha_composite(e, (70, 40))
        big = Image.new("RGBA", (1120, 1800), (0, 0, 0, 0))
        wordmark(big, 1000)
        cell.alpha_composite(big.resize((560, 900), Image.LANCZOS))
        out.alpha_composite(cell, (i * 560, 0))
        d.text((i * 560 + 280 - d.textlength(name, font=lab) / 2, 830), name, font=lab, fill=(200, 210, 225))
        em.save(os.path.join(OUT, f"concept_{'abc'[i]}.png"))
    out.convert("RGB").save(os.path.join(OUT, "logo_concepts.png"))


sheet()
