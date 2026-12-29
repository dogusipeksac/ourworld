# GRIDROAM — Model, Shader & Environment Upgrade Tracker

**Last Updated:** 2026-12-29  
**Pipeline:** Blender `4.x` Python Hard-Surface Pipeline (`Tools/Blender/remodel_realism_props.py`) + Unity `6000.4.4f1` URP 17 Mobile PBR (`GRIDROAM/MobilePBR`)

---

## 1. Blender Remodeled 3D Assets (This Operation — GUID Preserved)

| Model Name | Asset Path | Baseline Quality | Remodeling Changes | Before Tris | After Tris (`LOD0 / LOD1 / LOD2`) | Material Slots | LOD Status | Verification |
| --- | --- | :---: | --- | ---: | :---: | :---: | :---: | :---: |
| **19L Damacana Su** | `Assets/GRIDROAM/Art/Models/Blender/Istanbul_WaterJug.fbx` | D (Floating cylinder stack, no handle) | Lathe-sculpted polycarbonate profile, 3 recessed grip ribs, concave grounded base (`Z=0`), ergonomic hollow side handle, safety neck collar, ribbed blue seal cap, Smart UV, smooth normals, `.blend` source saved | 328 | `1,822 / 1,062 / 660` | 2 (`Water`, `CobaltBlue`) | 3 LODs (Auto `LODGroup`) | EditMode PASS; PlayMode Visual QA Pending |
| **Istanbul Street ATM** | `Assets/GRIDROAM/Art/Models/Blender/Istanbul_ATM.fbx` | D (Boxy 312-tri shell) | Beveled steel canopy & privacy wings, recessed anti-glare LCD + visor hood, sloped stainless keypad + PIN privacy shield, NFC contactless pad, card/receipt bezels, recessed cash vault slot, 8 side soft-keys, ventilation louvers, grounded plinth, `.blend` source saved | 312 | `1,344 / 1,184 / 132` | 5 (`TrimDark`, `CobaltBlue`, `AccentTeal`, `LitScreen`, `Chrome`) | 3 LODs (Auto `LODGroup`) | EditMode PASS; PlayMode Visual QA Pending |
| **Multi-Grade Fuel Pump** | `Assets/GRIDROAM/Art/Models/Blender/Gas_FuelPump.fbx` | C (Single LOD, missing hoses/nozzles) | Beveled concrete bumper curb, stainless hydraulic cabinet, dual-sided backlit LCD price displays, 8 grade selector buttons, side nozzle holsters, sculpted chrome fuel nozzles, catenary curved rubber hoses, chrome corner bollards, `.blend` source saved | 1,240 | `1,536 / 1,312 / 120` | 7 (`Concrete`, `StoneTrim`, `TrimDark`, `AccentTeal`, `Chrome`, `LitScreen`, `WheelRubber`) | 3 LODs (Auto `LODGroup`) | EditMode PASS; PlayMode Visual QA Pending |

*(Note: Prior verified Blender overhaul fleet — `Car_Sedan`, `Car_SUV`, `Car_Pickup`, `Car_Hatchback`, `Car_DeliveryVan`, `Car_SportsCoupe`, `Coach_Van`, `Motorcycle_*`, `Bicycle_*`, `Marine_Gulet`, `Marine_Sailboat`, `Marine_Skiff`, `Marine_Trawler`, `Character_Child`, `Istanbul_ParkBench`, `Istanbul_BusShelter`, `Istanbul_BosphorusBridgeTower`, and all `WorldKit` architectural kits — preserved intact with GUID continuity.)*

---

## 2. World-Wide Shader & Environment Category Upgrades

| Category | Target Systems / Shaders | Upgrade Summary | Mobile Optimization |
| --- | --- | --- | --- |
| **Unified PBR Library** | `GridroamMobilePBR.shader`, `GridroamChannelPackerTool.cs`, `PackedMAES/` (13 maps), `Materials/MobilePBR/` (33 mats) | 3-texture `MAES` (`R=Met, G=AO, B=Emis, A=Smooth`) Linear `ASTC 6x6` (`<=512px`), SRP Batcher, GPU Instancing, Clearcoat, Weathering, Night Emission | `LOD 300 / 200 / 100` SubShaders + `GridroamShaderVariantStripper` (`IPreprocessShaders`) |
| **Vehicles (Entire Fleet)** | `Coachwork.shader` | Replaced hardcoded blue daytime reflection at night with time-of-day Reflection Probes + sky horizon; added High/Ultra dual-lobe Clearcoat + metallic flake sparkle + rain sheen | Added `#pragma multi_compile_instancing` + `LOD 250 / 100` SubShader |
| **Buildings & Interiors** | `WorldKit.shader`, `AtlasExterior.shader` | 2-layer parallax fake interior room depth on residential & shop windows (`0` extra textures); micro-roughness + cavity AO breakup; plinth moisture darkening; AVM dusk/night glazed reflections | `LOD 200 / 100` SubShader (Low skips `ddx/ddy`, parallax, probes) |
| **Roads & Farm Grounds** | `Ground.shader`, `AgroYard.cs`, `WorldExpansionAndFarmBuilder.cs` | Close-up mineral aggregate micro-relief (`dist < 22m`), asphalt repair patch breakup, rain puddles; replaced flat beige/brown farm yard & dirt lanes with world-projected PBR cobblestone/soil | `LOD 200 / 100` SubShader (Low single-albedo fast path) |
| **Nature & Foliage** | `Foliage.shader` | Sunlit waxy leaf specular sheen, rain-wet foliage darkening & gloss, warmer leaf subsurface translucency | `LOD 200 / 100` SubShader (Low skips SSS/spec/wind) |
| **Characters & NPCs** | `Character.shader` | Preserves skin SSS, hair dual-lobe, leather & cloth weave on Medium/High/Ultra | Added `LOD 150` Low-tier SubShader (skips weave `fwidth`/probes) |
| **Lighting, Grading & Quality** | `GraphicsProfileManager.cs`, `UrpRealismLightingOverhaul.cs` | Fixed Android High/Ultra cap bug; ACES Filmic (High/Ultra) + Neutral (Medium) + natural subtle contrast/bloom; drives `_WorldQualityTier`, `Shader.globalMaximumLOD` (`150/250/350`), `globalTextureMipmapLimit` (`1` on Low) | Low tier drops mipmap level 1 (~75% mobile VRAM cut) + Shader LOD 150 |
