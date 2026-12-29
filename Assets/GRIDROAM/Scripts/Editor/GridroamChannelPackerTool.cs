#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>
    /// Packs PBR source maps into Mobile 3-Texture MAES (R=Metallic, G=AO, B=Emission, A=Smoothness=1-Roughness)
    /// Linear ASTC 6x6 textures, and builds/maintains the centralized reusable GRIDROAM Mobile PBR Material Library
    /// under Assets/GRIDROAM/Art/Materials/MobilePBR/.
    /// </summary>
    public static class GridroamChannelPackerTool
    {
        public const string MobilePbrShaderName = "GRIDROAM/MobilePBR";
        public const string TexturesRoot = "Assets/GRIDROAM/Art/Textures";
        public const string ThemeTexturesRoot = "Assets/GRIDROAM/Resources/OurWorldTheme/Textures";
        public const string LibraryRoot = "Assets/GRIDROAM/Art/Materials/MobilePBR";
        public const string PackedMasksRoot = "Assets/GRIDROAM/Art/Textures/PackedMAES";

        public sealed class MaterialSpec
        {
            public string FileName;
            public string Category;
            public Color BaseColor;
            public string BaseMapPath;
            public string BumpMapPath;
            public string PackSourceFolder; // ambientCG folder under Art/Textures for MAES packing
            public float Metallic;
            public float Smoothness;
            public float BumpScale;
            public float OcclusionStrength;
            public float Porosity;
            public float WearStrength;
            public bool Clearcoat;
            public float ClearcoatMask;
            public float ClearcoatSmoothness;
            public bool Emissive;
            public Color EmissionColor;
            public float EmissionNightBoost;
            public Vector2 Tiling;
        }

        [MenuItem("GRIDROAM/Realism/Pack MAES Maps & Build Mobile PBR Material Library")]
        public static void BuildAllMenu()
        {
            int packedCount = PackAllSourceSets();
            int matCount = BuildMaterialLibrary();
            int roadInfra = BuildBakedRoadInfraResources();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[GridroamChannelPackerTool] Packed {packedCount} MAES maps, synced {matCount} Mobile PBR materials, and built {roadInfra} Cycles-baked road infra materials.");
        }

        [MenuItem("GRIDROAM/Realism/Build Baked Road Infra Resources")]
        public static int BuildBakedRoadInfraResources()
        {
            Shader shader = Shader.Find(MobilePbrShaderName);
            if (shader == null) return 0;

            const string resDir = "Assets/GRIDROAM/Resources/RoadInfra";
            const string texDir = "Assets/GRIDROAM/Art/Textures/BakedRoadInfra";
            Directory.CreateDirectory(resDir);

            // Ensure runtime-loadable copies of the low-poly Cycles-baked FBX meshes exist in Resources/RoadInfra
            string[] fbxNames = { "Street_ManholeCover.fbx", "Street_StormDrain.fbx" };
            for (int i = 0; i < fbxNames.Length; i++)
            {
                string src = $"Assets/GRIDROAM/Art/Models/Blender/{fbxNames[i]}";
                string dst = $"{resDir}/{fbxNames[i]}";
                if (File.Exists(src))
                {
                    File.Copy(src, dst, overwrite: true);
                    AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
                }
            }

            var defs = new[]
            {
                ("M_PBR_ManholeCover", "Street_Manhole_Albedo.png", "Street_Manhole_Normal.png", "Street_Manhole_MAES.png", 1.15f, 0.25f),
                ("M_PBR_StormDrain",   "Street_StormDrain_Albedo.png", "Street_StormDrain_Normal.png", "Street_StormDrain_MAES.png", 1.25f, 0.30f),
            };

            int created = 0;
            for (int i = 0; i < defs.Length; i++)
            {
                var (matName, alb, nrm, maes, bumpScale, porosity) = defs[i];
                string matPath = $"{resDir}/{matName}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader) { name = matName };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = shader;
                }

                Texture2D albTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{alb}");
                Texture2D nrmTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{nrm}");
                Texture2D maesTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{maes}");

                mat.SetTexture("_BaseMap", albTex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetTexture("_BumpMap", nrmTex);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.SetFloat("_UseNormalMap", nrmTex != null ? 1f : 0f);
                SetKw(mat, "_NORMALMAP", nrmTex != null);

                mat.SetTexture("_MaskMap", maesTex);
                mat.SetFloat("_UseMaskMap", maesTex != null ? 1f : 0f);
                SetKw(mat, "_MASKMAP", maesTex != null);

                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", 1.0f);
                mat.SetFloat("_OcclusionStrength", 0.92f);
                mat.SetFloat("_UseWeathering", 1f);
                mat.SetFloat("_Porosity", porosity);
                mat.SetFloat("_WearStrength", 0.06f);
                SetKw(mat, "_WEATHERING_ON", true);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                created++;
            }

            AssetDatabase.SaveAssets();
            return created;
        }

        [MenuItem("GRIDROAM/Realism/Migrate Legacy Opaque Materials to MobilePBR")]
        public static void MigrateLegacyMaterialsMenu()
        {
            int migrated = MigrateLegacyMaterialsToMobilePbr();
            Debug.Log($"[GridroamChannelPackerTool] Migrated {migrated} legacy opaque materials in-place to GRIDROAM/MobilePBR (GUIDs preserved).");
        }

        /// <summary>
        /// Upgrades eligible opaque URP/Lit materials under Assets/GRIDROAM/Art/Materials/ in-place
        /// to GRIDROAM/MobilePBR with packed MAES masks, physically calibrated PBR parameters,
        /// rain wetness, automotive clearcoat, GPU Instancing, and 3-tier Shader LODs.
        /// Preserves every asset path, .meta GUID, Albedo texture, UV tiling/offset, tint, normal map, and emission.
        /// </summary>
        public static int MigrateLegacyMaterialsToMobilePbr()
        {
            Shader mobilePbr = Shader.Find(MobilePbrShaderName);
            if (mobilePbr == null)
            {
                Debug.LogError($"[GridroamChannelPackerTool] Missing shader {MobilePbrShaderName}.");
                return 0;
            }

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/GRIDROAM/Art/Materials" });
            int count = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (path.Contains("/MobilePBR/")) continue;

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;

                string shaderName = mat.shader.name;
                bool isUrpLit = shaderName == "Universal Render Pipeline/Lit";
                bool alreadyMigrated = shaderName == MobilePbrShaderName;
                if (!isUrpLit && !alreadyMigrated) continue;

                string fileName = Path.GetFileNameWithoutExtension(path);
                string key = fileName.ToLowerInvariant();
                if (key.Contains("water") || key.Contains("sea_") || key.Contains("weather_")) continue;

                if (isUrpLit)
                {
                    if ((mat.HasProperty("_Surface") && mat.GetFloat("_Surface") >= 0.5f) ||
                        mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"))
                    {
                        continue;
                    }
                }

                // Snapshot existing visual properties BEFORE changing shader
                Texture baseTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                Vector2 baseScale = mat.HasProperty("_BaseMap") ? mat.GetTextureScale("_BaseMap") : Vector2.one;
                Vector2 baseOffset = mat.HasProperty("_BaseMap") ? mat.GetTextureOffset("_BaseMap") : Vector2.zero;
                Color baseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                Texture bumpTex = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                float bumpScale = mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 1f;
                float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                float smoothness = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.42f;
                float cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;
                bool alphaClip = mat.IsKeywordEnabled("_ALPHATEST_ON") || (mat.HasProperty("_AlphaClip") && mat.GetFloat("_AlphaClip") > 0.5f);
                float cull = mat.HasProperty("_Cull") ? mat.GetFloat("_Cull") : 2f;
                Color emissionColor = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
                bool hasEmission = mat.IsKeywordEnabled("_EMISSION") || mat.IsKeywordEnabled("_EMISSION_ON") ||
                                   (emissionColor.maxColorComponent > 0.01f);

                // Switch shader in-place (preserves .mat asset & .meta GUID!)
                mat.shader = mobilePbr;
                mat.SetTexture("_BaseMap", baseTex);
                mat.SetTextureScale("_BaseMap", baseScale);
                mat.SetTextureOffset("_BaseMap", baseOffset);
                mat.SetColor("_BaseColor", baseColor);
                mat.SetFloat("_Cutoff", cutoff);
                mat.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
                SetKw(mat, "_ALPHATEST_ON", alphaClip);
                mat.SetFloat("_Cull", cull);

                // Classify material into physical PBR profile & optional packed MAES mask
                string maesSet = null;
                string fallbackNormalPath = null;
                float porosity = 0.35f;
                float wear = 0.07f;
                float occlusionStrength = 0.85f;
                bool useClearcoat = false;
                float clearcoatMask = 0f;
                float clearcoatSmooth = 0.92f;
                bool useWeathering = true;
                float nightEmissionBoost = 1.0f;

                if (key.Contains("car_") || key.Contains("sedan_body") || key.Contains("tramred") || key.Contains("brake_caliper"))
                {
                    metallic = key.Contains("caliper") ? 0.35f : Mathf.Max(metallic, 0.48f);
                    smoothness = 0.84f;
                    useClearcoat = true;
                    clearcoatMask = 0.88f;
                    clearcoatSmooth = 0.94f;
                    porosity = 0.05f;
                    wear = 0.02f;
                }
                else if (key.Contains("chrome") || key.Contains("brass") || key.Contains("gold"))
                {
                    metallic = 0.95f;
                    smoothness = 0.90f;
                    porosity = 0.05f;
                    wear = 0.03f;
                }
                else if (key.Contains("glass"))
                {
                    metallic = 0.08f;
                    smoothness = 0.94f;
                    useClearcoat = true;
                    clearcoatMask = 0.70f;
                    clearcoatSmooth = 0.96f;
                    porosity = 0.04f;
                    wear = 0.02f;
                }
                else if (key.Contains("galvanized") || key.Contains("roofmetal") || key.Contains("bridgesteel") ||
                         key.Contains("gantry") || key.Contains("rust") || key.Contains("container") ||
                         key.Contains("leadroof") || key.Contains("metal_trash") || key.Contains("barrel") || key.Contains("hydrant"))
                {
                    maesSet = "CorrugatedSteel005";
                    metallic = key.Contains("rust") ? 0.58f : Mathf.Max(metallic, 0.82f);
                    smoothness = key.Contains("rust") ? 0.55f : 0.78f;
                    porosity = 0.16f;
                    wear = 0.10f;
                }
                else if (key.Contains("brick"))
                {
                    maesSet = "Bricks059";
                    fallbackNormalPath = $"{ThemeTexturesRoot}/ph_brick_normal.png";
                    metallic = 0f;
                    smoothness = 0.90f;
                    porosity = 0.62f;
                    wear = 0.09f;
                }
                else if (key.Contains("plaster") || key.Contains("apartment") || key.Contains("facade") ||
                         key.Contains("walls") || key.Contains("interiorpaint"))
                {
                    maesSet = "Plaster003";
                    fallbackNormalPath = $"{ThemeTexturesRoot}/ph_plaster_normal.png";
                    metallic = 0f;
                    smoothness = 0.88f;
                    porosity = key.Contains("interior") ? 0.15f : 0.52f;
                    wear = key.Contains("interior") ? 0.04f : 0.09f;
                }
                else if (key.Contains("kilitparke") || key.Contains("paving") || key.Contains("cobble"))
                {
                    maesSet = "PavingStones070";
                    fallbackNormalPath = $"{ThemeTexturesRoot}/ph_cobblestone_normal.png";
                    metallic = 0f;
                    smoothness = 0.92f;
                    porosity = 0.58f;
                    wear = 0.09f;
                }
                else if (key.Contains("asphalt") || key.Contains("ground_urban") || key.Contains("road"))
                {
                    maesSet = "Asphalt012";
                    fallbackNormalPath = $"{ThemeTexturesRoot}/hamidiye_asphalt_normal.png";
                    metallic = 0f;
                    smoothness = 0.92f;
                    porosity = 0.68f;
                    wear = 0.10f;
                }
                else if (key.Contains("concrete") || key.Contains("sidewalk") || key.Contains("dock") || key.Contains("barrier"))
                {
                    maesSet = "Concrete034";
                    fallbackNormalPath = $"{ThemeTexturesRoot}/ph_plaster_normal.png";
                    metallic = 0f;
                    smoothness = 0.88f;
                    porosity = 0.56f;
                    wear = 0.10f;
                }
                else if (key.Contains("rooftile"))
                {
                    maesSet = "RoofingTiles006";
                    fallbackNormalPath = $"{ThemeTexturesRoot}/ph_rooftiles_normal.png";
                    metallic = 0f;
                    smoothness = 0.88f;
                    porosity = 0.35f;
                    wear = 0.08f;
                }
                else if (key.Contains("rock") || key.Contains("cliff") || key.Contains("travertine") || key.Contains("stone"))
                {
                    maesSet = "Rock030";
                    metallic = 0f;
                    smoothness = key.Contains("travertine") ? 0.95f : 0.86f;
                    porosity = 0.45f;
                    wear = 0.08f;
                }
                else if (key.Contains("earth") || key.Contains("soil"))
                {
                    maesSet = "Ground037";
                    metallic = 0f;
                    smoothness = 0.80f;
                    porosity = 0.70f;
                    wear = 0.10f;
                }
                else if (key.Contains("foliage") || key.Contains("hedge") || key.Contains("grass") || key.Contains("meshgreen"))
                {
                    maesSet = "Grass001";
                    metallic = 0f;
                    smoothness = 0.82f;
                    porosity = 0.48f;
                    wear = 0.08f;
                }
                else if (key.Contains("rubber") || key.Contains("tyre") || key.Contains("shoesole"))
                {
                    metallic = 0f;
                    smoothness = 0.24f;
                    porosity = 0.35f;
                    wear = 0.07f;
                }
                else if (key.Contains("wood") || key.Contains("bark") || key.Contains("furniture") || key.Contains("door"))
                {
                    fallbackNormalPath = key.Contains("bark") ? $"{ThemeTexturesRoot}/bark_tree_normal.png" : $"{ThemeTexturesRoot}/ph_woodplanks_normal.png";
                    metallic = 0f;
                    smoothness = key.Contains("bark") ? 0.18f : 0.36f;
                    porosity = 0.48f;
                    wear = 0.07f;
                }
                else if (key.Contains("fabric") || key.Contains("awning") || key.Contains("curtain") ||
                         key.Contains("pants") || key.Contains("shirt") || key.Contains("undershirt"))
                {
                    metallic = 0f;
                    smoothness = 0.15f;
                    porosity = 0.60f;
                    wear = 0.05f;
                }
                else if (key.Contains("char_skin") || key.Contains("char_lips"))
                {
                    metallic = 0f;
                    smoothness = key.Contains("lips") ? 0.44f : 0.34f;
                    porosity = 0.10f;
                    wear = 0.02f;
                    useWeathering = false;
                }
                else if (key.Contains("char_eye"))
                {
                    metallic = 0f;
                    smoothness = 0.92f;
                    useClearcoat = true;
                    clearcoatMask = 0.65f;
                    clearcoatSmooth = 0.96f;
                    porosity = 0f;
                    wear = 0f;
                    useWeathering = false;
                }
                else if (key.Contains("char_hair"))
                {
                    metallic = 0f;
                    smoothness = 0.42f;
                    porosity = 0.20f;
                    wear = 0.03f;
                    useWeathering = false;
                }
                else if (key.Contains("char_belt") || key.Contains("char_shoes"))
                {
                    metallic = 0f;
                    smoothness = 0.48f;
                    porosity = 0.22f;
                    wear = 0.06f;
                }
                else if (key.Contains("can_") || key.Contains("paintcan") || key.Contains("sign") || key.Contains("pvc"))
                {
                    metallic = key.Contains("can_") ? 0.72f : 0.05f;
                    smoothness = 0.74f;
                    porosity = 0.08f;
                    wear = 0.04f;
                }
                else if (key.Contains("window_lit") || key.Contains("streetlamp_glow"))
                {
                    hasEmission = true;
                    if (emissionColor.maxColorComponent <= 0.01f)
                        emissionColor = baseColor * 1.4f;
                    nightEmissionBoost = 1.65f;
                    useWeathering = false;
                    metallic = 0f;
                    smoothness = 0.80f;
                }
                else if (key.Contains("taillight") || key.Contains("reverselight") || key.Contains("trafficlight") ||
                         key.Contains("beacon") || key.Contains("ringteal") || key.Contains("flood_lights"))
                {
                    nightEmissionBoost = 1.0f; // runtime scripts control intensity directly
                    useWeathering = false;
                    smoothness = Mathf.Max(smoothness, 0.75f);
                }

                // Bind Normal Map (preserve existing or assign matched fallback only when mesh has texture/surface)
                if (bumpTex == null && !string.IsNullOrEmpty(fallbackNormalPath) && baseTex != null)
                {
                    bumpTex = AssetDatabase.LoadAssetAtPath<Texture2D>(fallbackNormalPath);
                    bumpScale = 0.75f;
                }
                if (bumpTex != null)
                {
                    mat.SetTexture("_BumpMap", bumpTex);
                    mat.SetFloat("_BumpScale", Mathf.Clamp(bumpScale, 0.25f, 1.35f));
                    mat.SetFloat("_UseNormalMap", 1f);
                    SetKw(mat, "_NORMALMAP", true);
                }
                else
                {
                    mat.SetTexture("_BumpMap", null);
                    mat.SetFloat("_UseNormalMap", 0f);
                    SetKw(mat, "_NORMALMAP", false);
                }

                // Bind Packed MAES Mask (skip on pure emissive bulbs so B channel doesn't attenuate glow)
                Texture2D maesTex = (!hasEmission && !string.IsNullOrEmpty(maesSet))
                    ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{PackedMasksRoot}/{maesSet}_MAES.png")
                    : null;
                if (maesTex != null)
                {
                    mat.SetTexture("_MaskMap", maesTex);
                    mat.SetFloat("_UseMaskMap", 1f);
                    SetKw(mat, "_MASKMAP", true);
                }
                else
                {
                    mat.SetTexture("_MaskMap", null);
                    mat.SetFloat("_UseMaskMap", 0f);
                    SetKw(mat, "_MASKMAP", false);
                }

                mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
                mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
                mat.SetFloat("_OcclusionStrength", occlusionStrength);

                mat.SetColor("_EmissionColor", emissionColor);
                mat.SetFloat("_UseEmission", hasEmission ? 1f : 0f);
                mat.SetFloat("_EmissionNightBoost", nightEmissionBoost);
                SetKw(mat, "_EMISSION_ON", hasEmission);
                SetKw(mat, "_EMISSION", hasEmission);

                mat.SetFloat("_UseClearcoat", useClearcoat ? 1f : 0f);
                mat.SetFloat("_ClearCoatMask", clearcoatMask);
                mat.SetFloat("_ClearCoatSmoothness", clearcoatSmooth);
                SetKw(mat, "_CLEARCOAT_ON", useClearcoat);

                mat.SetFloat("_UseWeathering", useWeathering ? 1f : 0f);
                mat.SetFloat("_Porosity", porosity);
                mat.SetFloat("_WearStrength", wear);
                SetKw(mat, "_WEATHERING_ON", useWeathering);

                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                count++;
            }

            AssetDatabase.SaveAssets();
            return count;
        }

        private static void SetKw(Material mat, string kw, bool on)
        {
            if (on) mat.EnableKeyword(kw);
            else mat.DisableKeyword(kw);
        }

        public static int PackAllSourceSets()
        {
            Directory.CreateDirectory(PackedMasksRoot);
            string[] sets =
            {
                "Asphalt012",
                "Bricks059",
                "Concrete034",
                "CorrugatedSteel005",
                "Facade005",
                "Facade006",
                "Facade018A",
                "Grass001",
                "Ground037",
                "PavingStones070",
                "Plaster003",
                "Rock030",
                "RoofingTiles006"
            };

            int count = 0;
            for (int i = 0; i < sets.Length; i++)
            {
                Texture2D tex = EnsureMaesMap(sets[i], maxResolution: 512);
                if (tex != null) count++;
            }
            return count;
        }

        /// <summary>
        /// Packs R=Metallic, G=AmbientOcclusion, B=Emission(0), A=1-Roughness into a Linear 512px ASTC 6x6 texture.
        /// Capped at 512px to keep total packed mask footprint under ~2.2 MB across all 13 sets (Google Play 200 MB safe).
        /// </summary>
        public static Texture2D EnsureMaesMap(string setName, int maxResolution = 512)
        {
            string setDir = $"{TexturesRoot}/{setName}";
            if (!Directory.Exists(setDir)) return null;

            string roughPath = FindMatchingFile(setDir, "_Roughness");
            if (string.IsNullOrEmpty(roughPath)) return null;

            string metalPath = FindMatchingFile(setDir, "_Metalness");
            string aoPath = FindMatchingFile(setDir, "_AmbientOcclusion");

            Directory.CreateDirectory(PackedMasksRoot);
            string outPath = $"{PackedMasksRoot}/{setName}_MAES.png";

            Texture2D roughTex = AssetDatabase.LoadAssetAtPath<Texture2D>(roughPath);
            if (roughTex == null) return null;
            Texture2D metalTex = !string.IsNullOrEmpty(metalPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(metalPath) : null;
            Texture2D aoTex = !string.IsNullOrEmpty(aoPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath) : null;

            int w = Mathf.Min(maxResolution, Mathf.ClosestPowerOfTwo(roughTex.width));
            int h = Mathf.Min(maxResolution, Mathf.ClosestPowerOfTwo(roughTex.height));
            w = Mathf.Clamp(w, 128, maxResolution);
            h = Mathf.Clamp(h, 128, maxResolution);

            Color[] roughPx = ReadPixelsLinear(roughTex, w, h);
            Color[] metalPx = metalTex != null ? ReadPixelsLinear(metalTex, w, h) : null;
            Color[] aoPx = aoTex != null ? ReadPixelsLinear(aoTex, w, h) : null;

            Color32[] packed = new Color32[w * h];
            for (int i = 0; i < packed.Length; i++)
            {
                byte r = metalPx != null ? (byte)Mathf.RoundToInt(Mathf.Clamp01(metalPx[i].r) * 255f) : (byte)0;
                byte g = aoPx != null ? (byte)Mathf.RoundToInt(Mathf.Clamp01(aoPx[i].r) * 255f) : (byte)255;
                byte b = 0;
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - roughPx[i].r) * 255f);
                packed[i] = new Color32(r, g, b, a);
            }

            Texture2D outTex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            byte[] png;
            try
            {
                outTex.SetPixels32(packed);
                outTex.Apply(false, false);
                png = outTex.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(outTex);
            }

            File.WriteAllBytes(outPath, png);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

            TextureImporter imp = AssetImporter.GetAtPath(outPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.mipmapEnabled = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = false;
                imp.maxTextureSize = maxResolution;
                ApplyMobileAstc(imp, "Android", TextureImporterFormat.ASTC_6x6, maxResolution);
                ApplyMobileAstc(imp, "iPhone", TextureImporterFormat.ASTC_6x6, maxResolution);
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        public static int BuildMaterialLibrary()
        {
            Shader shader = Shader.Find(MobilePbrShaderName);
            if (shader == null)
            {
                Debug.LogError($"[GridroamChannelPackerTool] Shader not found: {MobilePbrShaderName}");
                return 0;
            }

            Directory.CreateDirectory(LibraryRoot);
            List<MaterialSpec> specs = GetLibrarySpecs();
            int createdOrUpdated = 0;

            for (int i = 0; i < specs.Count; i++)
            {
                MaterialSpec spec = specs[i];
                string dir = $"{LibraryRoot}/{spec.Category}";
                Directory.CreateDirectory(dir);
                string assetPath = $"{dir}/{spec.FileName}.mat";

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, assetPath);
                }
                else
                {
                    mat.shader = shader;
                }

                mat.enableInstancing = true;
                mat.SetColor("_BaseColor", spec.BaseColor);
                mat.SetFloat("_Metallic", spec.Metallic);
                mat.SetFloat("_Smoothness", spec.Smoothness);
                mat.SetFloat("_BumpScale", spec.BumpScale);
                mat.SetFloat("_OcclusionStrength", spec.OcclusionStrength > 0f ? spec.OcclusionStrength : 0.85f);
                mat.SetFloat("_Porosity", spec.Porosity);
                mat.SetFloat("_WearStrength", spec.WearStrength);
                mat.SetFloat("_UseWeathering", 1f);
                mat.EnableKeyword("_WEATHERING_ON");

                Vector2 tiling = spec.Tiling.sqrMagnitude > 0.001f ? spec.Tiling : Vector2.one;
                if (!string.IsNullOrEmpty(spec.BaseMapPath))
                {
                    Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.BaseMapPath);
                    if (baseTex != null)
                    {
                        mat.SetTexture("_BaseMap", baseTex);
                        mat.SetTextureScale("_BaseMap", tiling);
                    }
                }

                if (!string.IsNullOrEmpty(spec.BumpMapPath))
                {
                    Texture2D bumpTex = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.BumpMapPath);
                    if (bumpTex != null)
                    {
                        mat.SetTexture("_BumpMap", bumpTex);
                        mat.SetFloat("_UseNormalMap", 1f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                }
                else
                {
                    mat.SetFloat("_UseNormalMap", 0f);
                    mat.DisableKeyword("_NORMALMAP");
                }

                if (!string.IsNullOrEmpty(spec.PackSourceFolder))
                {
                    string maesPath = $"{PackedMasksRoot}/{spec.PackSourceFolder}_MAES.png";
                    Texture2D maesTex = AssetDatabase.LoadAssetAtPath<Texture2D>(maesPath);
                    if (maesTex != null)
                    {
                        mat.SetTexture("_MaskMap", maesTex);
                        mat.SetFloat("_UseMaskMap", 1f);
                        mat.EnableKeyword("_MASKMAP");
                    }
                }
                else
                {
                    mat.SetFloat("_UseMaskMap", 0f);
                    mat.DisableKeyword("_MASKMAP");
                }

                if (spec.Clearcoat)
                {
                    mat.SetFloat("_UseClearcoat", 1f);
                    mat.SetFloat("_ClearCoatMask", spec.ClearcoatMask);
                    mat.SetFloat("_ClearCoatSmoothness", spec.ClearcoatSmoothness);
                    mat.EnableKeyword("_CLEARCOAT_ON");
                }
                else
                {
                    mat.SetFloat("_UseClearcoat", 0f);
                    mat.SetFloat("_ClearCoatMask", 0f);
                    mat.DisableKeyword("_CLEARCOAT_ON");
                }

                if (spec.Emissive)
                {
                    mat.SetFloat("_UseEmission", 1f);
                    mat.SetColor("_EmissionColor", spec.EmissionColor);
                    mat.SetFloat("_EmissionNightBoost", spec.EmissionNightBoost > 0f ? spec.EmissionNightBoost : 1.5f);
                    mat.EnableKeyword("_EMISSION_ON");
                }
                else
                {
                    mat.SetFloat("_UseEmission", 0f);
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.DisableKeyword("_EMISSION_ON");
                }

                EditorUtility.SetDirty(mat);
                createdOrUpdated++;
            }

            return createdOrUpdated;
        }

        public static List<MaterialSpec> GetLibrarySpecs()
        {
            return new List<MaterialSpec>
            {
                // ---- METALS ----
                new MaterialSpec { Category="Metals", FileName="M_PBR_BrushedAluminum", BaseColor=new Color(0.84f,0.86f,0.88f), Metallic=0.92f, Smoothness=0.68f, BumpScale=0.45f, Porosity=0.05f, WearStrength=0.05f, PackSourceFolder="CorrugatedSteel005", BumpMapPath=FindMatchingFile($"{TexturesRoot}/CorrugatedSteel005", "_NormalGL") },
                new MaterialSpec { Category="Metals", FileName="M_PBR_StainlessSteel",  BaseColor=new Color(0.80f,0.82f,0.84f), Metallic=0.96f, Smoothness=0.80f, BumpScale=0.25f, Porosity=0.04f, WearStrength=0.04f },
                new MaterialSpec { Category="Metals", FileName="M_PBR_PaintedMetal",    BaseColor=new Color(0.28f,0.34f,0.40f), Metallic=0.12f, Smoothness=0.62f, BumpScale=0.35f, Porosity=0.10f, WearStrength=0.08f, Clearcoat=true, ClearcoatMask=0.35f, ClearcoatSmoothness=0.82f },
                new MaterialSpec { Category="Metals", FileName="M_PBR_GalvanizedSteel", BaseColor=new Color(0.68f,0.70f,0.72f), Metallic=0.86f, Smoothness=0.52f, BumpScale=0.65f, Porosity=0.08f, WearStrength=0.10f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/CorrugatedSteel005", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/CorrugatedSteel005", "_NormalGL"), PackSourceFolder="CorrugatedSteel005" },
                new MaterialSpec { Category="Metals", FileName="M_PBR_Chrome",          BaseColor=new Color(0.92f,0.93f,0.95f), Metallic=1.00f, Smoothness=0.94f, BumpScale=0.10f, Porosity=0.02f, WearStrength=0.02f },
                new MaterialSpec { Category="Metals", FileName="M_PBR_WroughtIron",     BaseColor=new Color(0.18f,0.19f,0.20f), Metallic=0.82f, Smoothness=0.38f, BumpScale=0.60f, Porosity=0.12f, WearStrength=0.11f },
                new MaterialSpec { Category="Metals", FileName="M_PBR_WeatheredMetal",  BaseColor=new Color(0.46f,0.42f,0.38f), Metallic=0.65f, Smoothness=0.34f, BumpScale=0.80f, Porosity=0.22f, WearStrength=0.15f, BumpMapPath=FindMatchingFile($"{TexturesRoot}/CorrugatedSteel005", "_NormalGL"), PackSourceFolder="CorrugatedSteel005" },
                new MaterialSpec { Category="Metals", FileName="M_PBR_Copper",          BaseColor=new Color(0.84f,0.52f,0.36f), Metallic=0.94f, Smoothness=0.66f, BumpScale=0.30f, Porosity=0.06f, WearStrength=0.07f },

                // ---- CONSTRUCTION ----
                new MaterialSpec { Category="Construction", FileName="M_PBR_Concrete",     BaseColor=new Color(0.84f,0.83f,0.80f), Metallic=0.0f, Smoothness=0.38f, BumpScale=0.90f, Porosity=0.55f, WearStrength=0.10f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/Concrete034", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/Concrete034", "_NormalGL"), PackSourceFolder="Concrete034" },
                new MaterialSpec { Category="Construction", FileName="M_PBR_Plaster",      BaseColor=new Color(0.90f,0.86f,0.79f), Metallic=0.0f, Smoothness=0.28f, BumpScale=0.75f, Porosity=0.50f, WearStrength=0.11f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/Plaster003", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/Plaster003", "_NormalGL"), PackSourceFolder="Plaster003" },
                new MaterialSpec { Category="Construction", FileName="M_PBR_Brick",        BaseColor=new Color(0.86f,0.78f,0.72f), Metallic=0.0f, Smoothness=0.32f, BumpScale=1.05f, Porosity=0.60f, WearStrength=0.09f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/Bricks059", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/Bricks059", "_NormalGL"), PackSourceFolder="Bricks059" },
                new MaterialSpec { Category="Construction", FileName="M_PBR_NaturalStone", BaseColor=new Color(0.80f,0.78f,0.74f), Metallic=0.0f, Smoothness=0.35f, BumpScale=1.00f, Porosity=0.52f, WearStrength=0.10f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/Rock030", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/Rock030", "_NormalGL"), PackSourceFolder="Rock030" },
                new MaterialSpec { Category="Construction", FileName="M_PBR_Marble",       BaseColor=new Color(0.91f,0.89f,0.86f), Metallic=0.0f, Smoothness=0.76f, BumpScale=0.28f, Porosity=0.15f, WearStrength=0.04f, BaseMapPath=$"{TexturesRoot}/RealismPBR/Travertine_Color.png", BumpMapPath=$"{TexturesRoot}/RealismPBR/Travertine_NormalGL.png", Clearcoat=true, ClearcoatMask=0.45f, ClearcoatSmoothness=0.88f },
                new MaterialSpec { Category="Construction", FileName="M_PBR_Granite",      BaseColor=new Color(0.56f,0.57f,0.59f), Metallic=0.0f, Smoothness=0.54f, BumpScale=0.55f, Porosity=0.25f, WearStrength=0.06f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/Rock030", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/Rock030", "_NormalGL") },
                new MaterialSpec { Category="Construction", FileName="M_PBR_CeramicTiles", BaseColor=new Color(0.88f,0.87f,0.84f), Metallic=0.0f, Smoothness=0.72f, BumpScale=0.65f, Porosity=0.12f, WearStrength=0.04f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/RoofingTiles006", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/RoofingTiles006", "_NormalGL"), PackSourceFolder="RoofingTiles006" },
                new MaterialSpec { Category="Construction", FileName="M_PBR_Asphalt",      BaseColor=new Color(0.76f,0.76f,0.78f), Metallic=0.0f, Smoothness=0.36f, BumpScale=1.10f, Porosity=0.68f, WearStrength=0.12f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/Asphalt012", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/Asphalt012", "_NormalGL"), PackSourceFolder="Asphalt012" },
                new MaterialSpec { Category="Construction", FileName="M_PBR_PavingStones", BaseColor=new Color(0.82f,0.80f,0.77f), Metallic=0.0f, Smoothness=0.42f, BumpScale=1.00f, Porosity=0.58f, WearStrength=0.10f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/PavingStones070", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/PavingStones070", "_NormalGL"), PackSourceFolder="PavingStones070" },

                // ---- ORGANIC ----
                new MaterialSpec { Category="Organic", FileName="M_PBR_NaturalWood", BaseColor=new Color(0.86f,0.80f,0.72f), Metallic=0.0f, Smoothness=0.34f, BumpScale=0.80f, Porosity=0.48f, WearStrength=0.08f, BaseMapPath=$"{TexturesRoot}/RealismPBR/TeakWood_Color.png", BumpMapPath=$"{TexturesRoot}/RealismPBR/TeakWood_NormalGL.png" },
                new MaterialSpec { Category="Organic", FileName="M_PBR_PaintedWood", BaseColor=new Color(0.76f,0.72f,0.64f), Metallic=0.0f, Smoothness=0.44f, BumpScale=0.55f, Porosity=0.30f, WearStrength=0.09f, BumpMapPath=$"{TexturesRoot}/RealismPBR/TeakWood_NormalGL.png" },
                new MaterialSpec { Category="Organic", FileName="M_PBR_Leather",     BaseColor=new Color(0.32f,0.22f,0.16f), Metallic=0.0f, Smoothness=0.48f, BumpScale=0.55f, Porosity=0.22f, WearStrength=0.06f },
                new MaterialSpec { Category="Organic", FileName="M_PBR_Fabric",      BaseColor=new Color(0.78f,0.75f,0.70f), Metallic=0.0f, Smoothness=0.14f, BumpScale=0.70f, Porosity=0.62f, WearStrength=0.07f, BaseMapPath=$"{TexturesRoot}/RealismPBR/Cotton_Color.png", BumpMapPath=$"{TexturesRoot}/RealismPBR/Cotton_NormalGL.png" },
                new MaterialSpec { Category="Organic", FileName="M_PBR_Carpet",      BaseColor=new Color(0.55f,0.46f,0.38f), Metallic=0.0f, Smoothness=0.08f, BumpScale=0.85f, Porosity=0.65f, WearStrength=0.06f, BaseMapPath=$"{TexturesRoot}/RealismPBR/Denim_Color.png", BumpMapPath=$"{TexturesRoot}/RealismPBR/Denim_NormalGL.png" },
                new MaterialSpec { Category="Organic", FileName="M_PBR_Soil",        BaseColor=new Color(0.74f,0.66f,0.58f), Metallic=0.0f, Smoothness=0.18f, BumpScale=1.05f, Porosity=0.70f, WearStrength=0.10f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/Ground037", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/Ground037", "_NormalGL"), PackSourceFolder="Ground037" },
                new MaterialSpec { Category="Organic", FileName="M_PBR_Grass",       BaseColor=new Color(0.76f,0.82f,0.68f), Metallic=0.0f, Smoothness=0.22f, BumpScale=0.85f, Porosity=0.45f, WearStrength=0.09f, BaseMapPath=FindMatchingFile($"{TexturesRoot}/Grass001", "_Color"), BumpMapPath=FindMatchingFile($"{TexturesRoot}/Grass001", "_NormalGL"), PackSourceFolder="Grass001" },
                new MaterialSpec { Category="Organic", FileName="M_PBR_TreeBark",    BaseColor=new Color(0.76f,0.70f,0.64f), Metallic=0.0f, Smoothness=0.16f, BumpScale=1.10f, Porosity=0.58f, WearStrength=0.09f, BaseMapPath=$"{ThemeTexturesRoot}/bark_tree_albedo.png", BumpMapPath=$"{ThemeTexturesRoot}/bark_tree_normal.png" },

                // ---- MANUFACTURED ----
                new MaterialSpec { Category="Manufactured", FileName="M_PBR_Rubber",            BaseColor=new Color(0.14f,0.14f,0.15f), Metallic=0.0f, Smoothness=0.24f, BumpScale=0.70f, Porosity=0.35f, WearStrength=0.06f },
                new MaterialSpec { Category="Manufactured", FileName="M_PBR_MattePlastic",      BaseColor=new Color(0.24f,0.25f,0.27f), Metallic=0.0f, Smoothness=0.36f, BumpScale=0.25f, Porosity=0.12f, WearStrength=0.05f },
                new MaterialSpec { Category="Manufactured", FileName="M_PBR_GlossyPlastic",     BaseColor=new Color(0.84f,0.86f,0.88f), Metallic=0.0f, Smoothness=0.78f, BumpScale=0.10f, Porosity=0.06f, WearStrength=0.03f },
                new MaterialSpec { Category="Manufactured", FileName="M_PBR_CarbonFiber",       BaseColor=new Color(0.16f,0.17f,0.19f), Metallic=0.15f, Smoothness=0.74f, BumpScale=0.45f, Porosity=0.05f, WearStrength=0.03f, Clearcoat=true, ClearcoatMask=0.65f, ClearcoatSmoothness=0.90f },
                new MaterialSpec { Category="Manufactured", FileName="M_PBR_AutomotivePaint",   BaseColor=new Color(0.14f,0.24f,0.38f), Metallic=0.55f, Smoothness=0.84f, BumpScale=0.10f, Porosity=0.04f, WearStrength=0.02f, Clearcoat=true, ClearcoatMask=0.92f, ClearcoatSmoothness=0.95f },
                new MaterialSpec { Category="Manufactured", FileName="M_PBR_ArchitecturalGlass",BaseColor=new Color(0.18f,0.25f,0.30f), Metallic=0.08f, Smoothness=0.94f, BumpScale=0.05f, Porosity=0.02f, WearStrength=0.02f, Clearcoat=true, ClearcoatMask=0.70f, ClearcoatSmoothness=0.96f },
                new MaterialSpec { Category="Manufactured", FileName="M_PBR_Acrylic",           BaseColor=new Color(0.86f,0.88f,0.90f), Metallic=0.0f, Smoothness=0.86f, BumpScale=0.05f, Porosity=0.03f, WearStrength=0.02f },
                new MaterialSpec { Category="Manufactured", FileName="M_PBR_ElectronicDisplay", BaseColor=new Color(0.06f,0.08f,0.10f), Metallic=0.05f, Smoothness=0.88f, BumpScale=0.05f, Porosity=0.02f, WearStrength=0.01f, Emissive=true, EmissionColor=new Color(0.45f,0.78f,1.05f), EmissionNightBoost=1.9f },
            };
        }

        private static string FindMatchingFile(string dir, string token)
        {
            if (!Directory.Exists(dir)) return null;
            string[] files = Directory.GetFiles(dir, "*.png");
            for (int i = 0; i < files.Length; i++)
            {
                string f = files[i].Replace('\\', '/');
                if (Path.GetFileName(f).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return f;
            }
            files = Directory.GetFiles(dir, "*.jpg");
            for (int i = 0; i < files.Length; i++)
            {
                string f = files[i].Replace('\\', '/');
                if (Path.GetFileName(f).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return f;
            }
            return null;
        }

        private static Color[] ReadPixelsLinear(Texture2D source, int width, int height)
        {
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture prev = RenderTexture.active;
            Texture2D tmp = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                tmp.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tmp.Apply(false, false);
                return tmp.GetPixels();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(tmp);
            }
        }

        private static void ApplyMobileAstc(TextureImporter importer, string platform, TextureImporterFormat format, int maxSize)
        {
            TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
            settings.overridden = true;
            settings.maxTextureSize = maxSize;
            settings.format = format;
            settings.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(settings);
        }
    }
}
#endif
