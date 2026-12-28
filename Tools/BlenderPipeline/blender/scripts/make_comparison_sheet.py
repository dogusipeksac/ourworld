"""Builds clean side-by-side Before vs After comparison contact sheets (Day 14:00 & Night 22:00)
using Blender's native bpy.data.images buffer (zero external Python package dependencies).
"""
import argparse
import os
import sys
import bpy


def make_grid(pairs, out_path, pair_w=1920, pair_h=886, scale=0.65):
    """pairs: list of (before_path, after_path). Stacks rows vertically: Left = BEFORE, Right = AFTER."""
    tw = int(pair_w * scale)
    th = int(pair_h * scale)
    gap = 6
    rows = len(pairs)
    out_w = tw * 2 + gap
    out_h = th * rows + gap * (rows - 1)
    canvas = [0.09, 0.10, 0.12, 1.0] * (out_w * out_h)

    for r_idx, (bp, ap) in enumerate(pairs):
        # Top-to-bottom row index -> Blender bottom-left Y offset
        oy = (rows - 1 - r_idx) * (th + gap)
        for c_idx, path in enumerate((bp, ap)):
            ox = c_idx * (tw + gap)
            img = bpy.data.images.load(os.path.abspath(path), check_existing=False)
            img.scale(tw, th)
            px = list(img.pixels)
            for y in range(th):
                src = y * tw * 4
                dst = ((oy + y) * out_w + ox) * 4
                canvas[dst:dst + tw * 4] = px[src:src + tw * 4]
            bpy.data.images.remove(img)

    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    comp = bpy.data.images.new("_CompSheet", width=out_w, height=out_h, alpha=True)
    comp.pixels.foreach_set(canvas)
    comp.filepath_raw = os.path.abspath(out_path)
    comp.file_format = "JPEG" if out_path.lower().endswith((".jpg", ".jpeg")) else "PNG"
    comp.save()
    bpy.data.images.remove(comp)
    print(f"[ComparisonSheet] Saved {out_w}x{out_h} -> {out_path}")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--before-dir", required=True)
    ap.add_argument("--after-dir", required=True)
    ap.add_argument("--out-dir", required=True)
    args = ap.parse_args(argv)

    views = [
        "01_trio_street_58fov",
        "02_shop58_facade_58fov",
        "03_vending_prop_58fov",
        "04_sedan_vehicle_58fov",
    ]
    for period in ("day", "night"):
        pairs = []
        for v in views:
            b = os.path.join(args.before_dir, f"{period}_{v}.jpg")
            a = os.path.join(args.after_dir, f"{period}_{v}.jpg")
            if os.path.isfile(b) and os.path.isfile(a):
                pairs.append((b, a))
        if pairs:
            make_grid(pairs, os.path.join(args.out_dir, f"comparison_{period}_before_vs_after.jpg"))


if __name__ == "__main__":
    main()
