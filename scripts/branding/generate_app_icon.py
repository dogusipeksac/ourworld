#!/usr/bin/env python3
"""Builds the Bizim Dünyamız / Our World app icon: the planet emblem in front of a sunset sky.

Source: scripts/branding/keyart/world_planet.png (render_world_logo.py, made from the game's own models).
Outputs (full-bleed, opaque; the stores round the corners):
  Assets/GRIDROAM/Art/Store/AppIcon_1024.png, Assets/GRIDROAM/Resources/UI/Icons/ourworld_menu_icon.png (256 px),
  StoreAssets/AppStore_Icon_1024.png and StoreAssets/GooglePlay_Icon_512.png
"""
import os

from PIL import Image, ImageChops, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
PLANET = os.path.join(HERE, "keyart", "world_planet.png")
SKY = [(0, (21, 74, 122)), (.34, (45, 132, 168)), (.60, (250, 176, 92)), (.80, (255, 205, 128)), (1, (255, 222, 160))]


def sky(size):
    strip = Image.new("RGB", (1, size))
    for y in range(size):
        t = y / (size - 1)
        for (a, ca), (b, cb) in zip(SKY, SKY[1:]):
            if t <= b:
                k = (t - a) / (b - a)
                strip.putpixel((0, y), tuple(round(p + (q - p) * k) for p, q in zip(ca, cb)))
                break
    return strip.resize((size, size))


def glow(size, box, color, blur, strength):
    m = Image.new("L", (size, size), 0)
    ImageDraw.Draw(m).ellipse(box, fill=strength)
    return Image.new("RGB", (size, size), color), m.filter(ImageFilter.GaussianBlur(blur))


def build(size=1024):
    img = sky(size)
    s = size / 1024
    for box, color, blur, k in (((130, 60, 890, 820), (255, 226, 160), 95, 235), ((330, 180, 700, 550), (255, 246, 214), 60, 170)):
        c, m = glow(size, [v * s for v in box], color, blur * s, k)
        img = Image.composite(c, img, m)
    planet = Image.open(PLANET).convert("RGBA").crop((222, 108, 1378, 1264)).resize((size, size), Image.LANCZOS)
    # warm light wraps around the edge, so the planet sits in the sky instead of on top of it
    a = planet.getchannel("A")
    rim = ImageChops.multiply(ImageChops.subtract(a, a.filter(ImageFilter.GaussianBlur(16 * s))), a).point(lambda v: min(150, v))
    shadow = Image.new("RGBA", (size, size), (12, 40, 70, 0))
    shadow.putalpha(a.filter(ImageFilter.GaussianBlur(20 * s)).point(lambda v: int(v * .38)))
    img = img.convert("RGBA")
    img.alpha_composite(shadow)
    img.alpha_composite(planet)
    warm = Image.new("RGBA", (size, size), (255, 214, 150, 255))
    warm.putalpha(rim)
    img.alpha_composite(warm)
    return img.convert("RGB")


def main():
    img = build()
    for path, px in (("Assets/GRIDROAM/Art/Store/AppIcon_1024.png", 1024), ("Assets/GRIDROAM/Resources/UI/Icons/ourworld_menu_icon.png", 256),
                     ("StoreAssets/AppStore_Icon_1024.png", 1024), ("StoreAssets/GooglePlay_Icon_512.png", 512)):
        img.resize((px, px), Image.LANCZOS).save(os.path.join(ROOT, path), optimize=True)
        print("wrote", path)


if __name__ == "__main__":
    main()
