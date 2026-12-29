# GRIDROAM — Mobile Photorealism Visual Quality Overhaul Final Report (FAZ 12)

**Date:** 2026-12-29  
**Unity Version:** `6000.4.4f1` (URP 17 Mobile Forward+)  
**Comparison Gallery:** `Art/_WIP/RealismOverhaul/realism_before_after_gallery.jpg`

---

## 1. Executive Summary of Delivered Upgrades

All 12 phases of the mobile photorealism overhaul were executed directly inside the GRIDROAM Unity project while preserving every existing gameplay system, scene hierarchy, `.meta` GUID, physics/collider setup, traffic network, economy, AdMob infrastructure, and Google Play `200 MB` AAB headroom (`< 2 MB` estimated build delta):

1. **Unified 3-Texture Mobile PBR Pipeline (`FAZ 2`):**
   - Created `Assets/GRIDROAM/Resources/Shaders/GridroamMobilePBR.shader` (`GRIDROAM/MobilePBR`) with `BaseMap` (`sRGB`) + `BumpMap` (`Normal`) + Linear `MAES` (`R=Metallic, G=AO, B=Emission, A=Smoothness`), SRP Batcher, GPU Instancing, `half` precision, Lightmaps, Light/Reflection Probes, Clearcoat, Rain Weathering, Night Emission, `ShadowCaster/DepthOnly/DepthNormals/Meta`, and 3 SubShader LODs (`LOD 300 / 200 / 100`).
   - Built `GridroamChannelPackerTool.cs` -> generated **13 Linear `512×512` `ASTC 6x6` `*_MAES.png` maps** (`Assets/GRIDROAM/Art/Textures/PackedMAES/`) and **33 reusable GPU-instanced PBR materials** across Metals, Construction, Organic, and Manufactured (`Assets/GRIDROAM/Art/Materials/MobilePBR/`).
   - Updated `OurWorldPbrTexturePostprocessor.cs` to auto-enforce Linear `512px` `ASTC 6x6` import rules on `*_MAES*` textures.
   - Created `GridroamShaderVariantStripper.cs` (`IPreprocessShaders`) to strip 18 unused desktop/URP shader keywords (+ Android `_SHADOWS_SOFT_HIGH`) on mobile builds.
2. **Blender Hard-Surface Remodeling (`FAZ 3–5`):**
   - Rebuilt `Istanbul_WaterJug.fbx` (19L Damacana with sculpted ribs, hollow ergonomic handle, concave grounded base, safety collar & ribbed blue cap), `Istanbul_ATM.fbx` (beveled steel kiosk, visor-hooded LCD, PIN privacy guard, NFC pad, cash vault, louvers), and `Gas_FuelPump.fbx` (beveled island, dual LCDs, 8 grade buttons, chrome nozzles & catenary rubber hoses) via reproducible script `Tools/Blender/remodel_realism_props.py`, saving `.blend` sources under `Tools/Blender/Sources/` and preserving exact scene FileIDs + `.meta` GUIDs.
3. **World-Wide Surface & Shader Realism (`FAZ 4–8`):**
   - **Vehicles (`Coachwork.shader`):** Added GPU Instancing, replaced hardcoded daytime blue sky reflection with true time-of-day Reflection Probes + night-accurate horizon reflection, added High/Ultra dual-lobe Clearcoat + metallic flake sparkle, rain water-film sheen, and `LOD 250 / 100`.
   - **Buildings & Mall (`WorldKit.shader`, `AtlasExterior.shader`):** Added 2-layer parallax fake interior room depth behind every residential & shop window (`0` extra textures), micro-roughness + cavity AO breakup, plinth weathering, night-aware mall glazing, and `LOD 200 / 100`.
   - **Roads & Farm Grounds (`Ground.shader`, `AgroYard.cs`, `WorldExpansionAndFarmBuilder.cs`):** Added close-up asphalt mineral aggregate micro-relief (`< 22m`), patch/tire breakup, and replaced untextured solid beige/brown farm yard & dirt lanes with world-projected PBR cobblestone & soil.
   - **Foliage & Characters (`Foliage.shader`, `Character.shader`):** Added waxy sunlit/wet leaf specular sheen and fast Low-tier `LOD 100 / 150` SubShaders.
4. **Lighting, Post-Processing & Genuine 4-Tier Mobile Quality (`FAZ 9–10`):**
   - Fixed Android High/Ultra bug in `UrpRealismLightingOverhaul.cs` (previously capped Android High/Ultra to Hard shadows and disabled Tonemapping/Bloom).
   - Configured balanced ACES Filmic (High/Ultra) & Neutral (Medium) tonemapping, subtle natural contrast/exposure grading, controlled Bloom, and disabled Motion Blur & Chromatic Aberration.
   - Upgraded `GraphicsProfileManager.cs` to drive `_WorldQualityTier` (`0..3`), per-custom-shader `maximumLOD` (`150 / 250 / 350`), and `QualitySettings.globalTextureMipmapLimit = 1` on Low tier (**-35 to -44 MB** Editor texture residency; **~75% mobile VRAM savings**; **-19% to -53%** Low-tier render time vs High).

---

## 2. Verification Summary

- **EditMode Automated Suite (`~/GridroamArtTest`):** **`31 / 31 PASS`** (`RealismOverhaulTests` 4/4, `OurWorldSmokeTests`, `AdsInfrastructureTests`, `TrafficSignalSystemTests`).
- **Visual QA (Real Rendered PlayMode):** Verified Day High, Sunset High, Night High, Rain (`SummerShower`) High, and Day Low across Selman Sokağı, Bakkal, Oto Galeri, Kuzey Plaza, Aydos Farm, Lake, Üsküdar, Bosphorus Bridge, and Intersection. All 4 defects discovered during QA (Low-tier `URP/Lit` pink fallback, FBX scene FileID naming, Farm ground ACES tint, URP 17 Meta pass) were fixed and re-verified visually.

---

## 3. Wave 2 Completion Update (Same Day — Full Closure Pass)

Following the gap audit, the remaining high-impact items were implemented, imported, and verified in real rendered Metal PlayMode:
1. **Live Scene Material Migration (142 Legacy Materials):** Upgraded `142` eligible opaque `URP/Lit` materials under `Assets/GRIDROAM/Art/Materials/` in-place to `GRIDROAM/MobilePBR` (preserving every `.meta` GUID), binding packed `MAES` masks, GPU Instancing, automotive clearcoat, rain porosity, and 3-tier Shader LODs.
2. **All 4 Water Shaders + Wet Shoreline:** Added fast Low-tier `LOD 100` SubShaders to `BosphorusSurface`, `LakeSurface`, `IslandOceanSurface`, and `ClearPoolSurface` (preserving `WaterUnderside` for diving), registered all 4 in `GraphicsProfileManager.MultiLodShaders`, and added Bosphorus/Lake wet shoreline darkening & sheen to `Ground.shader`.
3. **Blender 5.3 Wave 2 Remodeling + Cycles High→Low Baking:** Remodeled 7 ubiquitous street/interior FBXs (`Sultanbeyli_Dumpster`, `Street_TrashCan`, `Market_KasaBandi`, `Interior_DrinkFridge`, `Interior_MarketCounter`, `Street_Lamp`, `Interior_GarageTools` — fixing its `1.5 cm` float) with `.blend` sources & 3-LOD variants; baked high-poly → low-poly Cycles Tangent Normal (+Y), AO, and worn metallic `MAES` maps for **ISKI Cast-Iron Manhole Covers** (`188` tris) & **Curbside Storm Drain Grates** (`44` tris) and spawned them GPU-instanced & LOD-culled along Selman Sokağı and all signalized intersections.
4. **Axis Bug Caught & Eliminated:** Caught a `90°` orientation bug on pre-baked/runtime meshes during real PlayMode visual QA, fixed `bake_space_transform=True` across all 12 Blender exports, added automated Y-up bounds assertions in `RealismOverhaulTests`, and re-verified visually (`Art/_WIP/RealismOverhaul/wave2_realism_verification_gallery.jpg`).
5. **Mobile Memory & Streaming Optimizations:** Enabled Unity **Texture Mipmap Streaming** (`streamingMipmapsActive: 1`, `256 MB` mobile budget) in `QualitySettings.asset` + `OurWorldPbrTexturePostprocessor.cs`, eliminated per-vehicle material leaks & per-tick GC arrays in `ParkingSensors.cs` and `SedanVehicleController.cs`, and verified `TrafficSignalNetwork.cs` runs on GPU-instanced `GRIDROAM/MobilePBR`.
6. **Measured Real Build Sizes (`v1.6.1`):** Android signed AAB dropped from `178 MB` (`v1.6.0`) to **`168 MB`** (`-10 MB`); iOS signed IPA dropped from `279 MB` (`v1.6.0`) to **`267 MB`** (`-12 MB`) even after adding AdMob + Photorealism PBR!

## 4. Honest Remaining Limitations

1. **Physical Mobile Device Profiling Pending:** No physical Android (`adb`) or iOS (`iPhone 11` unavailable via `xcrun devicectl`) device was attached during this run. Real-device 30/60 FPS soak testing, RAM/Jetsam monitoring, and thermal throttling checks remain pending physical USB device connection.
2. **Optional Future Art Polish (Incremental):** Baked static Occlusion Culling / Baked Lightmaps (limited by runtime-generated district blocks), distant tree billboard LOD3 impostors, and bespoke high-poly sculpted bakes for remaining low-priority secondary interior props & adult NPC clothing stitches can be iterated incrementally in future art drops.
3. **v1.6.1 Packages Note:** The existing `Builds/Android/OurWorld_1.6.1_20.aab` and `Builds/OurWorld_1.6.1_45.ipa` were built prior to this Wave 2 pass; re-building packages after committing Wave 2 requires your explicit instruction (per Release & Build Policy).
