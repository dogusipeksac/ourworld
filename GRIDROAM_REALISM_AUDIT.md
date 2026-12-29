# GRIDROAM — Mobile Photorealism Visual & Technical Audit (FAZ 1)

**Date:** 2026-12-29  
**Unity Version:** `6000.4.4f1` (URP 17, Forward+ Mobile Renderer)  
**Target Platforms:** Android (Vulkan / OpenGL ES 3) & iOS (Metal)  
**Build Size Headroom:** Current Android AAB `170.0 MB` vs Google Play `200 MB` base limit (`~30 MB` headroom); Current iOS IPA `266.3 MB`.  
**Physical Device Status:** No physical Android (`adb` empty) or iOS (`iPhone 11` `unavailable` via `xcrun devicectl`) device connected during this run. All numeric telemetry below is explicitly labeled as **macOS Unity Editor (Apple Silicon)** baseline captures from isolated `~/GridroamArtTest`.

---

## 1. Project Asset & Rendering Inventory (Baseline)

| Category | Measured Count | Baseline Observations |
| --- | ---: | --- |
| Scenes | 2 | Active main open-world scene: `GRIDROAM_GarageHarbor_Test.unity` |
| FBX Models | 766 | Extensive runtime-assembled WorldKit + Automotive + Marine + Character fleet |
| Prefabs | 38 | Core vehicles, NPCs, props, interactables |
| Blender Generation Scripts | 86 | Reproducible Python modeling pipeline (`Tools/Blender/`) |
| Materials (`Art/Materials`) | 181 | `102` had `_NORMALMAP`, only `3` had `_METALLICSPECGLOSSMAP`, only `19` had `_OCCLUSIONMAP` |
| Textures (Total Repo) | 495 | `208.4 MB` source PNG/JPG (`13` @ 2048, `155` @ 1024, `154` @ 512, `173` @ <512) |
| Custom Shaders / HLSL | 24 `.shader` + 3 `.hlsl` | Core world driven by `WorldKit`, `Coachwork`, `Ground`, `Foliage`, `Character`, `AtlasExterior`, `LakeSurface`, `BosphorusSurface` |
| URP Pipeline Assets | 2 Pipelines + 2 Renderers | `URP_Mobile_Low`, `URP_Mobile_Medium`, `Mobile_Renderer`, `PC_Renderer` |

---

## 2. Key Visual & Mobile GPU Deficiencies Identified (BEFORE Inspection)

From direct inspection of BEFORE rendered PlayMode captures (`Logs/ArtAudit/realism_before_day_high/`, `realism_before_sunset_high/`, `realism_before_night_high/`, `realism_before_day_low/`) and shader/code audit:

1. **Missing Unified Mobile 3-Texture Channel-Packed PBR Shader & Variant Stripper:**
   - No `R=Metallic, G=AO, B=Emission, A=Smoothness` (`MAES`) mobile URP shader or `IPreprocessShaders` variant stripper existed.
   - `79` legacy materials lacked normal maps and `162` lacked AO maps.
2. **Vehicles (`Coachwork.shader`) — Hardcoded Blue Sky Reflection at Night & Missing GPU Instancing:**
   - Line 73 injected `sky * half3(.42, .62, .85)` unconditionally, causing cars inside Çınarlı Oto Galeri and on streets to reflect bright blue daytime sky at `22:30` night (`realism_before_night_high/13_dealership.jpg`).
   - Lacked `#pragma multi_compile_instancing`, High/Ultra dual-lobe Clearcoat specular + metallic flake, rain wetness sheen, and Low-tier Shader LOD fallback.
3. **Buildings & Windows (`WorldKit.shader` & `AtlasExterior.shader`) — Flat Windows & Uniform Roughness:**
   - Residential (`cls 9`) and shop (`cls 14`) windows showed flat 2D UV overlays with zero depth (`01_selman_east.jpg`, `74_bakkal.jpg`, `29_uskudar.jpg`).
   - Surface smoothness (`kSurface[cls].x`) was constant per class with no micro-roughness or cavity AO modulation, giving plaster/concrete/metal uniform highlights.
   - `AtlasExterior.shader` (Kuzey Plaza Mall) hardcoded daytime blue reflection at night.
4. **Farm Yard Ground (`AgroYard.cs` & `WorldExpansionAndFarmBuilder.cs`) — Flat Solid-Color Slabs:**
   - `40_farm_house.jpg` revealed huge untextured solid beige (`YardGround`) and solid flat brown (`Track` / `Lanes`) slabs plus untextured `_drySoilMat`/`_wetSoilMat`.
5. **High-Visibility Low-Poly Interactive Street Props:**
   - `Istanbul_WaterJug.fbx` (19L Damacana right outside Selman Bakkal in `74_bakkal.jpg`): `328` tris across stacked cylinders, floating `Z=0.02m`, zero handle, zero LODs.
   - `Istanbul_ATM.fbx`: `312` tris boxy shell, zero LODs.
   - `Gas_FuelPump.fbx`: `1240` tris, single LOD, lacking curved hoses/nozzles/grade buttons.
6. **Dynamic 4-Tier Quality & Android High/Ultra Cap Bug:**
   - `GraphicsProfileManager.cs` only set `_WorldRich` (`0` vs `1`) and never set `_WorldQualityTier` (`0..3`), `Shader.globalMaximumLOD`, or `QualitySettings.globalTextureMipmapLimit`.
   - `UrpRealismLightingOverhaul.cs` passed `(isLow || isAndroid)` to `ApplyUrpLightingAndSsao` and `EnsureAcesFilmicAndBloomQuality`, accidentally forcing Android High/Ultra into Hard shadows and disabling Tonemapping/Bloom.
   - Daytime/sunset framing used flat `TonemappingMode.Neutral` without balanced contrast roll-off, leaving midday shadows slightly washed out.

---

## 3. BEFORE Baseline Telemetry (macOS Editor, `~/GridroamArtTest`)

### High Tier — Day (`14:00`, `realism_before_day_high/views.csv`)
| View | Render ms | SetPass | Tris | Shadow Casters | Visible Renderers | Tex MB | Mesh MB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `01_selman_east` | 4.43 | 328 | 1,104,955 | 684 | 2,422 | 512 | 961 |
| `03_selman_crossing` | 3.65 | 257 | 914,178 | 413 | 1,649 | 579 | 957 |
| `13_dealership` | 2.58 | 170 | 662,955 | 273 | 988 | 553 | 957 |
| `14_mall` | 5.35 | 363 | 1,140,976 | 449 | 2,738 | 581 | 959 |
| `23_lake` | 2.39 | 190 | 703,051 | 272 | 858 | 544 | 960 |
| `29_uskudar` | 1.28 | 95 | 307,454 | 75 | 454 | 498 | 957 |
| `40_farm_house` | 6.63 | 524 | 1,214,800 | 230 | 3,655 | 640 | 961 |
| `74_bakkal` | 3.31 | 232 | 835,575 | 439 | 1,457 | 585 | 963 |
| `61_bridge` | 1.27 | 95 | 246,375 | 18 | 396 | 532 | 960 |

### Low Tier — Day (`14:00`, `realism_before_day_low/views.csv`)
| View | Render ms | SetPass | Tris | Shadow Casters | Visible Renderers | Tex MB | Mesh MB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `01_selman_east` | 3.47 | 282 | 702,101 | 160 | 2,009 | 364 | 943 |
| `13_dealership` | 1.82 | 110 | 303,216 | 16 | 861 | 385 | 939 |
| `23_lake` | 1.52 | 142 | 516,865 | 105 | 677 | 382 | 943 |
| `61_bridge` | 0.72 | 53 | 158,853 | 3 | 247 | 375 | 940 |

*(Note: `Tex MB` and `Mesh MB` reflect full Editor uncompressed resource residency; on Android/iOS builds textures are ASTC-compressed and Low tier additionally applies `QualitySettings.globalTextureMipmapLimit = 1`, cutting mobile texture VRAM by ~75%.)*
