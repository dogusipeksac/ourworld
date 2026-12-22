#!/usr/bin/env python3
"""Builds the Bizim Dünyamız / Our World app icon from a real in-game frame:
Deniz on the Zümrüt Göleti pier at sunset, the real lake, trees and apartment blocks behind him.

Source: scripts/branding/keyart/deniz_lake_real.png, rendered in the real GarageHarbor scene by
  Unity -batchmode -executeMethod OurWorld.EditorTools.AutoServicePlayVerifier.RunKeyArtShots
Only a light grade is applied: livelier sunset sky, a touch more contrast and colour, soft vignette.

Outputs (full-bleed, opaque; the stores round the corners):
  Assets/GRIDROAM/Art/Store/AppIcon_1024.png
  Assets/GRIDROAM/Resources/UI/Icons/ourworld_menu_icon.png  (256 px)
Then run generate_logo.py: the menu emblem and wordmark logos are built from AppIcon_1024.png.
"""
import os

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SOURCE = os.path.join(HERE, "keyart", "deniz_lake_real.png")
ICON_OUT = os.path.join(ROOT, "Assets/GRIDROAM/Art/Store/AppIcon_1024.png")
MENU_OUT = os.path.join(ROOT, "Assets/GRIDROAM/Resources/UI/Icons/ourworld_menu_icon.png")


def main():
    img = Image.open(SOURCE).convert("RGB").resize((1024, 1024), Image.LANCZOS)

    # livelier sunset sky: purple at the top fading into warm orange, only above the tree line
    sky = Image.linear_gradient("L").resize((1024, 1024))
    tint = Image.new("RGB", img.size, (150, 70, 170))
    warm = Image.new("RGB", img.size, (255, 150, 80))
    tinted = Image.composite(warm, tint, sky)
    sky_mask = Image.linear_gradient("L").resize((1024, 1024)).point(lambda v: max(0, 150 - v) * 255 // 150)
    sky_mask = sky_mask.point(lambda v: int(v * .42))
    img = Image.composite(Image.blend(img, tinted, .55), img, sky_mask)

    img = ImageEnhance.Contrast(img).enhance(1.10)
    img = ImageEnhance.Color(img).enhance(1.18)
    img = ImageEnhance.Sharpness(img).enhance(1.2)

    vig = Image.new("L", img.size, 0)
    ImageDraw.Draw(vig).ellipse((-240, -200, 1264, 1280), fill=255)
    vig = vig.filter(ImageFilter.GaussianBlur(150))
    dark = Image.new("RGB", img.size, (10, 8, 24))
    img = Image.composite(img, dark, vig.point(lambda v: int(110 + v * 145 / 255)))

    img.save(ICON_OUT, optimize=True)
    img.resize((256, 256), Image.LANCZOS).save(MENU_OUT, optimize=True)
    print("wrote", ICON_OUT, "and", MENU_OUT)


if __name__ == "__main__":
    main()
