using System;
using UnityEditor;
using UnityEngine;

namespace OurWorld.IslandRules.Editor
{
    // Only opt-in content under Root. No menu operation writes existing imports.
    public sealed class IslandAssetImports : AssetPostprocessor
    {
        const string Root = "Assets/GRIDROAM/IstanbulPilot/";
        bool In(string folder) => assetPath.StartsWith(Root + folder + "/", StringComparison.Ordinal);

        void OnPreprocessTexture()
        {
            bool detail = In("Textures/Trim") || In("Textures/Normal");
            if (!detail && !In("Textures/Small") && !In("Textures/Mask")) return;
            var t = (TextureImporter)assetImporter;
            t.maxTextureSize = detail ? 1024 : 512;
            t.isReadable = false;
            t.mipmapEnabled = true;
            t.sRGBTexture = !In("Textures/Mask") && !In("Textures/Normal");
            if (In("Textures/Normal")) t.textureType = TextureImporterType.NormalMap;
            Texture(t, "Android", detail);
            Texture(t, "iPhone", detail);
        }

        static void Texture(TextureImporter t, string platform, bool detail)
        {
            var s = t.GetPlatformTextureSettings(platform);
            s.overridden = true;
            s.maxTextureSize = t.maxTextureSize;
            s.format = detail ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_8x8;
            t.SetPlatformTextureSettings(s);
        }

        void OnPreprocessAudio()
        {
            bool shortFx = In("Audio/Short");
            bool stream = In("Audio/Ambience");
            if (!shortFx && !stream && !In("Audio/Loop")) return;
            var a = (AudioImporter)assetImporter;
            a.forceToMono = true;
            var s = a.defaultSampleSettings;
            s.loadType = stream ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = shortFx ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis;
            s.quality = 0.50f;
            s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            s.sampleRateOverride = shortFx ? 22050u : 32000u;
            s.preloadAudioData = !stream;
            a.defaultSampleSettings = s;
            a.SetOverrideSampleSettings("Android", s);
            a.SetOverrideSampleSettings("iOS", s);
        }

        void OnPreprocessModel()
        {
            bool prop = In("Models/Props");
            if (!prop && !In("Models/Clips")) return;
            var m = (ModelImporter)assetImporter;
            m.meshCompression = prop ? ModelImporterMeshCompression.High : ModelImporterMeshCompression.Medium;
            m.isReadable = false;
            m.addCollider = false;
            if (prop) m.importAnimation = false;
            else
            {
                m.importAnimation = true;
                m.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            }
        }

        [MenuItem("OurWorld/Istanbul/Report Resources sources")]
        static void Report()
        {
            long bytes = 0;
            int count = 0;
            foreach (string id in AssetDatabase.FindAssets("", new[] { "Assets/GRIDROAM" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (!path.Contains("/Resources/") || !System.IO.File.Exists(path)) continue;
                long size = new System.IO.FileInfo(path).Length;
                count++;
                bytes += size;
                if (size >= 1024 * 1024) Debug.Log($"{size / 1048576f:F2} MiB source  {path}");
            }
            Debug.Log($"Resources sources only: {count} files, {bytes / 1048576f:F2} MiB. Compare with Build Report.");
        }
    }
}
