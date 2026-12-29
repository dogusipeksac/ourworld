# GRIDROAM — Mobile Texture Resolution & Compression Budget

**Google Play Constraint:** Android AAB base pack limit is `200 MB` (current `v1.6.0` AAB is `170.0 MB`, leaving `~30 MB` safety margin).  
**Strategy:** Maximize perceived surface photorealism via **3-Texture MAES Channel Packing**, **shared tileable textures**, **WorldKit procedural detail/parallax**, and **ASTC mobile block compression** — never unique 2K/4K maps per prop.

---

## 1. Resolution & ASTC Compression Policy by Asset Category

| Asset Category | Albedo (`sRGB`) | Normal Map (`Linear`) | Packed `MAES` (`Linear`) | Android / iOS Format | Mipmaps | Aniso |
| --- | :---: | :---: | :---: | :---: | :---: | :---: |
| Main Player Character | 1024–2048 | 1024 | Shared / Channel | ASTC 5×5 (NRM) / 6×6 (RGB) | Yes | 2 |
| Hero Close-Up Vehicles | 1024 (Shared) | Procedural + Trim | Vertex Spec + Coat | ASTC 6×6 | Yes | 4 |
| Landmark Architecture | 1024 | 1024 | 512 (`*_MAES`) | ASTC 5×5 (NRM) / 6×6 (MAES) | Yes | 4 |
| Standard Buildings & Shops | 512–1024 Shared Kit | `WK_Detail` / 512–1024 | 512 (`*_MAES`) | ASTC 6×6 | Yes | 2 |
| Roads, Asphalt & Pavements | 1024 Tileable | 1024 Tileable | 512 (`*_MAES`) | ASTC 5×5 (NRM) / 6×6 (RGB) | Yes | 4 |
| Foliage & Tree Atlases | 512–1024 | N/A (Vertex Normals) | Vertex AO/Wind | ASTC 6×6 | Yes | 2 |
| Small Street & Interior Props | 256–512 Shared | 256–512 | Shared / Constant | ASTC 6×6 / 8×8 | Yes | 1 |
| Distant / Background Assets | 256–512 | Skipped on LOD2 | Constant | ASTC 8×8 | Yes | 1 |

---

## 2. 3-Texture MAES Channel Packing Specification

Implemented in `Assets/GRIDROAM/Resources/Shaders/GridroamMobilePBR.shader` and generated automatically by `Assets/GRIDROAM/Scripts/Editor/GridroamChannelPackerTool.cs`:

- **Texture 1 (`_BaseMap`, `sRGB = On`):** `RGB` = Albedo, `A` = Opacity / AlphaClip mask.
- **Texture 2 (`_BumpMap`, `NormalMap`, `Linear`, `ASTC 5x5`):** Tangent-space micro-detail normals (optional via `_NORMALMAP`).
- **Texture 3 (`_MaskMap`, `*_MAES.png`, `Linear / sRGB = Off`, `ASTC 6x6`, max `512×512`):**
  - **R** = Metallic
  - **G** = Ambient Occlusion
  - **B** = Emission Mask
  - **A** = Smoothness (`1.0 - Roughness`)

Import settings are enforced automatically on every import via `OurWorldPbrTexturePostprocessor.cs` (`*_MAES*` -> `sRGBTexture = false`, `alphaSource = FromInput`, `alphaIsTransparency = false`, `ASTC_6x6`).

---

## 3. Runtime Tier VRAM Scaling

- **Low Tier (`GraphicsTier.Low`):** `QualitySettings.globalTextureMipmapLimit = 1` (drops top mip globally -> **~75% texture VRAM reduction** on 3–4 GB Android/iOS phones), `AnisotropicFiltering.Disable` on Android, `Shader.globalMaximumLOD = 150`.
- **Medium Tier (`GraphicsTier.Medium`):** `globalTextureMipmapLimit = 0`, `Shader.globalMaximumLOD = 250`.
- **High / Ultra Tier (`GraphicsTier.High / Ultra`):** `globalTextureMipmapLimit = 0`, `Shader.globalMaximumLOD = 350`, full Clearcoat & close-up micro-aggregate detail.
