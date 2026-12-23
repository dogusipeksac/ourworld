#if UNITY_EDITOR
using System.IO;
using OurWorld.UI;
using UnityEditor;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>
    /// Bakes the city map (smoothed, 2048x2048; run again after streets or farm fields move)
    /// into both Assets/GRIDROAM/Art/Generated/TownMap.png and Assets/GRIDROAM/Resources/Maps/OurWorldCartographicMap.png.
    /// </summary>
    public static class CartographicMapBaker
    {
        public const string GeneratedTownMapPath = "Assets/GRIDROAM/Art/Generated/TownMap.png";
        public const string ResourcesMapPath = "Assets/GRIDROAM/Resources/Maps/OurWorldCartographicMap.png";

        [MenuItem("GRIDROAM/Map/Regenerate Cartographic TownMap.png")]
        public static void BakeCartographicMap()
        {
            Texture2D tex = OurWorldCartographicMap.BuildSmoothTexture();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            WriteAndImport(GeneratedTownMapPath, png, 512);
            WriteAndImport(ResourcesMapPath, png, 2048);

            Debug.Log($"[OurWorld Map] Baked the city map to {GeneratedTownMapPath} and {ResourcesMapPath}.");
        }

        private static void WriteAndImport(string assetPath, byte[] pngBytes, int maxSize)
        {
            string fullPath = Path.GetFullPath(assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(fullPath, pngBytes);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = maxSize;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }
    }
}
#endif
