using UnityEditor;

namespace OurWorld.Editor
{
    /// <summary>
    /// Enforces mobile-optimized import settings for the 8 Blender-authored Premium Luxury Outfits:
    /// - Portrait UI icons (Resources/UI/Items/Outfit*.png) -> Sprite (Single), alpha transparency, ASTC 6x6 mobile.
    /// - Bespoke 512x512 Remy UV textures (Resources/Outfits/Textures/Outfit_*.png) -> 512 max, ASTC 6x6 mobile.
    /// - 3D wearable gear FBXs (Resources/Outfits/OutfitGear_*.fbx) -> Preserve named material slots, static mesh compression.
    /// </summary>
    public sealed class PremiumOutfitAssetPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (p.Contains("/Resources/UI/Items/Outfit") && p.EndsWith(".png"))
            {
                TextureImporter ti = (TextureImporter)assetImporter;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.sRGBTexture = true;
                ti.maxTextureSize = 512;
                ApplyMobileAstc(ti, 512);
                return;
            }

            if (p.Contains("/Resources/Outfits/Textures/Outfit_") && p.EndsWith(".png"))
            {
                TextureImporter ti = (TextureImporter)assetImporter;
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = true;
                ti.sRGBTexture = true;
                ti.maxTextureSize = 512;
                ApplyMobileAstc(ti, 512);
            }
        }

        private void OnPreprocessModel()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.Contains("/Resources/Outfits/OutfitGear_") || !p.EndsWith(".fbx")) return;

            ModelImporter mi = (ModelImporter)assetImporter;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.addCollider = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        private static void ApplyMobileAstc(TextureImporter ti, int size)
        {
            foreach (string plat in new[] { "Android", "iPhone" })
            {
                TextureImporterPlatformSettings s = ti.GetPlatformTextureSettings(plat);
                s.name = plat;
                s.overridden = true;
                s.maxTextureSize = size;
                s.format = TextureImporterFormat.ASTC_6x6;
                s.textureCompression = TextureImporterCompression.Compressed;
                ti.SetPlatformTextureSettings(s);
            }
        }
    }
}
