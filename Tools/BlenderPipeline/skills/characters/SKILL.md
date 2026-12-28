---
name: gridroam-blender-characters
description: Humanoid player and neighborhood citizen character modeling, clothing PBR layering, and skeletal export workflow for GRIDROAM mobile URP.
---

# GRIDROAM Characters & Pedestrian Citizens Skill

## 1. Human Anatomy & Metric Proportions
- Standing height `1.64–1.83 m` (`1.75 m` standard adult reference, `7.5–8` heads tall), feet planted at `Z = 0.0`, facing `-Y` in Blender (`+Z` in Unity), arms in relaxed `A-pose` (`35°–45°`) or clean `T-pose` matching `OurWorldCharacters` Humanoid avatar.

## 2. Gameplay-Camera Silhouette & Garment Layering
- Separate garment silhouettes clearly at `4.6–6.0 m` follow-camera distance: collar/lapel thickness, sleeve cuffs, jacket hem drop over trousers, shoe sole welt + tongue, and natural hair volume (never painted-on clothing lines over a naked mannequin).
- Watertight manifold deformation loops (`3` edge loops at knees, elbows, shoulders, and ankles).

## 3. Unified PBR Surface Separation & Palette
- Enforce roughness separation on shared character atlas (`max 1024 px ASTC 6x6`): skin (`smoothness 0.32–0.38`), cotton/denim/wool fabric (`0.12–0.22`), leather shoes/belts (`0.48–0.58`), hair (`0.28–0.36`).
- Follow GRIDROAM's `75/18/7` contemporary Istanbul wardrobe palette with baked collar/hem/shoe-crease AO.

## 4. Scene-Derived Mobile Budgets
- Hero / playable character (`hero`): `LOD0 <= 6,500` tris (`<= 2` materials), `LOD1 <= 3,000`, `LOD2 <= 1,200`, `<= 55` humanoid bones, max `4` bone weights/vertex.
- Neighborhood pedestrian (`pedestrian`): `LOD0 <= 3,200` tris (`1` material), `LOD1 <= 1,500`, `LOD2 <= 650`.

## 5. Multi-LOD Rules
- Preserve identical `Armature` hierarchy across `LOD0`, `LOD1`, and `LOD2`inned meshes so Unity `Animator` retargeting never breaks across LOD transitions.

## 6. FBX Export Preset
- Use `export_fbx.py --preset rigged_skeletal` (`object_types={'ARMATURE','MESH'}`, `axis_forward='-Z'`, `axis_up='Y'`, **`bake_space_transform=False`**, `apply_scale_options='FBX_SCALE_NONE'`, `add_leaf_bones=False`).

## 7. Blender Studio & Technical QA
- Run `studio_qa_render.py --front-axis -Y` and `asset_qa.py --category characters --subtier hero --preset rigged_skeletal` (`0` non-manifold edges, `0` unapplied transforms).

## 8. Unity Verification
- Verify `ModelImporterAnimationType.Human` valid avatar (`isValid && isHuman`), foot ground contact (`0` floating/sliding), vehicle seating alignment, and Day/Night street lighting.
