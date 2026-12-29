# GRIDROAM — Visual Quality Assurance Report (FAZ 11)

**Date:** 2026-12-29  
**Verification Method:** Real rendered Unity `6000.4.4f1` PlayMode sweeps in isolated `~/GridroamArtTest` (NO `-nographics` for visual checks) + direct visual inspection of every captured JPEG frame + automated EditMode test suite (`31/31 PASS`).

---

## 1. Visual Inspection Matrix (Directly Verified Frames)

| Region / Condition | BEFORE Capture | AFTER Capture | Verified Quality Outcome |
| --- | --- | --- | --- |
| **Selman Sokağı — Day High (14:00)** | `realism_before_day_high/01_selman_east.jpg` | `realism_after_day_high/01_selman_east.jpg` | **PASS** — ACES Filmic depth, micro-aggregate asphalt relief, parallax apartment windows, crisp shadow contrast without crushed blacks. |
| **Selman Sokağı — Sunset High (18:45)** | `realism_before_sunset_high/01_selman_east.jpg` | `realism_after_sunset_high/01_selman_east.jpg` | **PASS** — Warm golden-hour specular roll-off on asphalt & brick facades, natural sky horizon balance. |
| **Selman Sokağı — Night High (22:30)** | `realism_before_night_high/01_selman_east.jpg` | `realism_after_night_high/01_selman_east.jpg` | **PASS** — Readable atmospheric night illumination, warm parallax interior window depth, clean road pools under lamps. |
| **Çınarlı Oto Galeri — Night High (22:30)** | `realism_before_night_high/13_dealership.jpg` | `realism_after_night_high/13_dealership.jpg` | **PASS** — Eliminated hardcoded blue daytime reflection on vehicle hoods/roofs at night (`Coachwork.shader` fix). |
| **Selman Bakkal — Day High** | `realism_before_day_high/74_bakkal.jpg` | `realism_after_props_v2/74_bakkal.jpg` | **PASS** — Recessed parallax shop glass shelves, crisp awning/brick shading, glossy metallic taxi clearcoat in foreground. |
| **Aydos Farm Yard — Day High** | `realism_before_day_high/40_farm_house.jpg` | `realism_after_props_v2/40_farm_house.jpg` | **PASS** — Eliminated untextured solid beige/brown yard slabs; replaced with world-projected PBR cobblestone courtyard & sunlit dirt tracks. |
| **Kuzey Plaza Mall — Day High** | `realism_before_day_high/14_mall.jpg` | `realism_after_day_high/14_mall.jpg` | **PASS** — Deep textured asphalt lot, time-of-day reflective curtain-wall glass (`AtlasExterior.shader`), crisp VIP Vale booth. |
| **Üsküdar / Bosphorus — Day High** | `realism_before_day_high/29_uskudar.jpg`, `61_bridge.jpg` | `realism_after_day_high/29_uskudar.jpg`, `61_bridge.jpg` | **PASS** — Close-up plaster micro-roughness, plinth moisture darkening, parallax windows, crisp Bosphorus water & bridge. |
| **Selman Sokağı — Rain (`SummerShower`)** | *(new condition)* | `realism_after_rain_v3/01_selman_east.jpg`, `13_dealership.jpg` | **PASS** — Reflective wet asphalt puddles, darkened porous sidewalks/plaster, glossy wet foliage & vehicles. |
| **Intersection & Street Props — Day High** | *(spot check)* | `realism_after_props_v2/16_gas_station.jpg` | **PASS** — Crisp zebra crosswalks, traffic signals, galvanized steel bins, AC units, parallax building facades. |
| **Low Tier Mobile — Day Low (14:00)** | `realism_before_day_low/01_selman_east.jpg`, `13_dealership.jpg` | `realism_after_day_low_v2/01_selman_east.jpg`, `13_dealership.jpg` | **PASS** — **0 pink shaders** (fixed after catching `URP/Lit` LOD issue in v1), -35 to -44 MB texture residency, faster render times. |

---

## 2. Defects Caught & Fixed During Visual QA

1. **Defect #1 (Critical — Caught on `realism_after_day_low` v1):** `Shader.globalMaximumLOD = 150` forced Unity's built-in `Universal Render Pipeline/Lit` (which only defines `LOD 300`) to fall back to magenta pink error shader on Low tier.
   - **Fix:** Switched to per-shader `shader.maximumLOD` strictly on the 6 multi-LOD `GRIDROAM/*` shaders while keeping `Shader.globalMaximumLOD = int.MaxValue`. Verified **0 pink pixels** in `realism_after_day_low_v2`.
2. **Defect #2 (High — Caught on `realism_after_day_high/74_bakkal.jpg`):** Renaming Blender sub-mesh names in `Istanbul_WaterJug.fbx` broke pre-baked scene FileID references in `GRIDROAM_GarageHarbor_Test.unity`.
   - **Fix:** Re-exported `Istanbul_WaterJug.fbx`, `Istanbul_ATM.fbx`, and `Gas_FuelPump.fbx` preserving exact original Blender object & mesh data-block names (`Cylinder..Cylinder.005`, `Cube..Cube.009`, `Pump_Plinth_Mesh`), while exporting standalone 3-LOD variants under `Assets/GRIDROAM/Art/Models/Blender/LODs/`. Verified live Damacana rendering in `damacana_closeup.jpg` + `RealismOverhaulTests`.
3. **Defect #3 (Medium — Caught on `realism_after_day_high/40_farm_house.jpg`):** Initial `AgroYard.cs` PBR cobblestone/dirt tints appeared slightly too dark/warm under ACES Filmic.
   - **Fix:** Tuned `gravel` to neutral stone `(0.88, 0.86, 0.82)` and `track` to sunlit earth `(0.78, 0.66, 0.51)`. Verified in `realism_after_props_v2/40_farm_house.jpg`.
4. **Defect #4 (Compile — Caught by `RealismOverhaulTests`):** `GRIDROAM/MobilePBR` URP 17 `Meta` pass used 3-argument `UnityMetaVertexPosition` and ShaderLab `HLSLINCLUDE` duplicated `CBUFFER` in secondary LOD SubShaders.
   - **Fix:** Updated to 5-argument URP 17 `UnityMetaVertexPosition` and removed duplicate declarations across all 5 multi-LOD shaders. Verified `31/31 EditMode PASS` with `0` shader errors.
5. **Defect #5 (Critical — Caught on Wave 2 Visual Inspection `03_selman_crossing.jpg` & `16_gas_station.jpg`):** Missing `bake_space_transform=True` in Blender FBX exporters caused pre-baked scene instances (`Istanbul_WaterJug`, `Istanbul_ATM`, `Gas_FuelPump`) and runtime `sharedMesh` road props (`Street_ManholeCover`, `Street_StormDrain`) to rotate 90° onto their side / stand vertically out of the road.
   - **Fix:** Enabled `bake_space_transform=True` in both `Tools/Blender/remodel_realism_props.py` and `Tools/Blender/remodel_realism_wave2.py`, re-exported all 12 models, added automated Y-up local mesh height assertions to `RealismOverhaulTests.cs`, and visually re-verified every prop standing upright & flush on asphalt in `wave2_yup_verified/` + `wave2_realism_verification_gallery.jpg`.

---

## 3. Wave 2 Full-Map & Low-Tier Water/Material Visual Verification

- **18-Region Full-Map Day High Sweep (`wave2_fullmap_day_high`):** Selman Sokağı, Crossing, Clock Square, Dealership, Mall, Gas Station, Garage/Service, Prison, Lake, Paşaköy Marina, Üsküdar, Galata, Sultanahmet, Aydos Farm, Bosphorus Bridge, Grand Mosque, Castle, Bakkal -> **`0` pink shaders, `0` game exceptions**.
- **6-Region Night High (`wave2_night_high`) & Low Tier (`wave2_day_low`):** Verified all **142 migrated `GRIDROAM/MobilePBR` materials** + all **4 Low-tier `LOD 100` water shaders** (`BosphorusSurface`, `LakeSurface`, `IslandOceanSurface`, `ClearPoolSurface`) + **Texture Streaming (`256 MB` mobile budget)** -> **`0` pink shaders**, Low-tier Editor texture residency dropped from `530 MB` to `324–344 MB` (`61_bridge` Low: `1.03 ms`, `65` SetPass; `29_uskudar` Low: `1.01 ms`, `73` SetPass).
- **Combined EditMode Suite:** **`31/31 PASS` (`0` failures)** including all 11 shader compilations, `streamingMipmapsActive`, >=120 migrated legacy materials on `GRIDROAM/MobilePBR`, Cycles-baked `RoadInfra` materials, and Y-up mesh height bounds across all remodeled FBXs.
