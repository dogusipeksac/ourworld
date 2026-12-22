using System;
using System.IO;
using UnityEditor;

namespace OurWorld.Editor
{
    /// <summary>
    /// Good but heavy models keep their full shape up close and get Unity Mesh LODs for distance: no new files,
    /// no LODGroup and no change to prefabs, names or materials. Taking a name out of the list restores the old import.
    /// </summary>
    public sealed class HeavyModelMeshLod : AssetPostprocessor
    {
        private static readonly string[] Prefixes =
        {
            "Car_", "Character_", "Ayla", "Baris", "Defne", "Elif", "Emre", "Kaan", "Selim",
            "OW_", "Town_ParkBench", "Town_VendingMachine", "Interior_TurkishTeaTable", "Interior_TurkishSofaL", "Interior_DiningSet", "Interior_MarketShelf",
            "Market_ManavReyonu", "Mosque_", "Sultanbeyli_HzOsmanCamii", "Sultanbeyli_HighVoltagePylon", "Tree_PlaneTree", "wooden_crate_01", "fire_hydrant"
        };

        public override uint GetVersion() => 1;

        // After the project's own importers have chosen their settings
        public override int GetPostprocessOrder() => 500;

        private void OnPreprocessModel()
        {
            string file = Path.GetFileNameWithoutExtension(assetPath);
            if (assetPath.Contains("/WorldKit/") || assetPath.Contains("/Anims/") || !assetPath.StartsWith("Assets/GRIDROAM/", StringComparison.Ordinal)) return;
            if (!Array.Exists(Prefixes, p => file.StartsWith(p, StringComparison.Ordinal))) return;
            ((ModelImporter)assetImporter).generateMeshLods = true;
        }
    }
}
