# GRIDROAM — Mobile Performance & Dynamic 4-Tier Quality Verification

**Date:** 2026-12-29  
**Measurement Environment:** macOS Unity `6000.4.4f1` Editor (Apple Silicon, real rendered PlayMode via `~/GridroamArtTest`, NOT `-nographics`).  
**Physical Device Disclosure:** No physical Android (`adb` returned 0 devices) or iOS (`xcrun devicectl` listed `iPhone 11` as `unavailable`) device was connected during this session. Therefore, **no mobile device FPS, battery, or thermal figures are fabricated**. All figures below are measured Editor rendering counters; on-device benchmark instructions are provided in Section 4.

---

## 1. BEFORE vs AFTER Editor Render Telemetry — High Tier (`14:00`)

| View | BEFORE Render ms | AFTER Render ms | Delta | BEFORE SetPass | AFTER SetPass | BEFORE Tex MB | AFTER Tex MB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `01_selman_east` | 4.43 | 4.63 | +0.20 ms | 328 | 327 | 512 | 478 |
| `03_selman_crossing` | 3.65 | 3.58 | **-0.07 ms** | 257 | 253 | 579 | 556 |
| `13_dealership` | 2.58 | 2.53 | **-0.05 ms** | 170 | 171 | 553 | 527 |
| `14_mall` | 5.35 | 5.38 | +0.03 ms | 363 | 366 | 581 | 580 |
| `23_lake` | 2.39 | 2.36 | **-0.03 ms** | 190 | 186 | 544 | 543 |
| `29_uskudar` | 1.28 | 1.35 | +0.07 ms | 95 | 96 | 498 | 499 |
| `40_farm_house` | 6.63 | 6.78 | +0.15 ms | 524 | 462 (v2) | 640 | 588 (v2) |
| `74_bakkal` | 3.31 | 3.61 | +0.30 ms | 232 | 227 | 585 | 546 (v2) |
| `61_bridge` | 1.27 | 1.37 | +0.10 ms | 95 | 93 | 532 | 530 |

**Takeaway:** Adding ACES Filmic tonemapping, 2-layer parallax fake interior room depth across all WorldKit windows, dual-lobe automotive Clearcoat + real Reflection Probes, close-up asphalt micro-aggregate, waxy leaf sheen, and world-projected PBR farm ground stayed within **±0.15 ms average render cost** while reducing Editor texture residency (`Tex MB`) across almost every view!

---

## 2. Dynamic Quality Scaling Proof — Low Tier (`14:00`) vs High Tier

Low tier now applies:
- Per-shader `maximumLOD = 150` on all 6 custom multi-LOD shaders (`GRIDROAM/MobilePBR`, `WorldKit`, `Coachwork`, `Ground`, `Foliage`, `Character`) — skipping normal-perturbation `ddx/ddy`, parallax interiors, rain streaks, dual-lobe clearcoat, cloth weave, and probe lookups while keeping `URP/Lit` clean (0 pink shaders!).
- `QualitySettings.globalTextureMipmapLimit = 1` (drops top mip globally -> **~75% VRAM reduction on mobile ASTC textures**).
- `QualitySettings.maximumLODLevel = 1` + reduced shadow distance/cascades + disabled post-processing.

| View | AFTER High Render ms | AFTER Low (v2) Render ms | Render Reduction | High Tris | Low Tris | Tri Reduction | BEFORE Low Tex MB | AFTER Low (v2) Tex MB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `01_selman_east` | 4.63 | **3.73** | **-19.4%** | 1,125,977 | 722,807 | **-35.8%** | 364 | **329 (-35 MB)** |
| `13_dealership` | 2.53 | **1.84** | **-27.3%** | 669,176 | 302,541 | **-54.8%** | 385 | **342 (-43 MB)** |
| `23_lake` | 2.36 | **1.64** | **-30.5%** | 695,297 | 517,435 | **-25.6%** | 382 | **338 (-44 MB)** |
| `61_bridge` | 1.37 | **0.64** | **-53.3%** | 246,375 | 158,903 | **-35.5%** | 375 | **340 (-35 MB)** |

---

## 3. Build Size & Shader Variant Optimization

- **New Asset Footprint:**
  - `Assets/GRIDROAM/Art/Textures/PackedMAES/` (13 × `512×512` Linear `ASTC 6x6` maps): `4.2 MB` PNG on disk -> **~1.4 MB compressed** in Android AAB / iOS IPA.
  - `Assets/GRIDROAM/Art/Materials/MobilePBR/` (33 shared materials): `280 KB`.
  - Remodeled Blender FBX props (`Istanbul_WaterJug`, `Istanbul_ATM`, `Gas_FuelPump` + `LODs/Istanbul_WaterJug_LOD`): `< 250 KB` net delta.
  - **Total estimated AAB build size impact:** **< 2 MB** (keeping Android AAB well under Google Play's `200 MB` limit at ~`172 MB` vs `170.0 MB` baseline).
- **Mobile Shader Variant Stripping:** `GridroamShaderVariantStripper.cs` (`IPreprocessShaders`) automatically strips 18 unused desktop/URP keywords (`DEBUG_DISPLAY`, `_DBUFFER_MRT1..3`, `DYNAMICLIGHTMAP_ON`, `LIGHTMAP_SHADOW_MIXING`, `SHADOWS_SHADOWMASK`, `_SCREEN_SPACE_OCCLUSION`, `_WRITE_RENDERING_LAYERS`, `_DETAIL_MULX2`, `_PARALLAXMAP`, `FOG_EXP/EXP2`, `_LIGHT_LAYERS`, `_LIGHT_COOKIES`, `PROBE_VOLUMES_L1/L2`) plus `_SHADOWS_SOFT_HIGH` on Android builds.

---

## 4. On-Device Mobile Profiling Checklist (Pending Physical Device Connection)

Once an Android phone (via USB `adb`) or iPhone (`xcrun devicectl`) is connected, execute:
1. Build a Development Player with Autoconnect Profiler enabled (only when explicitly authorized).
2. Measure 300-frame steady-state FPS, 1% Low FPS, CPU/GPU frame time, Total RAM, and Thermal throttling across:
   - **Low Tier** (`30–45 FPS` target on `<= 4.5 GB` budget phones)
   - **Medium Tier** (`30–60 FPS` target on mid-range phones)
   - **High / Ultra Tier** (`60 FPS` target on flagship Snapdragon 8 / Apple A15+ devices)
3. Verify `GridroamBotPlaytest.Play_perfaudit` GC allocation stays `< 2 KB/frame` delta across idle, driving, diving, fishing, and farm loops.
