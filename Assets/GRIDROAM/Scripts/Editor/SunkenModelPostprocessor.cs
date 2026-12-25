using System;
using UnityEditor;

namespace OurWorld.Editor
{
    /// <summary>Wrecks are bumped into on their own surface, so their meshes stay readable; colours and normals come from Blender.</summary>
    public sealed class SunkenModelPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/GRIDROAM/Resources/Diving/Wrecks/", StringComparison.OrdinalIgnoreCase)) return;
            ModelImporter m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.isReadable = System.IO.Path.GetFileName(assetPath).StartsWith("Wreck_");
            m.addCollider = m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = false;
            m.animationType = ModelImporterAnimationType.None;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None;
            m.weldVertices = true;
        }
    }
}
