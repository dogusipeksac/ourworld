#!/usr/bin/env python3
"""Builds the main menu logos and the emblem from the rendered planet and the rendered 3D wordmarks.

Sources: scripts/branding/keyart/world_planet.png, wordmark_tr.png, wordmark_en.png (render_world_logo.py, render_wordmark.py)
Outputs: Assets/GRIDROAM/Resources/UI/Branding/ourworld_logo_tr.png, ourworld_logo_en.png and ourworld_emblem.png
"""
import os

from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "..", "Assets/GRIDROAM/Resources/UI/Branding"))
W, H = 1180, 633


def art(name):
    im = Image.open(os.path.join(HERE, "keyart", name)).convert("RGBA")
    return im.crop(im.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox())


def fit(im, w, h):
    k = min(w / im.width, h / im.height)
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)


def place(canvas, im, x, y):
    s = Image.new("RGBA", canvas.size, (4, 16, 32, 0))
    a = Image.new("L", canvas.size, 0)
    a.paste(im.getchannel("A"), (x, y + 8))
    s.putalpha(a.filter(ImageFilter.GaussianBlur(10)).point(lambda v: int(v * .5)))
    canvas.alpha_composite(s)
    canvas.alpha_composite(im, (x, y))


def logo(word, out):
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    planet = fit(art("world_planet.png"), 520, H - 40)
    text = fit(art(word), W - planet.width - 50, 330)
    place(canvas, planet, 14, (H - planet.height) // 2 - 4)
    place(canvas, text, planet.width + 26, (H - text.height) // 2 + 6)
    canvas.save(os.path.join(OUT, out), optimize=True)


def launch_screen():
    """iOS launch screen: the logo on the same colour as the launch screen background."""
    path = os.path.abspath(os.path.join(HERE, "..", "..", "Assets/GRIDROAM/Art/UI/OurWorld_LaunchScreen.png"))
    w, h = Image.open(path).size
    bg = Image.new("RGBA", (w, h), (15, 20, 25, 255))
    lg = fit(Image.open(os.path.join(OUT, "ourworld_logo_tr.png")), int(w * .46), int(h * .5))
    bg.alpha_composite(lg, ((w - lg.width) // 2, (h - lg.height) // 2))
    bg.convert("RGB").save(path, optimize=True)


def main():
    logo("wordmark_tr.png", "ourworld_logo_tr.png")
    logo("wordmark_en.png", "ourworld_logo_en.png")
    em = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    p = fit(art("world_planet.png"), 488, 488)
    place(em, p, (512 - p.width) // 2, (512 - p.height) // 2 - 4)
    em.save(os.path.join(OUT, "ourworld_emblem.png"), optimize=True)
    launch_screen()
    print("wrote logos, emblem and launch screen")


if __name__ == "__main__":
    main()
