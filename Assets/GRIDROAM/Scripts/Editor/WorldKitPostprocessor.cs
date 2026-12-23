using System;
using UnityEditor;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>Import settings for Resources/WorldKit: one shared material, no colliders, LOD groups sized for mobile.</summary>
    public sealed class WorldKitPostprocessor : AssetPostprocessor
    {
        public const string Folder = "Assets/GRIDROAM/Resources/WorldKit/";
        public const string MaterialPath = Folder + "WK_Shared.mat";

        private bool IsKit => assetPath.StartsWith(Folder, StringComparison.OrdinalIgnoreCase);

        public override uint GetVersion() => 4;

        private void OnPreprocessModel()
        {
            if (!IsKit) return;
            context.DependsOnSourceAsset(MaterialPath);
            ModelImporter m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            string file = System.IO.Path.GetFileName(assetPath); m.isReadable = file.StartsWith("Nat_") || file == "Land_KizKulesi.fbx"; // rocks are climbed on their own surface
            m.addCollider = false;
            m.importAnimation = false;
            m.animationType = ModelImporterAnimationType.None;
            m.importCameras = false;
            m.importLights = false;
            m.importBlendShapes = false;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.weldVertices = true;
        }

        private void OnPreprocessTexture()
        {
            if (!IsKit) return;
            TextureImporter t = (TextureImporter)assetImporter;
            t.sRGBTexture = false;
            t.mipmapEnabled = true;
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Bilinear;
            t.anisoLevel = 4;
            t.maxTextureSize = 512;
            foreach (string p in new[] { "iPhone", "Android" })
            {
                TextureImporterPlatformSettings s = t.GetPlatformTextureSettings(p);
                s.overridden = true;
                s.maxTextureSize = 512;
                s.format = TextureImporterFormat.ASTC_5x5;
                t.SetPlatformTextureSettings(s);
            }
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!IsKit) return;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>(true);
            Bounds b = default;
            foreach (MeshRenderer r in rs)
            {
                r.sharedMaterial = mat;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                if (b.size == Vector3.zero) b = r.bounds; else b.Encapsulate(r.bounds);
            }
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            LODGroup g = root.GetComponent<LODGroup>();
            if (g == null) g = root.AddComponent<LODGroup>();
            Array.Sort(rs, (x, y) => string.CompareOrdinal(x.name, y.name));
            // Screen heights are tuned for lodBias 0.55-0.9 (GraphicsProfileManager). Buildings stay visible to the fog line.
            float cull = size > 6f ? 0.012f : size > 2.5f ? 0.014f : 0.018f;
            LOD[] lods = new LOD[rs.Length];
            for (int i = 0; i < rs.Length; i++)
            {
                float h = i == rs.Length - 1 ? cull : i == 0 ? (size > 6f ? 0.17f : 0.12f) : 0.055f;
                lods[i] = new LOD(h, new Renderer[] { rs[i] });
                if (i > 0 && size < 3f) rs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            g.fadeMode = LODFadeMode.None;
            g.SetLODs(lods);
            g.RecalculateBounds();
        }

        [MenuItem("OurWorld/Art/Reimport WorldKit")]
        public static void EnsureMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) == null)
            {
                Material m = new Material(AssetDatabase.LoadAssetAtPath<Shader>(Folder + "WorldKit.shader"));
                m.SetTexture("_DetailTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "WK_Detail.png"));
                m.enableInstancing = true;
                AssetDatabase.CreateAsset(m, MaterialPath);
                AssetDatabase.SaveAssets();
            }
            AssetDatabase.ImportAsset(Folder.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }
    }
}
