---
name: gridroam-blender-animals
description: Rigged farm livestock, street cats/dogs, birds, and wildlife modeling and Generic skeletal export workflow for GRIDROAM mobile URP.
---

# GRIDROAM Animals & Wildlife Skill

## 1. Species-Accurate Metric Scale
- Ground contact paws/hooves at `Z = 0.0`, head facing `-Y` in Blender (`+Z` in Unity):
  - Street cat: `L = 0.46 m, H = 0.28 m`; dog: `L = 0.85 m, H = 0.58 m`; sheep/goat: `L = 1.25 m, H = 0.82 m`; dairy cow (`OW_Cow`): `L = 2.25 m, H = 1.42 m`; horse: `L = 2.40 m, H = 1.58 m`.

## 2. Gameplay-Camera Silhouette & Anatomical Volume
- Read species immediately from `8–18 m` via distinct skull/muzzle profile, ear carriage, neck-to-withers arch, ribcage-to-flank taper, hock/fetlock joint breaks, and tail volume.
- Clean quad-dominant watertight manifold loops around shoulder, hip, knee, hock, neck base, and jaw.

## 3. Fur, Hide & Hoof PBR Response
- Single `1024 px` (livestock) or `512 px` (small pets/birds) ASTC texture (`1` material, `1` draw call).
- Separate matte coat/wool (`smoothness 0.14–0.24`) from moist nose/eyes (`0.78–0.90`) and keratin hooves/horns (`0.38–0.48`), with soft ventral belly/leg-pit AO gradient.

## 4. Scene-Derived Mobile Budgets
- Livestock (`livestock`): `LOD0 <= 4,500` tris (`1` material), `LOD1 <= 2,100`, `LOD2 <= 850`, `<= 36` deform bones.
- Small pets & birds (`small_pet`): `LOD0 <= 2,000` tris (`1` material), `LOD1 <= 950`, `LOD2 <= 400`, `<= 24` deform bones.

## 5. Multi-LOD Rules
- Keep shared `Armature` across `LOD0/1/2` (`SkinnedMeshRenderer` swap) or pair with Unity 6 `MeshLOD` (`OurWorldLifeModelImporter`).

## 6. FBX Export Preset
- Use `export_fbx.py --preset rigged_skeletal` (`bake_space_transform=False`, `apply_scale_options='FBX_SCALE_NONE'`, `add_leaf_bones=False`).

## 7. Blender Studio & Technical QA
- Run `studio_qa_render.py --front-axis -Y` and `asset_qa.py --category animals --subtier livestock --preset rigged_skeletal`.

## 8. Unity Verification
- Confirm `OurWorldLifeModelImporter` Generic rig & clip bindings (`Idle`, `Walk`, `Graze`/`Run`), hoof ground contact, and farm/street Day/Night shading.
