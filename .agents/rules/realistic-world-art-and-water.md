---
trigger: always_on
---

# Realistic World Art, PBR Textures & Water Quality Rule (GRIDROAM / Our World)

Whenever adding or editing ANY new map region, landmark, water body, bridge, building, shop, pier, kiosk, or outdoor prop in this project, **ALWAYS** match the realistic visual standard of `LakeScenery.cs` + `LakeSurface.shader` + `BosphorusSurface.shader` while keeping **zero/minimal package bloat**:

1. **NEVER use flat solid-color cubes for water (sea, cove, lake, pond, fountain, pool):**
   - Always use an animated procedural wave-slope water shader (`Resources/BosphorusSurface.shader` or `Resources/LakeSurface.shader`, or a tailored variant using periodic filtered noise `_Waves` slopes via `BuildSlopes()`).
   - Always include: dual-layer animated wave normals, Fresnel sky/environment reflection, day/night `GetMainLight()` + `unity_AmbientSky` response, specular sun/moon glint, shoreline depth/foam transition, and a dark seabed underneath to prevent ground bleed-through.

2. **NEVER leave buildings, bridges, towers, walls, roofs, or kiosks as untextured flat plastic primitives:**
   - Reuse the existing PBR albedo + normal textures in `Assets/GRIDROAM/Resources/OurWorldTheme/Textures/` (0 extra MB in APK/IPA):
     - **Roads / Asphalt:** `hamidiye_asphalt_albedo` + `hamidiye_asphalt_normal`
     - **Building Facades / Masonry / Minarets / Towers:** `facade_plaster_weathered_albedo` + `ph_plaster_normal`
     - **Cobblestone Plazas / Quays / Stone Plinths:** `ph_cobblestone_albedo` + `ph_cobblestone_normal`
     - **Roofs & Domes:** `ph_rooftiles_albedo` + `ph_rooftiles_normal`
     - **Concrete Piers / Viaducts / Walkways / Interior Tiles:** `hamidiye_concrete_slab_albedo` + `ph_plaster_normal`
     - **Timber Piers / Decks / Benches / Shelves / Stalls:** `ph_woodplanks_albedo` or `wood_oak_albedo` + `ph_woodplanks_normal` / `wood_oak_normal`
     - **Canopies / Awnings / Parasols / Sails:** `fabric_linen_albedo`
     - **Sand / Grass / Parks:** `ph_sand_albedo` + `ph_sand_normal`, `ph_grass_albedo` + `ph_grass_normal`
   - Reserve untextured `_detailPlainMat` **strictly** for small crisp accents (iron railings, lamp glow, window frames, gold finials, lane dashes, cables).
   - Always enable `_NORMALMAP` on `URP/Lit` materials when binding `_BumpMap`, and ensure `SceneryMesh` calls `RecalculateTangents()`.

3. **Architectural Realism & Clean Boundaries:**
   - Bridges, piers, and elevated structures must have grounded concrete piers/viaduct columns, guardrails, realistic proportions, smooth multi-segment cables, and streetlamps — never floating slabs or blocky sticks.
   - Whenever expanding the map, verify no existing generator (such as `HamidiyeFullStreetNetworkBuilder` or `OurWorldCartographicMap`) overlaps buildings, streets, signs, or props into new water bodies or districts.
