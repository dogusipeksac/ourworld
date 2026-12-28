---
name: gridroam-blender-props
description: Interactive street furniture, kiosks, vending machines, shop equipment, and everyday props workflow for GRIDROAM using single-material WK_Shared 3-LOD meshes.
---

# GRIDROAM Interactive Street Props & Everyday Objects Skill

## 1. Ergonomic Human Scale & Origin
- Ground-standing street props use bottom-center pivot `(0, 0, 0)` with front facing `+Y` and `+Z` up in Blender.
- Match existing Unity interaction `BoxCollider` envelopes (e.g., street vending kiosk `1.00 × 0.80 × 1.98 m` inside `1.02 × 0.82 × 1.98 m` collider; keypad/NFC reader at `1.05–1.45 m` hand height; pickup bay at `0.28–0.45 m`).

## 2. Gameplay-Camera Silhouette & Construction Logic
- Every prop must show: (a) ground contact base/feet/plinth, (b) structural outer housing with chamfered edges (`6–14 mm`), (c) recessed functional zone (`10–16 cm` showcase cavity, chute, or seat slats), and (d) weather hood / mounting flange.
- Never ship multi-material stacked primitive boxes.

## 3. Unified PBR Surface & Night Emissive Hierarchy (`WK_Shared`)
- Collapse all prop parts into **1 shared `WK_Shared` material (`1` draw call, `0 KB` exclusive VRAM)** — eliminating legacy 6–10 material prop draw-call spikes.
- Combine anodized dark-anthracite `PMETAL (#262A2F)`, brushed stainless `METAL (#BCC2C7)`, recessed `WINDOW`/`SHOP` glazing, and cool-neutral `4200K` `EMIT (#E4F0FA)` showcase backlighting so interactive street kiosks read immediately at `22:00` without overpowering warm `3000K` shopfronts.

## 4. Scene-Derived Mobile Budgets
- Interactive street kiosk / ATM / fuel pump (`interactive_street`): `LOD0 <= 1,500` tris, `LOD1 <= 700`, `LOD2 <= 260`, `1` material (`1` draw call).
- Street furniture (`street_furniture`): `LOD0 <= 650` tris, `LOD1 <= 300`, `LOD2 <= 120`, `1` material.
- Small decor (`small_decor`): `LOD0 <= 260` tris, `LOD1 <= 120`, `LOD2 <= 50`, `1` material.

## 5. Multi-LOD Rules
- Export `<PropName>_LOD0`, `<PropName>_LOD1`, `<PropName>_LOD2`.
- `LOD0`: full 3D stocked items (cans/bottles), recessed keypad/NFC bezel, hinged delivery flap, side vents, leveling feet.
- `LOD1`: simplified 6-sided product rows, merged bezel, preserved recessed lit cavity & weather hood.
- `LOD2`: outer chamfered cabinet + canopy silhouette + recessed lit display plane (`shadowCastingMode = Off` automatically via `WorldKitPostprocessor`).

## 6. FBX Export Preset
- Use `export_fbx.py --preset worldkit`.

## 7. Blender Studio & Technical QA
- Run `studio_qa_render.py --front-axis +Y` and `asset_qa.py --category props --subtier interactive_street --preset worldkit`.

## 8. Unity Verification
- Verify `WorldKitSceneSwap` replacement preserves host `BoxCollider` and `InteractableTrigger` prompt radius, validate `1` draw call in `AssetImportValidator`, and inspect Day/Night gameplay camera readability next to neighboring architecture.
