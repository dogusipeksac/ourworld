using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>
    /// Configures and post-processes Blender 5.3 Fleet FBX models under Assets/GRIDROAM/Resources/Fleet/
    /// so every mesh arrives in exact 1:1 Unity local space (+X right, +Y up, +Z forward) with unit normals,
    /// linear RGB + Ray-Cast AO vertex colors, and 4D Coachwork.shader surface data packed into TEXCOORD0.
    /// </summary>
    public sealed class FleetPostprocessor : AssetPostprocessor
    {
        public override uint GetVersion() => 3;

        bool IsFleetAsset =>
            assetPath.StartsWith("Assets/GRIDROAM/Resources/Fleet/", StringComparison.Ordinal) &&
            assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        void OnPreprocessModel()
        {
            if (!IsFleetAsset) return;
            var imp = (ModelImporter)assetImporter;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.isReadable = true;
            imp.importBlendShapes = false;
            imp.importVisibility = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.None;
            imp.weldVertices = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importAnimation = false;
            imp.addCollider = false;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!IsFleetAsset || !root) return;
            string assetName = Path.GetFileNameWithoutExtension(assetPath);
            Matrix4x4 rootWorldToLocal = root.transform.worldToLocalMatrix;

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                if (!mesh) continue;

                Matrix4x4 toRoot = rootWorldToLocal * mf.transform.localToWorldMatrix;
                bool flipWinding = toRoot.determinant < 0f;
                Matrix4x4 normalMat = toRoot.inverse.transpose;

                Vector3[] verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                    verts[i] = toRoot.MultiplyPoint3x4(verts[i]);
                mesh.vertices = verts;

                Vector3[] norms = mesh.normals;
                if (norms == null || norms.Length != verts.Length)
                {
                    mesh.RecalculateNormals();
                    norms = mesh.normals;
                }
                else
                {
                    for (int i = 0; i < norms.Length; i++)
                    {
                        Vector3 n = normalMat.MultiplyVector(norms[i]);
                        norms[i] = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
                    }
                }
                mesh.normals = norms;

                if (flipWinding)
                {
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        int[] tris = mesh.GetTriangles(sub);
                        for (int i = 0; i + 2 < tris.Length; i += 3)
                            (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                        mesh.SetTriangles(tris, sub);
                    }
                }

                // Pack UV0 (metallic, smoothness) + UV1 (self_emission, carbon_weave) -> Vector4 TEXCOORD0 for Coachwork.shader
                var uv0 = new List<Vector2>(verts.Length);
                var uv1 = new List<Vector2>(verts.Length);
                mesh.GetUVs(0, uv0);
                mesh.GetUVs(1, uv1);
                var spec = new List<Vector4>(verts.Length);
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector2 a = i < uv0.Count ? uv0[i] : Vector2.one;
                    Vector2 b = i < uv1.Count ? uv1[i] : Vector2.zero;
                    spec.Add(new Vector4(a.x, a.y, b.x, b.y));
                }
                mesh.SetUVs(0, spec);
                mesh.SetUVs(1, (List<Vector2>)null);

                // Format mesh name with " L0 " / " L1 " / " L2 " token required by VehicleSurface.cs
                string objName = mf.gameObject.name;
                string[] tok = objName.Split('_');
                if (tok.Length >= 3)
                    mesh.name = $"{assetName} {tok[0]} {tok[1]} {tok[2]}";
                else
                    mesh.name = $"{assetName} {objName}";

                mesh.RecalculateBounds();

                mf.transform.localPosition = Vector3.zero;
                mf.transform.localRotation = Quaternion.identity;
                mf.transform.localScale = Vector3.one;
            }
        }
    }
}
