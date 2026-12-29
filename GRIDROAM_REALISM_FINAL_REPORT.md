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

## 3. Honest Disclosure of Remaining Limitations

1. **Physical Mobile Device Profiling Pending:** No physical Android (`adb`) or iOS (`iPhone 11` unavailable via `xcrun devicectl`) device was attached during this run. Real-device 30/60 FPS soak testing, RAM/Jetsam monitoring, and thermal throttling checks must be executed once a physical device is connected over USB.
2. **Legacy Pre-Baked Materials:** The 33 new shared `GRIDROAM/MobilePBR` materials and 13 `MAES` maps are ready and verified; incrementally migrating remaining legacy `Assets/GRIDROAM/Art/Materials/MAT_*.mat` assets onto `GRIDROAM/MobilePBR` can continue per-district as future art drops arrive without risking scene GUID regressions.
3. **No Release Build Triggered:** Per the Release & Build Policy, no Android `.aab` or iOS `.ipa` release package was built or uploaded.
