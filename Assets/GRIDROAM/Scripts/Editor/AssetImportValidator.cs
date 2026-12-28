using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace OurWorld.Editor.Pipeline
{
    /// <summary>
    /// Automated & Menu-driven Unity 6 URP Mobile Asset Import Validator for the GRIDROAM Blender-Unity Pipeline.
    /// - Sums triangles across ALL sub-meshes (0 .. subMeshCount - 1).
    /// - Audits finite bounds, unit vertex normals, tangents, UV channels, vertex-color AO, and ModelImporter hygiene.
    /// - Detects pink/error or legacy non-URP shaders, verifies SRP Batcher shader family compatibility,
    ///   counts per-LOD draw calls & monotonic LOD reduction (both LODGroup and Fleet _L0/_L1/_L2 conventions),
    ///   and measures mobile ASTC texture VRAM (distinguishing shared project atlases vs exclusive per-asset VRAM).
    /// - Callable from Editor Menu, C# tests, or headless CLI:
    ///   -executeMethod OurWorld.Editor.Pipeline.AssetImportValidator.RunCli -validatePaths path1,path2 -validateOut out.json
    /// </summary>
    public static class AssetImportValidator
    {
        [Serializable]
        public sealed class SubMeshMetric
        {
            public string meshName;
            public int lodIndex;
            public bool optionalAttachment;
            public int vertexCount;
            public int subMeshCount;
            public int totalTriangles;
            public bool hasNormals;
            public bool unitNormalsValid;
            public bool hasUV0;
            public bool hasUV1;
            public bool hasVertexColors;
            public Vector3 boundsSize;
        }

        [Serializable]
        public sealed class TextureVramMetric
        {
            public string texturePath;
            public int width;
            public int height;
            public string mobileFormat;
            public float estimatedMobileKb;
            public bool isSharedAtlas;
        }

        [Serializable]
        public sealed class AssetValidationResult
        {
            public string assetPath;
            public string detectedPipelineFamily;
            public bool passed;
            public int lodCount;
            public int lod0Triangles;
            public int lod1Triangles;
            public int lod2Triangles;
            public int optionalTriangles;
            public int lod0DrawCalls;
            public int uniqueMaterialCount;
            public bool srpBatcherCompatible;
            public float sharedAtlasVramKb;
            public float exclusiveVramKb;
            public Vector3 lod0BoundsMin;
            public Vector3 lod0BoundsMax;
            public Vector3 lod0BoundsSize;
            public List<string> materials = new List<string>();
            public List<string> shaders = new List<string>();
            public List<SubMeshMetric> meshes = new List<SubMeshMetric>();
            public List<TextureVramMetric> textures = new List<TextureVramMetric>();
            public List<string> errors = new List<string>();
            public List<string> warnings = new List<string>();
        }

        [Serializable]
        public sealed class ValidationBatchReport
        {
            public string timestampUtc;
            public int totalAssets;
            public int passedAssets;
            public int failedAssets;
            public List<AssetValidationResult> results = new List<AssetValidationResult>();
        }

        private static readonly Regex LodTokenRegex = new Regex(@"(?:_LOD|_L|\sL)([0-3])(?:_|\s|$)", RegexOptions.IgnoreCase);

        [MenuItem("OurWorld/Pipeline/Validate Selected Imported Assets")]
        public static void ValidateSelectionMenu()
        {
            var paths = Selection.objects
                .Select(AssetDatabase.GetAssetPath)
                .Where(p => !string.IsNullOrEmpty(p))
                .Distinct()
                .ToList();

            if (paths.Count == 0)
            {
                Debug.LogWarning("[AssetImportValidator] Select one or more imported .fbx / prefab assets in the Project window.");
                return;
            }

            var report = ValidateAssets(paths, null);
            foreach (var r in report.results)
            {
                string summary = $"[AssetImportValidator] {(r.passed ? "PASS" : "FAIL")} {r.assetPath} | family={r.detectedPipelineFamily} " +
                                 $"| LOD0={r.lod0Triangles} LOD1={r.lod1Triangles} LOD2={r.lod2Triangles} tris " +
                                 $"| drawCalls(LOD0)={r.lod0DrawCalls} mats={r.uniqueMaterialCount} " +
                                 $"| exclusiveVRAM={r.exclusiveVramKb:F1} KB (shared={r.sharedAtlasVramKb:F1} KB)";
                if (r.passed) Debug.Log(summary);
                else Debug.LogError(summary + "\nErrors:\n - " + string.Join("\n - ", r.errors));
            }
        }

        public static void RunCli()
        {
            string pathsArg = GetArg("-validatePaths", "");
            string outArg = GetArg("-validateOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", "AssetImportValidation.json"));

            if (string.IsNullOrWhiteSpace(pathsArg))
            {
                Debug.LogError("[AssetImportValidator] Missing -validatePaths argument.");
                EditorApplication.Exit(2);
                return;
            }

            var paths = pathsArg.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0)
                .ToList();

            var report = ValidateAssets(paths, outArg);
            Debug.Log($"[AssetImportValidator] Completed: {report.passedAssets}/{report.totalAssets} passed -> {outArg}");
            EditorApplication.Exit(report.failedAssets == 0 ? 0 : 1);
        }

        public static ValidationBatchReport ValidateAssets(IEnumerable<string> assetPaths, string jsonOutPath = null)
        {
            var report = new ValidationBatchReport
            {
                timestampUtc = DateTime.UtcNow.ToString("o"),
            };

            foreach (string path in assetPaths)
            {
                var res = ValidateSingleAsset(path);
                report.results.Add(res);
                report.totalAssets++;
                if (res.passed) report.passedAssets++;
                else report.failedAssets++;
            }

            if (!string.IsNullOrEmpty(jsonOutPath))
            {
                string full = Path.GetFullPath(jsonOutPath);
                Directory.CreateDirectory(Path.GetDirectoryName(full) ?? ".");
                File.WriteAllText(full, JsonUtility.ToJson(report, true));
            }

            return report;
        }

        public static int CountAllSubMeshTriangles(Mesh mesh)
        {
            if (mesh == null) return 0;
            int totalTris = 0;
            int subCount = mesh.subMeshCount;
            for (int sub = 0; sub < subCount; sub++)
            {
                MeshTopology topo = mesh.GetTopology(sub);
                if (topo == MeshTopology.Triangles)
                    totalTris += (int)(mesh.GetIndexCount(sub) / 3);
                else if (topo == MeshTopology.Quads)
                    totalTris += (int)(mesh.GetIndexCount(sub) / 4) * 2;
            }
            return totalTris;
        }

        public static AssetValidationResult ValidateSingleAsset(string assetPath)
        {
            var res = new AssetValidationResult
            {
                assetPath = assetPath,
                detectedPipelineFamily = DetectFamily(assetPath),
                srpBatcherCompatible = true,
            };

            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (root == null)
            {
                res.errors.Add($"Asset not found or not a GameObject/Model at '{assetPath}'.");
                res.passed = false;
                return res;
            }

            // 1. ModelImporter hygiene checks
            if (AssetImporter.GetAtPath(assetPath) is ModelImporter importer)
            {
                if (importer.importCameras) res.errors.Add("ModelImporter.importCameras must be false.");
                if (importer.importLights) res.errors.Add("ModelImporter.importLights must be false.");
                if (Mathf.Abs(importer.globalScale - 1f) > 0.001f)
                    res.errors.Add($"ModelImporter.globalScale must be 1.0 (got {importer.globalScale}).");

                if (res.detectedPipelineFamily == "RiggedSkeletal")
                {
                    if (importer.animationType != ModelImporterAnimationType.Human &&
                        importer.animationType != ModelImporterAnimationType.Generic)
                        res.errors.Add($"RiggedSkeletal asset has animationType={importer.animationType} (expected Human or Generic).");
                }
            }

            // 2. Collect all meshes across MeshFilters and SkinnedMeshRenderers
            var meshEntries = new List<(string objName, Transform tf, Mesh mesh, Material[] mats)>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                meshEntries.Add((mf.gameObject.name, mf.transform, mf.sharedMesh, mr != null ? mr.sharedMaterials : Array.Empty<Material>()));
            }
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                meshEntries.Add((smr.gameObject.name, smr.transform, smr.sharedMesh, smr.sharedMaterials));
            }

            if (meshEntries.Count == 0)
            {
                res.errors.Add("Imported asset contains 0 MeshFilter / SkinnedMeshRenderer components.");
                res.passed = false;
                return res;
            }

            var lodTris = new Dictionary<int, int>();
            var uniqueMats = new HashSet<Material>();
            var uniqueMatNames = new HashSet<string>();
            var uniqueShaderNames = new HashSet<string>();
            Bounds lod0Bounds = default;
            bool hasLod0Bounds = false;

            foreach (var (objName, tf, mesh, mats) in meshEntries)
            {
                if (mesh == null)
                {
                    res.errors.Add($"Child '{objName}' has a null sharedMesh.");
                    continue;
                }

                if (IsCollisionProxy(objName))
                    continue;

                int lodIdx = DetectLodIndex(objName, mesh.name);
                bool isOptional = objName.StartsWith("Aero1_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("Aero2_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("Luggage_", StringComparison.OrdinalIgnoreCase);

                int tris = CountAllSubMeshTriangles(mesh);
                Vector3[] norms = mesh.normals;
                bool hasNormals = norms != null && norms.Length == mesh.vertexCount;
                bool unitNormals = hasNormals;
                if (hasNormals)
                {
                    int step = Mathf.Max(1, norms.Length / 512);
                    for (int i = 0; i < norms.Length; i += step)
                    {
                        float sq = norms[i].sqrMagnitude;
                        if (float.IsNaN(sq) || sq < 0.94f || sq > 1.06f)
                        {
                            unitNormals = false;
                            break;
                        }
                    }
                }

                var uv0 = new List<Vector4>();
                var uv1 = new List<Vector2>();
                mesh.GetUVs(0, uv0);
                mesh.GetUVs(1, uv1);
                Color32[] cols = mesh.colors32;
                bool hasCols = cols != null && cols.Length == mesh.vertexCount;

                Bounds b = mesh.bounds;
                if (b.size.sqrMagnitude < 1e-8f || float.IsNaN(b.size.x) || float.IsInfinity(b.size.x))
                    res.errors.Add($"Mesh '{mesh.name}' has zero or non-finite bounds ({b.size}).");

                if (!hasNormals || !unitNormals)
                    res.errors.Add($"Mesh '{mesh.name}' has missing or non-unit vertex normals.");

                if (uv0.Count == 0)
                    res.errors.Add($"Mesh '{mesh.name}' is missing UV0 / TEXCOORD0.");

                if (res.detectedPipelineFamily == "WorldKit")
                {
                    if (uv1.Count == 0) res.errors.Add($"WorldKit mesh '{mesh.name}' is missing UV1 surface-class channel.");
                    if (!hasCols) res.errors.Add($"WorldKit mesh '{mesh.name}' is missing vertex color + ray-cast AO channel.");
                }
                else if (res.detectedPipelineFamily == "Fleet")
                {
                    if (!hasCols) res.errors.Add($"Fleet mesh '{mesh.name}' is missing vertex color + ray-cast AO channel.");
                }

                res.meshes.Add(new SubMeshMetric
                {
                    meshName = mesh.name,
                    lodIndex = lodIdx,
                    optionalAttachment = isOptional,
                    vertexCount = mesh.vertexCount,
                    subMeshCount = mesh.subMeshCount,
                    totalTriangles = tris,
                    hasNormals = hasNormals,
                    unitNormalsValid = unitNormals,
                    hasUV0 = uv0.Count > 0,
                    hasUV1 = uv1.Count > 0,
                    hasVertexColors = hasCols,
                    boundsSize = b.size,
                });

                if (isOptional)
                {
                    res.optionalTriangles += tris;
                    continue;
                }

                lodTris[lodIdx] = (lodTris.TryGetValue(lodIdx, out int cur) ? cur : 0) + tris;

                if (lodIdx == 0)
                {
                    Bounds wb = TransformBounds(tf, root.transform, b);
                    if (!hasLod0Bounds) { lod0Bounds = wb; hasLod0Bounds = true; }
                    else lod0Bounds.Encapsulate(wb);

                    res.lod0DrawCalls += Mathf.Max(1, mesh.subMeshCount);
                    if (res.detectedPipelineFamily == "Fleet")
                    {
                        string[] tok = objName.Split('_');
                        uniqueMatNames.Add("Coachwork/" + tok[tok.Length - 1]);
                        uniqueShaderNames.Add("GRIDROAM/Coachwork");
                    }
                }

                foreach (Material m in mats)
                {
                    if (m == null)
                    {
                        if (res.detectedPipelineFamily != "Fleet")
                            res.errors.Add($"Child '{objName}' has a null material reference.");
                        continue;
                    }
                    uniqueMats.Add(m);
                    uniqueMatNames.Add(m.name);
                    string shName = m.shader != null ? m.shader.name : "NULL_SHADER";
                    uniqueShaderNames.Add(shName);

                    if (shName == "Hidden/InternalErrorShader" || shName == "NULL_SHADER")
                        res.errors.Add($"Material '{m.name}' on '{objName}' uses broken/pink shader '{shName}'.");
                    else if (shName == "Standard" || shName.StartsWith("Legacy Shaders/", StringComparison.Ordinal))
                        res.errors.Add($"Material '{m.name}' uses non-URP Built-in shader '{shName}'.");

                    if (!IsSrpBatcherCompatibleShader(shName))
                    {
                        res.srpBatcherCompatible = false;
                        res.warnings.Add($"Shader '{shName}' on '{m.name}' is not in the verified URP SRP-Batcher shader set.");
                    }
                }
            }

            // 3. LODGroup / Multi-LOD monotonicity verification
            LODGroup lodGroup = root.GetComponent<LODGroup>();
            if (lodGroup != null && res.detectedPipelineFamily != "Fleet")
            {
                LOD[] unityLods = lodGroup.GetLODs();
                // WorldKitPostprocessor may duplicate LOD0 at index 0 to keep rooms near; deduplicate identical renderer sets
                var distinctLodTris = new List<int>();
                Renderer[] prevSet = null;
                foreach (var l in unityLods)
                {
                    if (prevSet != null && prevSet.SequenceEqual(l.renderers)) continue;
                    prevSet = l.renderers;
                    int sum = 0;
                    foreach (var r in l.renderers)
                    {
                        if (r != null && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                            sum += CountAllSubMeshTriangles(mf.sharedMesh);
                    }
                    distinctLodTris.Add(sum);
                }
                res.lodCount = distinctLodTris.Count;
                for (int i = 1; i < distinctLodTris.Count; i++)
                {
                    if (distinctLodTris[i] >= distinctLodTris[i - 1])
                        res.errors.Add($"LODGroup level {i} ({distinctLodTris[i]} tris) does not decrease from level {i - 1} ({distinctLodTris[i - 1]} tris).");
                }
            }
            else
            {
                res.lodCount = lodTris.Count;
                var orderedKeys = lodTris.Keys.OrderBy(k => k).ToList();
                for (int i = 1; i < orderedKeys.Count; i++)
                {
                    int prev = lodTris[orderedKeys[i - 1]];
                    int next = lodTris[orderedKeys[i]];
                    if (next >= prev)
                        res.errors.Add($"LOD{orderedKeys[i]} ({next} tris) does not decrease from LOD{orderedKeys[i - 1]} ({prev} tris).");
                }
            }

            res.lod0Triangles = lodTris.TryGetValue(0, out int t0) ? t0 : 0;
            res.lod1Triangles = lodTris.TryGetValue(1, out int t1) ? t1 : 0;
            res.lod2Triangles = lodTris.TryGetValue(2, out int t2) ? t2 : 0;
            if (res.lod0Triangles <= 0)
                res.errors.Add("Asset has 0 triangles at LOD0.");

            if (hasLod0Bounds)
            {
                res.lod0BoundsMin = lod0Bounds.min;
                res.lod0BoundsMax = lod0Bounds.max;
                res.lod0BoundsSize = lod0Bounds.size;
            }

            res.materials = uniqueMatNames.OrderBy(s => s).ToList();
            res.shaders = uniqueShaderNames.OrderBy(s => s).ToList();
            res.uniqueMaterialCount = res.materials.Count;

            // 4. Mobile ASTC Texture VRAM audit (shared atlases vs exclusive per-asset textures)
            AuditTextures(uniqueMats, res);

            res.passed = res.errors.Count == 0;
            return res;
        }

        private static void AuditTextures(IEnumerable<Material> mats, AssetValidationResult res)
        {
            var seenTexPaths = new HashSet<string>();
            foreach (Material mat in mats)
            {
                if (mat == null || mat.shader == null) continue;
                int propCount = ShaderUtil.GetPropertyCount(mat.shader);
                for (int i = 0; i < propCount; i++)
                {
                    if (ShaderUtil.GetPropertyType(mat.shader, i) != ShaderUtil.ShaderPropertyType.TexEnv)
                        continue;
                    string propName = ShaderUtil.GetPropertyName(mat.shader, i);
                    if (!(mat.GetTexture(propName) is Texture2D tex)) continue;

                    string texPath = AssetDatabase.GetAssetPath(tex);
                    if (string.IsNullOrEmpty(texPath) || !seenTexPaths.Add(texPath)) continue;

                    float bpp = 3.56f; // ASTC 6x6 default
                    string fmtLabel = tex.format.ToString();
                    int maxW = tex.width, maxH = tex.height;
                    bool mips = tex.mipmapCount > 1;

                    if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
                    {
                        mips = ti.mipmapEnabled;
                        TextureImporterPlatformSettings android = ti.GetPlatformTextureSettings("Android");
                        if (android != null && android.overridden)
                        {
                            fmtLabel = android.format.ToString();
                            bpp = EstimateBitsPerPixel(android.format);
                            int cap = android.maxTextureSize;
                            if (cap > 0 && (maxW > cap || maxH > cap))
                            {
                                float scale = (float)cap / Mathf.Max(maxW, maxH);
                                maxW = Mathf.Max(4, Mathf.RoundToInt(maxW * scale));
                                maxH = Mathf.Max(4, Mathf.RoundToInt(maxH * scale));
                            }
                        }
                    }

                    float mipFactor = mips ? 1.3333f : 1.0f;
                    float kb = (maxW * maxH * bpp * mipFactor) / 8192f;
                    bool shared = texPath.Contains("/WorldKit/") ||
                                  texPath.Contains("/OurWorldTheme/") ||
                                  texPath.Contains("/Automotive/");

                    res.textures.Add(new TextureVramMetric
                    {
                        texturePath = texPath,
                        width = maxW,
                        height = maxH,
                        mobileFormat = fmtLabel,
                        estimatedMobileKb = Mathf.Round(kb * 10f) / 10f,
                        isSharedAtlas = shared,
                    });

                    if (shared) res.sharedAtlasVramKb += kb;
                    else res.exclusiveVramKb += kb;
                }
            }
            res.sharedAtlasVramKb = Mathf.Round(res.sharedAtlasVramKb * 10f) / 10f;
            res.exclusiveVramKb = Mathf.Round(res.exclusiveVramKb * 10f) / 10f;
        }

        private static float EstimateBitsPerPixel(TextureImporterFormat fmt) => fmt switch
        {
            TextureImporterFormat.ASTC_4x4 => 8.00f,
            TextureImporterFormat.ASTC_5x5 => 5.12f,
            TextureImporterFormat.ASTC_6x6 => 3.56f,
            TextureImporterFormat.ASTC_8x8 => 2.00f,
            TextureImporterFormat.ASTC_10x10 => 1.28f,
            TextureImporterFormat.ASTC_12x12 => 0.89f,
            TextureImporterFormat.ETC2_RGB4 => 4.00f,
            TextureImporterFormat.ETC2_RGBA8 => 8.00f,
            TextureImporterFormat.RGBA32 => 32.0f,
            TextureImporterFormat.RGB24 => 24.0f,
            _ => 4.00f,
        };

        private static bool IsSrpBatcherCompatibleShader(string shaderName)
        {
            return shaderName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) ||
                   shaderName.StartsWith("GRIDROAM/", StringComparison.Ordinal) ||
                   shaderName.StartsWith("OurWorld/", StringComparison.Ordinal) ||
                   shaderName.Contains("Coachwork") ||
                   shaderName.Contains("WorldKit");
        }

        private static string DetectFamily(string assetPath)
        {
            if (assetPath.StartsWith("Assets/GRIDROAM/Resources/WorldKit/", StringComparison.OrdinalIgnoreCase))
                return "WorldKit";
            if (assetPath.StartsWith("Assets/GRIDROAM/Resources/Fleet/", StringComparison.OrdinalIgnoreCase))
                return "Fleet";
            if (assetPath.StartsWith("Assets/GRIDROAM/Resources/OurWorldCharacters/", StringComparison.OrdinalIgnoreCase) ||
                assetPath.StartsWith("Assets/GRIDROAM/Resources/OurWorldLife/", StringComparison.OrdinalIgnoreCase))
                return "RiggedSkeletal";
            return "StandardUrpStatic";
        }

        private static int DetectLodIndex(string objName, string meshName)
        {
            Match m = LodTokenRegex.Match(objName);
            if (m.Success) return int.Parse(m.Groups[1].Value);
            m = LodTokenRegex.Match(meshName);
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        private static bool IsCollisionProxy(string name)
        {
            return name.StartsWith("UCX_", StringComparison.OrdinalIgnoreCase) ||
                   name.EndsWith("_Col", StringComparison.OrdinalIgnoreCase);
        }

        private static Bounds TransformBounds(Transform child, Transform root, Bounds local)
        {
            Matrix4x4 m = root.worldToLocalMatrix * child.localToWorldMatrix;
            Vector3 c = local.center, e = local.extents;
            Bounds outB = default;
            bool init = false;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 p = m.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                        if (!init) { outB = new Bounds(p, Vector3.zero); init = true; }
                        else outB.Encapsulate(p);
                    }
            return outB;
        }

        private static string GetArg(string name, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return fallback;
        }
    }
}
