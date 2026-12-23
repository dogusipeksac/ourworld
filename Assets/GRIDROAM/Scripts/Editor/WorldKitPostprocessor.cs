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

        public override uint GetVersion() => 5;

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
            // A house you can walk into: the simplified level has no inner walls or floors, and the Low tier never shows level 0.
            if (rs.Length > 1 && LosesRooms(rs[0], rs[1], b))
            {
                LOD near = new LOD(lods[0].screenRelativeTransitionHeight * 1.5f, lods[0].renderers);
                ArrayUtility.Insert(ref lods, 0, near);
                Debug.Log("[WorldKit] rooms kept near: " + root.name);
            }
            World.SoftCull.SetFade(lods);
            g.fadeMode = LODFadeMode.CrossFade;
            g.animateCrossFading = false;
            g.SetLODs(lods);
            g.RecalculateBounds();
        }

        /// <summary>True when somewhere at standing height the full model surrounds you with faces and the simplified one lets you see out.</summary>
        private static bool LosesRooms(MeshRenderer full, MeshRenderer simple, Bounds b)
        {
            if (b.size.y < 2.4f || Mathf.Min(b.size.x, b.size.z) < 2.5f) return false;
            Vector3[] a = Faces(full), s = Faces(simple);
            for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                {
                    Vector3 eye = new Vector3(b.center.x + x * b.size.x * .16f, b.min.y + 1.6f, b.center.z + z * b.size.z * .16f);
                    int inFull = 0, inSimple = 0;
                    for (int k = 0; k < 16; k++)
                    {
                        float yaw = (k + .37f) * Mathf.PI / 8f, pitch = (k % 4 - 1.5f) * .3f;
                        Vector3 dir = new Vector3(Mathf.Cos(yaw), pitch, Mathf.Sin(yaw)).normalized;
                        if (SeesFront(a, eye, dir)) inFull++;
                        if (SeesFront(s, eye, dir)) inSimple++;
                    }
                    if (inFull >= 9 && inFull - inSimple >= 5) return true;
                }
            return false;
        }

        private static Vector3[] Faces(MeshRenderer r)
        {
            Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = m.vertices; int[] t = m.triangles; var o = new Vector3[t.Length];
            for (int i = 0; i < v.Length; i++) v[i] = r.transform.TransformPoint(v[i]);
            for (int i = 0; i < t.Length; i++) o[i] = v[t[i]];
            return o;
        }

        private static bool SeesFront(Vector3[] f, Vector3 eye, Vector3 dir)
        {
            float best = float.MaxValue; bool front = false;
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 e1 = f[i + 1] - f[i], e2 = f[i + 2] - f[i], p = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f) continue;
                Vector3 to = eye - f[i], q = Vector3.Cross(to, e1);
                float u = Vector3.Dot(to, p) / det, w = Vector3.Dot(dir, q) / det, d = Vector3.Dot(e2, q) / det;
                if (u < 0f || w < 0f || u + w > 1f || d < .02f || d >= best) continue;
                best = d; front = Vector3.Dot(Vector3.Cross(e1, e2), dir) < 0f;
            }
            return front;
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
