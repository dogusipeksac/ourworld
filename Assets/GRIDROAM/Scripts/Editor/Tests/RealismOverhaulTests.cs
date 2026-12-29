#if UNITY_EDITOR
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    public sealed class RealismOverhaulTests
    {
        [Test]
        public void CoreMobilePbrShaders_ExistAndCompileCleanly()
        {
            string[] shaderNames =
            {
                "GRIDROAM/MobilePBR",
                "GRIDROAM/WorldKit",
                "GRIDROAM/Coachwork",
                "GRIDROAM/Ground",
                "GRIDROAM/Foliage",
                "GRIDROAM/Character",
                "GRIDROAM/AtlasExterior",
                "GRIDROAM/LakeSurface",
                "GRIDROAM/BosphorusSurface",
            };

            foreach (string name in shaderNames)
            {
                Shader s = Shader.Find(name);
                Assert.IsNotNull(s, $"Shader missing: {name}");
                string errs = string.Join("; ", ShaderUtil.GetShaderMessages(s).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Select(m => $"L{m.line}: {m.message}"));
                Assert.IsFalse(ShaderUtil.ShaderHasError(s), $"Shader has compile errors: {name} -> {errs}");
            }
        }

        [Test]
        public void PackedMaesMaps_AreLinearAstcAndWithinBudget()
        {
            string dir = GridroamChannelPackerTool.PackedMasksRoot;
            Assert.IsTrue(Directory.Exists(dir), $"PackedMAES directory missing: {dir}");

            string[] files = Directory.GetFiles(dir, "*_MAES.png");
            Assert.GreaterOrEqual(files.Length, 10, "Expected at least 10 packed MAES maps.");

            foreach (string f in files)
            {
                string path = f.Replace('\\', '/');
                TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.IsNotNull(imp, $"Missing TextureImporter: {path}");
                Assert.IsFalse(imp.sRGBTexture, $"MAES packed mask must be Linear (sRGB=false): {path}");
                Assert.LessOrEqual(imp.maxTextureSize, 512, $"MAES packed mask exceeds 512px mobile budget: {path}");
                Assert.IsTrue(imp.mipmapEnabled, $"MAES packed mask must enable mipmaps: {path}");

                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                TextureImporterPlatformSettings ios = imp.GetPlatformTextureSettings("iPhone");
                Assert.IsTrue(android.overridden && android.format == TextureImporterFormat.ASTC_6x6, $"Android ASTC 6x6 required: {path}");
                Assert.IsTrue(ios.overridden && ios.format == TextureImporterFormat.ASTC_6x6, $"iOS ASTC 6x6 required: {path}");
            }
        }

        [Test]
        public void SharedMobilePbrMaterialLibrary_ValidInstancingAndShader()
        {
            string root = GridroamChannelPackerTool.LibraryRoot;
            Assert.IsTrue(Directory.Exists(root), $"MobilePBR library missing: {root}");

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { root });
            Assert.GreaterOrEqual(guids.Length, 30, "Expected at least 30 shared PBR materials across Metals/Construction/Organic/Manufactured.");

            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(p);
                Assert.IsNotNull(mat, $"Failed to load material: {p}");
                Assert.AreEqual("GRIDROAM/MobilePBR", mat.shader.name, $"Material should use GRIDROAM/MobilePBR: {p}");
                Assert.IsTrue(mat.enableInstancing, $"GPU Instancing must be enabled: {p}");
            }
        }

        [Test]
        public void RemodeledBlenderProps_PreserveSceneFileIdsAndValidGeometry()
        {
            var expected = new[]
            {
                ("Assets/GRIDROAM/Art/Models/Blender/Istanbul_WaterJug.fbx", new[] { "Damacana_Body", "Damacana_Cap" }),
                ("Assets/GRIDROAM/Art/Models/Blender/Istanbul_ATM.fbx", new[] { "ATM_Body", "ATM_Fascia", "ATM_Screen" }),
                ("Assets/GRIDROAM/Art/Models/Blender/Gas_FuelPump.fbx", new[] { "Gas_FuelPump" }),
                ("Assets/GRIDROAM/Art/Models/Blender/LODs/Istanbul_WaterJug_LOD.fbx", new[] { "Damacana_LOD0", "Damacana_LOD1", "Damacana_LOD2" }),
            };

            foreach (var (path, requiredNodes) in expected)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(asset, $"Remodeled FBX missing: {path}");
                MeshFilter[] filters = asset.GetComponentsInChildren<MeshFilter>(true);
                Assert.Greater(filters.Length, 0, $"No meshes in {path}");

                foreach (string req in requiredNodes)
                {
                    Assert.IsTrue(filters.Any(f => f.name == req || (f.sharedMesh != null && f.sharedMesh.name == req)),
                        $"Missing required mesh/node '{req}' in {path}");
                }

                foreach (MeshFilter mf in filters)
                {
                    Assert.IsNotNull(mf.sharedMesh, $"Null mesh on {mf.name} in {path}");
                    Assert.Greater(mf.sharedMesh.triangles.Length, 0, $"Empty mesh on {mf.name} in {path}");
                    Assert.Greater(mf.sharedMesh.normals.Length, 0, $"Missing normals on {mf.name} in {path}");
                    Assert.Greater(mf.sharedMesh.uv.Length, 0, $"Missing UVs on {mf.name} in {path}");
                }
            }
        }
    }
}
#endif
