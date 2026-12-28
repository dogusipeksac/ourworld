---
name: gridroam-blender-pipeline-common
description: Shared 8-stage Blender 5.3 to Unity 6 URP mobile production, art-direction, FBX preset, and dual-engine QA contract required by all six GRIDROAM asset specialist skills.
---

# GRIDROAM Common Blender-to-Unity Production Contract

Every specialist skill (`vehicles`, `characters`, `animals`, `environment`, `machinery`, `props`) inherits this 8-stage contract alongside `Tools/BlenderPipeline/ART_DIRECTION_STANDARD.md` and `Tools/BlenderPipeline/config/pipeline.json`.

## 1. Real-World Metric Scale & Gameplay-Camera Framing
- Scene units: `METRIC`, `scale_length = 1.0` (`1.0 m = 1.0 Unity unit`), human reference `1.75 m` (`1.62 m` eye height).
- Primary success target is **GRIDROAM's third-person gameplay camera** (`58°` base FOV, `14°–16°` pitch, `4.6–7.4 m` follow distance) at both **Day (`14:00`)** and **Night (`22:00`)** — never close-up studio framing alone.

## 2. Silhouette & Structural Massing (`70 / 20 / 10` Rule)
- **70% Primary Mass:** Unmistakable outer contour and real-world proportions.
- **20% Secondary Breaks (`>= 4–12 cm`):** True geometric recesses (windows, storefronts, wheel arches, overhangs, awnings) that catch directional sun shadows.
- **10% Tertiary Focal Details (`1.5–4 cm`):** Single-segment structural chamfers, Weighted Normals, door handles, payment bezels, lamp lenses, and recessed shut-lines.

## 3. Unified PBR Surface Response & Palette (`75 / 18 / 7`)
- Enforce distinct roughness bands: matte mineral (`smoothness 0.16–0.28`), fabric (`0.12–0.18`), anodized satin metal (`0.46–0.56`), brushed steel (`0.58–0.70`), clearcoat automotive paint (`0.88–0.94`), glazing (`0.92–0.96`).
- Palette: `75%` low-chroma warm neutrals (`#23252A..#EFEEEA`, no pure `#000`/`#FFF`), `18%` natural structural secondaries, `7%` focal accent + `BVHTree` ray-cast vertex AO (`0.26–1.00`).

## 4. Non-Destructive Staging & Scene Preservation
- Never overwrite open user `.blend` scenes, never touch `blender_mcp.py`, and never overwrite live `Assets/GRIDROAM/` game assets without explicit promotion approval.
- Save editable sources in `Art/_WIP/<Category>/<asset_id>/<asset_id>.blend` and FBX deliverables in `Art/_Exports/<Category>/<TargetName>.fbx`.

## 5. Preset-Verified FBX Export (`export_fbx.py`)
- Always select the category's verified preset from `config/pipeline.json`: `worldkit`, `fleet`, `standard_urp_static`, or `rigged_skeletal`.
- Never enable `bake_space_transform=True` on armatures or `u2b`-mapped `fleet` hierarchies.

## 6. Multi-LOD & Simplified Collision Contract
- Produce 3 strict monotonic LODs (`LOD0 > LOD1 > LOD2`, with `LOD1` cutting `35–60%` and `LOD2` cutting `75–88%` while keeping outer AABB drift `<= 6%`).
- Keep physics colliders decoupled from render meshes (compound `BoxCollider`s, `WK_Colliders.json`, or convex `UCX_*` proxies).

## 7. Automated Blender Studio + Technical QA Gate
- Run `studio_qa_render.py` (`qa_clay_ortho.png` + `qa_pbr_gameplay.png`) and inspect all 8 tiles visually; re-sculpt if gameplay-camera tile (`58°` FOV) lacks depth or material separation.
- Run `asset_qa.py` scoped to the asset collection (`status == "PASSED"`, `0` errors).

## 8. Isolated Unity URP Import, Day/Night & Interaction Gate
- Stage in `~/GridroamArtTest`, run `AssetImportValidator.RunCli` (counting triangles across all `0 .. subMeshCount - 1` sub-meshes, checking unit normals, SRP Batcher compatibility, and ASTC VRAM), verify Day (`14:00`) & Night (`22:00`) gameplay camera Before/After, and test live triggers/colliders/driving.
