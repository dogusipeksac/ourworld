# GRIDROAM — Unified Mobile PBR Material Library (`GRIDROAM/MobilePBR`)

**Shader:** `Assets/GRIDROAM/Resources/Shaders/GridroamMobilePBR.shader` (`Shader "GRIDROAM/MobilePBR"`)  
**Packer & Generator:** `Assets/GRIDROAM/Scripts/Editor/GridroamChannelPackerTool.cs`  
**Variant Stripper:** `Assets/GRIDROAM/Scripts/Editor/GridroamShaderVariantStripper.cs` (`IPreprocessShaders`)  
**Library Root:** `Assets/GRIDROAM/Art/Materials/MobilePBR/` (`33` shared GPU-instanced, SRP-Batcher-compatible materials)  
**Packed MAES Maps:** `Assets/GRIDROAM/Art/Textures/PackedMAES/` (`13` Linear `512×512` `ASTC 6x6` maps; `4.2 MB` PNG -> `~1.4 MB` compressed)

---

## 1. Shader Architecture & Quality LOD Scaling

| SubShader LOD | Active Tiers (`Shader.globalMaximumLOD`) | Lighting & Surface Features | Mobile GPU Savings |
| :---: | --- | --- | --- |
| **LOD 300** | High (`350`) & Ultra (`350`) | 3-Tex MAES PBR, Normal Map, Dual-Lobe Clearcoat, Rain Wetness, Macro Surface Wear, Reflection Probes, Soft Shadows, Additional Lights, Fog, Lightmaps | Half-precision ALU, optional `shader_feature_local` stripping |
| **LOD 200** | Medium (`250`) | 3-Tex MAES PBR, Normal Map, Reflection Probes, Shadows, Fog, Lightmaps | Skips Clearcoat 2nd lobe & world-space wear/rain math |
| **LOD 100** | Low (`150`) | Albedo + Constant Metallic/Smoothness + Fast Blinn-Phong + Shadows + Fog | Skips Normal Map sample, Packed Mask sample & Reflection Probes (>50% bandwidth cut) |

---

## 2. Shared Material Catalog (33 Production Materials)

### A. Metals (`Assets/GRIDROAM/Art/Materials/MobilePBR/Metals/`)
| Material | Metallic | Smoothness | Normal / MAES | Special Features |
| --- | :---: | :---: | --- | --- |
| `M_PBR_BrushedAluminum` | 0.92 | 0.68 | `CorrugatedSteel005` NRM + MAES | Subtle surface wear (`0.05`) |
| `M_PBR_StainlessSteel` | 0.96 | 0.80 | Scalar (0 extra samples) | Crisp kitchen/appliance/trim steel |
| `M_PBR_PaintedMetal` | 0.12 | 0.62 | Scalar + Clearcoat (`0.35`) | Dielectric paint coat over metal |
| `M_PBR_GalvanizedSteel` | 0.86 | 0.52 | `CorrugatedSteel005` Base + NRM + MAES | Industrial roofs, utility boxes |
| `M_PBR_Chrome` | 1.00 | 0.94 | Scalar | Automotive trim, faucets, railings |
| `M_PBR_WroughtIron` | 0.82 | 0.38 | Scalar + Wear (`0.11`) | Istanbul balconies, gates, lamp posts |
| `M_PBR_WeatheredMetal` | 0.65 | 0.34 | `CorrugatedSteel005` NRM + MAES | Aged shutters, piers, signs |
| `M_PBR_Copper` | 0.94 | 0.66 | Scalar | Pipes, dome finials, accents |

### B. Construction (`Assets/GRIDROAM/Art/Materials/MobilePBR/Construction/`)
| Material | Metallic | Smoothness | Normal / MAES | Rain Porosity |
| --- | :---: | :---: | --- | :---: |
| `M_PBR_Concrete` | 0.00 | 0.38 | `Concrete034` Base + NRM + MAES | 0.55 |
| `M_PBR_Plaster` | 0.00 | 0.28 | `Plaster003` Base + NRM + MAES | 0.50 |
| `M_PBR_Brick` | 0.00 | 0.32 | `Bricks059` Base + NRM + MAES | 0.60 |
| `M_PBR_NaturalStone` | 0.00 | 0.35 | `Rock030` Base + NRM + MAES | 0.52 |
| `M_PBR_Marble` | 0.00 | 0.76 | `Travertine` Base + NRM + Clearcoat (`0.45`) | 0.15 |
| `M_PBR_Granite` | 0.00 | 0.54 | `Rock030` Base + NRM | 0.25 |
| `M_PBR_CeramicTiles` | 0.00 | 0.72 | `RoofingTiles006` Base + NRM + MAES | 0.12 |
| `M_PBR_Asphalt` | 0.00 | 0.36 | `Asphalt012` Base + NRM + MAES | 0.68 |
| `M_PBR_PavingStones` | 0.00 | 0.42 | `PavingStones070` Base + NRM + MAES | 0.58 |

### C. Organic (`Assets/GRIDROAM/Art/Materials/MobilePBR/Organic/`)
| Material | Metallic | Smoothness | Normal / MAES | Rain Porosity |
| --- | :---: | :---: | --- | :---: |
| `M_PBR_NaturalWood` | 0.00 | 0.34 | `TeakWood` Base + NRM | 0.48 |
| `M_PBR_PaintedWood` | 0.00 | 0.44 | `TeakWood` NRM | 0.30 |
| `M_PBR_Leather` | 0.00 | 0.48 | Scalar + Wear (`0.06`) | 0.22 |
| `M_PBR_Fabric` | 0.00 | 0.14 | `Cotton` Base + NRM | 0.62 |
| `M_PBR_Carpet` | 0.00 | 0.08 | `Denim` Base + NRM | 0.65 |
| `M_PBR_Soil` | 0.00 | 0.18 | `Ground037` Base + NRM + MAES | 0.70 |
| `M_PBR_Grass` | 0.00 | 0.22 | `Grass001` Base + NRM + MAES | 0.45 |
| `M_PBR_TreeBark` | 0.00 | 0.16 | `bark_tree` Base + NRM | 0.58 |

### D. Manufactured (`Assets/GRIDROAM/Art/Materials/MobilePBR/Manufactured/`)
| Material | Metallic | Smoothness | Special Features |
| --- | :---: | :---: | --- |
| `M_PBR_Rubber` | 0.00 | 0.24 | Matte dark tire/hose rubber |
| `M_PBR_MattePlastic` | 0.00 | 0.36 | Dashboards, trim, bins |
| `M_PBR_GlossyPlastic` | 0.00 | 0.78 | Appliances, signs, bottles |
| `M_PBR_CarbonFiber` | 0.15 | 0.74 | Clearcoat (`0.65`, smooth `0.90`) |
| `M_PBR_AutomotivePaint` | 0.55 | 0.84 | Clearcoat (`0.92`, smooth `0.95`) |
| `M_PBR_ArchitecturalGlass` | 0.08 | 0.94 | Clearcoat (`0.70`, smooth `0.96`) |
| `M_PBR_Acrylic` | 0.00 | 0.86 | Sign panels, displays |
| `M_PBR_ElectronicDisplay` | 0.05 | 0.88 | Night-boosted Emission (`1.9×` via `_WorldKitNight`) |

---

## 3. World-Wide Specialized Shaders Upgraded in Harmony

In addition to `GRIDROAM/MobilePBR`, all six core open-world shaders now share `_WorldQualityTier`, `_WorldRich`, `_WorldKitNight`, `_GlobalWetness`, and multi-LOD SubShaders:

1. **`GRIDROAM/WorldKit` (`LOD 200 / 100`):** 2-layer parallax fake interior room depth on residential & shop windows (zero extra textures), micro-roughness + cavity AO breakup, plinth moisture darkening, rain streaks.
2. **`GRIDROAM/Coachwork` (`LOD 250 / 100`):** GPU Instancing, time-of-day Reflection Probe + night-accurate sky reflection (removed hardcoded daytime blue glow at night), High/Ultra dual-lobe Clearcoat + metallic flake sparkle, rain water-film sheen.
3. **`GRIDROAM/Ground` (`LOD 200 / 100`):** Close-up mineral aggregate micro-relief (`dist < 22m`), asphalt repair patch & tire-wear breakup, tar-sealed cracks, rain puddles; applied also to `AgroYard.cs` farm tracks & gravel courtyard.
4. **`GRIDROAM/Foliage` (`LOD 200 / 100`):** Sunlit waxy leaf specular glint + rain wet sheen + enhanced subsurface translucency.
5. **`GRIDROAM/Character` (`LOD 300 / 150`):** Preserves skin SSS, hair dual-lobe, leather, cloth weave on Med/High/Ultra while offering fast `LOD 150` fallback on Low tier.
6. **`GRIDROAM/AtlasExterior`:** Time-of-day Reflection Probe glazing + warm dusk/night interior mall floor bands + crisp structural steel specular.
