---
name: gridroam-blender-vehicles
description: Drivable cars, commercial vans, motorcycles, bicycles, and marine vessels workflow for GRIDROAM using the fleet FBX preset and Coachwork.shader 4D vertex-attribute pipeline.
---

# GRIDROAM Automotive, Two-Wheeler & Marine Vehicle Skill

## 1. Exact Chassis & Wheel-Hub Metric Contract
- Author in Unity vehicle local coordinates mapped via `u2b(x, y, z) -> (-x, -z, y)` (`+X` right, `+Y` up from ground `0.0`, `+Z` nose forward).
- Match `Chassis.Of(CoachStyle)` in `CoachMesh.Cars.cs` to the millimeter (e.g., `Coach_Classic`: `L = 4.42 m`, `W = 1.88 m`, `H = 1.46 m`, `belt = 0.94 m`, `backAxle = -1.32 m`, `frontAxle = +1.38 m`, `track = 0.84 m`, `wheel radius = 0.34 m`).

## 2. Gameplay-Camera Automotive Surfacing & Shut-Lines
- Continuous lofted/subdivision sheet-metal flanks with S-section door belly, crisp shoulder bone crease, rolled `3 cm` wheel-arch lips, and concentric fender blisters.
- Gameplay-camera readability (`6–8 m`, `58°` FOV) requires real `DeepWell` recessed door/hood/trunk panel shut-lines, complete chrome or satin-black Daylight-Opening (`DLO`) window surrounds + quarter-vent mullions, lower front chin valance/intake architecture, body-side rub moldings, and 3D visible cabin interior (`seats`, `dashboard`, `steering wheel`, `DashGlow`).
- Spend triangles on sheet-metal silhouette and panel framing — avoid wasting >55% of the budget on tiny sub-pixel cylinder segments.

## 3. Coachwork PBR Finish Slots & Vertex AO
- Merge evaluated geometry per `(Group, LOD, Finish)` into `<Group>_L<0|1|2>_<Finish>` (`Body`, plus optional `Aero1`, `Aero2` tuning kits; `Shell`, `Fork`, `Crank`, `Wheel_F`, `Wheel_R` on two-wheelers).
- Valid `Coachwork.shader` finishes: `Paint` (clearcoat `metal=1, gloss=1`), `Glass`, `Head`, `Tail`, `Reverse`, `Rim`, `Trim` (carries per-vertex linear RGB in `Col.rgb`, ray-cast AO with proxy tire blockers in `Col.a`, `(metal, gloss)` in `UV0`, and `(emit, carbon)` in `UV1`), `Red`, `Blue`.

## 4. Scene-Derived Mobile Budgets
- Hero drivable car body (`vehicles/hero`, excluding instanced wheels): `Body_L0 <= 11,500` tris (`<= 7` finish draw calls, `0 KB` exclusive texture VRAM), `Body_L1 <= 5,200`, `Body_L2 <= 1,400`.
- Two-wheelers (`two_wheeler`): `L0 <= 6,800`, `L1 <= 3,100`, `L2 <= 950`.

## 5. Multi-LOD Rules
- Strict monotonic triangle reduction (`L0 > L1 > L2`) across every vehicle (`FleetTests.Verify` requirement).
- `L1` retains cabin interior silhouette, headlamps/taillamps/reverse slots, mirrors, and bumpers at reduced ring segments.
- `L2` drops interior cabin and fine hardware while keeping painted unibody, glass greenhouse, headlamps, taillamps, and lower trim tray.

## 6. FBX Export Preset
- Use `export_fbx.py --preset fleet` (`axis_forward='-Z'`, `axis_up='Y'`, `bake_space_transform=False`, `colors_type='LINEAR'`).

## 7. Blender Studio & Technical QA
- Run `studio_qa_render.py --front-axis -Y` and `asset_qa.py --category vehicles --subtier hero --preset fleet --allow-clearance`.

## 8. Unity Verification
- Run `AssetImportValidator`, NUnit `FleetTests` (`4/4` tests), `FleetDriveCheck`, and Day (`14:00`) / Night (`22:00` headlamps + taillamps) street gameplay camera comparison.
