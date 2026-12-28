---
name: gridroam-blender-environment
description: Modular Istanbul buildings, walkable storefronts, landmarks, and foliage workflow for GRIDROAM using the worldkit FBX preset and single-material WK_Shared vertex-AO architecture.
---

# GRIDROAM Environment & Architectural Facade Skill

## 1. Real-World Architectural Scale
- Floor-to-floor height: `3.05–3.25 m` upper floors, `3.50–3.98 m` ground commercial storefronts.
- Cut-stone/concrete plinth (`subasman`): `0.42–0.50 m` high, `+6 cm` proud of wall plane.
- Doorways: `1.0–1.6 × 2.30–2.45 m` (`2.40–2.50 m` clear width on walkable shops); window reveals recessed **`16–22 cm`** into masonry.
- Blender orientation: `+Y` street front, `+X` right, `+Z` up, origin on ground (`Z = 0`).

## 2. Gameplay-Camera Silhouette & Construction Details
- Never build flat rectangular boxes: every facade requires plinths, corner pilasters/trim, deep window reveals with sills & mullions, overhanging parapet coping or pitched hipped eaves (`45–60 cm`), articulated storefront awnings (`95–125 cm` projection with folding arms & valance), and galvanized rain gutters + clamped downpipes.
- Preserve exact interior floor/wall/doorway openings when upgrading walkable buildings (`AddHollowRoomColliders` compatibility).

## 3. Shared PBR Material & Vertex-AO Encoding (`WK_Shared`)
- Single material per LOD (`WK_Shared`, `1` draw call, `0 KB` exclusive texture VRAM).
- Encode `Col` = `(sRGB albedo, ray-cast BVHTree AO)` and `UV1` = `(surface_class 0..15, tint_or_window_seed)`:
  - `PLASTER (1)`, `CONCRETE (2)`, `STONE (3)`, `BRICK (4)`, `TILE (5)`, `WOOD (6)`, `PMETAL (7)`, `METAL (8)`, `WINDOW (9)`, `EMIT (10)`, `FABRIC (11)`, `SHOP (14)`.
- Night readability: use `WINDOW`/`SHOP` classes and warm `2900K–3200K` `EMIT` header coves so storefronts glow naturally at `22:00`.

## 4. Scene-Derived Mobile Budgets
- Walkable hero storefront / house: `LOD0 <= 3,800` tris, `LOD1 <= 1,750`, `LOD2 <= 650`, `1` material (`1` draw call).
- Standard facade module: `LOD0 <= 2,800` tris, `LOD1 <= 1,300`, `LOD2 <= 480`, `1` material.

## 5. Multi-LOD Rules
- Export `<AssetName>_LOD0`, `<AssetName>_LOD1`, `<AssetName>_LOD2` in one FBX.
- `LOD1` removes awning arms, downpipe clamps, iron scrollwork finials, and inner mullions while preserving hollow room walls (or triggers `WorldKitPostprocessor` near-room retention) and exact outer bounds.
- `LOD2` collapses to main masonry mass, recessed dark window planes, roof/parapet silhouette, and awning wedge.

## 6. FBX Export Preset
- Use `export_fbx.py --preset worldkit` (`axis_forward='Z'`, `axis_up='Y'`, `bake_space_transform=True`, `colors_type='LINEAR'`).

## 7. Blender Studio & Technical QA
- Run `studio_qa_render.py --front-axis +Y` and `asset_qa.py --category environment --subtier walkable_hero_building --preset worldkit`.

## 8. Unity Verification
- Validate via `AssetImportValidator`, `WorldKitSceneSwap.VerifyBounds`, walkable doorway entry, interior shop triggers, and `14:00` / `22:00` gameplay camera screenshots.
