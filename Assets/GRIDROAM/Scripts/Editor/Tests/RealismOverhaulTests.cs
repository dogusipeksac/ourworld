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
                "GRIDROAM/IslandOceanSurface",
                "GRIDROAM/ClearPoolSurface",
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

            // Also verify legacy world materials under Art/Materials were migrated in-place to GRIDROAM/MobilePBR
            string[] allMats = AssetDatabase.FindAssets("t:Material", new[] { "Assets/GRIDROAM/Art/Materials" });
            int mobilePbrLegacy = 0;
            int maskMapCount = 0;
            foreach (string g in allMats)
            {
                string p = AssetDatabase.GUIDToAssetPath(g).Replace('\\', '/');
                if (p.Contains("/MobilePBR/")) continue;
                Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m != null && m.shader != null && m.shader.name == "GRIDROAM/MobilePBR")
                {
                    mobilePbrLegacy++;
                    Assert.IsTrue(m.enableInstancing, $"Migrated material must enable GPU Instancing: {p}");
                    if (m.IsKeywordEnabled("_MASKMAP") && m.GetTexture("_MaskMap") != null) maskMapCount++;
                }
            }
            Assert.GreaterOrEqual(mobilePbrLegacy, 120, $"Expected >=120 migrated legacy materials on GRIDROAM/MobilePBR, found {mobilePbrLegacy}");
            Assert.GreaterOrEqual(maskMapCount, 45, $"Expected >=45 migrated materials bound to packed MAES masks, found {maskMapCount}");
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
                ("Assets/GRIDROAM/Art/Models/Blender/Sultanbeyli_Dumpster.fbx", new[] { "Sultanbeyli_Dumpster" }),
                ("Assets/GRIDROAM/Art/Models/Blender/Street_TrashCan.fbx", new[] { "Street_TrashCan" }),
                ("Assets/GRIDROAM/Art/Models/Blender/Market_KasaBandi.fbx", new[] { "Market_KasaBandi" }),
                ("Assets/GRIDROAM/Art/Models/Blender/Interior_DrinkFridge.fbx", new[] { "Interior_DrinkFridge" }),
                ("Assets/GRIDROAM/Art/Models/Blender/Interior_MarketCounter.fbx", new[] { "Interior_MarketCounter" }),
                ("Assets/GRIDROAM/Art/Models/Blender/Street_Lamp.fbx", new[] { "Street_Lamp" }),
                ("Assets/GRIDROAM/Art/Models/Blender/Interior_GarageTools.fbx", new[] { "Interior_GarageTools" }),
                ("Assets/GRIDROAM/Resources/RoadInfra/Street_ManholeCover.fbx", new[] { "Street_ManholeCover" }),
                ("Assets/GRIDROAM/Resources/RoadInfra/Street_StormDrain.fbx", new[] { "Street_StormDrain" }),
            };

            Assert.IsTrue(QualitySettings.streamingMipmapsActive, "Texture Streaming (streamingMipmapsActive) must be enabled for mobile VRAM control");

            foreach (string resMat in new[] { "RoadInfra/M_PBR_ManholeCover", "RoadInfra/M_PBR_StormDrain" })
            {
                Material rm = Resources.Load<Material>(resMat);
                Assert.IsNotNull(rm, $"Missing Cycles-baked road infra material: {resMat}");
                Assert.AreEqual("GRIDROAM/MobilePBR", rm.shader.name);
                Assert.IsTrue(rm.enableInstancing);
                Assert.IsNotNull(rm.GetTexture("_BaseMap"), $"Missing Albedo on {resMat}");
                Assert.IsNotNull(rm.GetTexture("_BumpMap"), $"Missing Baked Normal on {resMat}");
                Assert.IsNotNull(rm.GetTexture("_MaskMap"), $"Missing Baked MAES on {resMat}");
            }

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

            // Guard against missing bake_space_transform=True (90-deg tipped meshes!) by verifying Y-up local mesh bounds
            void AssertHeightY(string assetPath, float minY, float maxY)
            {
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                Assert.IsNotNull(go, $"Missing FBX: {assetPath}");
                MeshFilter[] mfs = go.GetComponentsInChildren<MeshFilter>(true);
                float maxBoundY = mfs.Max(f => f.sharedMesh.bounds.max.y) - mfs.Min(f => f.sharedMesh.bounds.min.y);
                Assert.IsTrue(maxBoundY >= minY && maxBoundY <= maxY,
                    $"FBX '{assetPath}' local mesh height Y={maxBoundY:0.000}m outside expected [{minY:0.00}..{maxY:0.00}]m (missing bake_space_transform=True?)");
            }

            AssertHeightY("Assets/GRIDROAM/Art/Models/Blender/Istanbul_WaterJug.fbx", 0.40f, 0.60f);
            AssertHeightY("Assets/GRIDROAM/Art/Models/Blender/Istanbul_ATM.fbx", 1.70f, 2.30f);
            AssertHeightY("Assets/GRIDROAM/Art/Models/Blender/Gas_FuelPump.fbx", 1.90f, 2.30f);
            AssertHeightY("Assets/GRIDROAM/Art/Models/Blender/Street_Lamp.fbx", 4.50f, 5.50f);
            AssertHeightY("Assets/GRIDROAM/Art/Models/Blender/Sultanbeyli_Dumpster.fbx", 1.10f, 1.45f);
            AssertHeightY("Assets/GRIDROAM/Art/Models/Blender/Street_TrashCan.fbx", 0.80f, 1.05f);
            AssertHeightY("Assets/GRIDROAM/Resources/RoadInfra/Street_ManholeCover.fbx", 0.005f, 0.045f);
            AssertHeightY("Assets/GRIDROAM/Resources/RoadInfra/Street_StormDrain.fbx", 0.005f, 0.045f);
        }

        [Test]
        public void MobilePerformanceGuards_ShadersStripperAndHotPaths_StayOptimal()
        {
            string pbrSrc = File.ReadAllText("Assets/GRIDROAM/Resources/Shaders/GridroamMobilePBR.shader");
            Assert.IsFalse(pbrSrc.Contains("UsePass \"Universal Render Pipeline/Lit/"),
                "GridroamMobilePBR LOD 200/100 must reuse its own ShadowCaster/DepthOnly passes to preserve SRP Batcher on Mobile Low/Medium");
            Assert.IsFalse(pbrSrc.Contains("_ _EMISSION _EMISSION_ON"),
                "GridroamMobilePBR must use 2-state _EMISSION_ON instead of 3-state _ _EMISSION _EMISSION_ON");

            string stripperSrc = File.ReadAllText("Assets/GRIDROAM/Scripts/Editor/GridroamShaderVariantStripper.cs");
            foreach (string kw in new[] { "_CLUSTER_LIGHT_LOOP", "LIGHTMAP_ON", "DIRLIGHTMAP_COMBINED", "_ADDITIONAL_LIGHTS_VERTEX", "_CLEARCOAT_ON", "_SHADOWS_SOFT_HIGH" })
            {
                Assert.IsTrue(stripperSrc.Contains($"\"{kw}\""), $"GridroamShaderVariantStripper must strip unused mobile keyword: {kw}");
            }

            string crewSrc = File.ReadAllText("Assets/GRIDROAM/Scripts/Agro/AgroConstructionCrew.cs");
            Assert.IsFalse(crewSrc.Contains("using System.Linq;"), "AgroConstructionCrew must not use LINQ in runtime budget rebalancing");
        }
    }
}
#endif
