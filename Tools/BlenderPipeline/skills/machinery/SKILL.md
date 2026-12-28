---
name: gridroam-blender-machinery
description: Agricultural tractors, harvesters, garage lifts, construction cranes, and articulated industrial equipment workflow for GRIDROAM mobile URP.
---

# GRIDROAM Agricultural & Industrial Machinery Skill

## 1. Real-World Mechanical Dimensions & Articulation Pivots
- Drivable heavy machinery (`Comm_Tractor`, `Comm_Combine`) uses `fleet` `u2b` vehicle space matching wheel hub and implement hitch offsets; static garage/factory equipment uses `worldkit` (`+Y` front, `+Z` up, ground at `Z = 0.0`).
- Articulated arms, hydraulic rams, lift forks, and rotating headers must place local object origins at exact mechanical hinge axes and set `obj["allow_local_pivot"] = True` when resting at non-zero pitch.

## 2. Gameplay-Camera Mechanical Silhouette
- Separate heavy cast-iron chassis frame, sloped engine hood with recessed cooling grilles, ROPS cab pillars + glazed cabin, curved mudguard fenders, vertical exhaust stack with perforated heat shield, and 3-point hydraulic linkage.
- Model functional brackets, flange plates, and gussets so parts never float or intersect blindly.

## 3. Industrial PBR Surface Separation
- Drivable machinery (`Coachwork.shader`): painted sheet-metal (`Paint`), heavy cast iron (`Gunmetal` / `DarkMetal`, `gloss 0.52–0.60`), machined hydraulic rods (`Chrome`, `gloss 0.94`), cab glazing (`Glass`), work floodlights (`Head` / `Tail` / `Amber`), and cab leather (`LeatherBlack`).
- Static workshop/industrial equipment (`WK_Shared.mat`): `PMETAL`, `METAL`, `RUBBER`, and yellow-black hazard accents (`#DDA32C` / `#24282C`), `1` draw call.

## 4. Scene-Derived Mobile Budgets
- Drivable heavy machinery (`drivable_heavy`): `LOD0 <= 9,500` tris (`<= 6` draw calls), `LOD1 <= 4,300`, `LOD2 <= 1,200`.
- Static workshop/industrial machinery (`static_industrial`): `LOD0 <= 3,200` tris (`1` draw call), `LOD1 <= 1,450`, `LOD2 <= 520`.

## 5. Multi-LOD Rules
- `LOD1` simplifies perforated grilles, hydraulic hoses, and bolt flanges while preserving cab glazing, wheel fenders, exhaust stack, and linkage arms.
- `LOD2` retains main chassis, hood, cab glass, fenders, and headlamps/taillamps.

## 6. FBX Export Preset
- Drivable machinery: `export_fbx.py --preset fleet`.
- Static industrial machinery: `export_fbx.py --preset worldkit`.

## 7. Blender Studio & Technical QA
- Run `studio_qa_render.py` and `asset_qa.py --category machinery`.

## 8. Unity Verification
- Validate wheel/axle alignment, hitch/lift colliders, `AssetImportValidator` sub-mesh triangle & draw-call counts, and farm/workshop Day & Night camera views.
