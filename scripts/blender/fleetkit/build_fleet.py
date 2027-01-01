"""Master Blender 5.3 Fleet Builder & Asset QA Verifier for GRIDROAM.

Usage:
  /Applications/Blender.app/Contents/MacOS/Blender --background --python scripts/blender/fleetkit/build_fleet.py
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

PROJECT_ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "GRIDROAM", "Resources", "Fleet")

import wheels
import cars
import twowheelers
import ships


def verify_lod_summary(asset_name, summary):
    """Enforces strict LOD0 > LOD1 > LOD2 >= 1 triangle reduction across every articulated part group."""
    if not summary:
        raise RuntimeError(f"Empty export {asset_name}")
    prefixes = sorted({k.rsplit("_L", 1)[0] for k in summary.keys()})
    for p in prefixes:
        t0 = summary.get(f"{p}_L0", 0)
        t1 = summary.get(f"{p}_L1", 0)
        t2 = summary.get(f"{p}_L2", 0)
        if not (t0 > t1 > t2 >= 1):
            raise RuntimeError(f"[QA FAIL] {asset_name}:{p} invalid LOD triangle cascade: L0={t0}, L1={t1}, L2={t2}")


def main():
    t_start = time.time()
    os.makedirs(OUT_DIR, exist_ok=True)
    print(f"=== Building GRIDROAM Blender 5.3 Fleet -> {OUT_DIR} ===")

    all_reports = {}

    w_sum = wheels.export_all_wheels(OUT_DIR)
    verify_lod_summary("Wheels_Fleet", w_sum)
    all_reports["Wheels_Fleet"] = w_sum

    car_rep = cars.export_all_cars_and_commercial(OUT_DIR)
    for k, v in car_rep.items():
        verify_lod_summary(k, v)
        all_reports[k] = v

    cyc_rep = twowheelers.export_all_cycles(OUT_DIR)
    for k, v in cyc_rep.items():
        verify_lod_summary(k, v)
        all_reports[k] = v

    ship_rep = ships.export_all_ships(OUT_DIR)
    for k, v in ship_rep.items():
        verify_lod_summary(k, v)
        all_reports[k] = v

    print("\n=== FLEET QA SUMMARY (Triangle Counts) ===")
    for asset, summ in all_reports.items():
        parts_str = ", ".join(f"{k}={v}" for k, v in summ.items())
        print(f"  {asset:16s} | {parts_str}")

    fbx_files = sorted(f for f in os.listdir(OUT_DIR) if f.endswith(".fbx"))
    if len(all_reports) != 31 or set(fbx_files) != {name+".fbx" for name in all_reports}:
        raise RuntimeError("Unexpected fleet inventory")
    total_kb = sum(os.path.getsize(os.path.join(OUT_DIR, f)) for f in fbx_files) / 1024.0
    print(f"\n=== EXPORT COMPLETE: {len(fbx_files)} FBX assets ({total_kb:.1f} KB total) in {time.time() - t_start:.1f}s ===")


if __name__ == "__main__":
    main()
