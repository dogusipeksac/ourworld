using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.IslandRules.Editor
{
    public static class BlockLod
    {
        [MenuItem("OurWorld/Istanbul/Bind selected LOD0 LOD1 LOD2")]
        static void Bind()
        {
            Transform root = Selection.activeTransform;
            if (!root || EditorUtility.IsPersistent(root) || root.GetComponent<LODGroup>())
            {
                Debug.LogWarning("Select a scene block without an existing LODGroup.");
                return;
            }
            float[] heights = { 0.28f, 0.09f, 0.018f };
            var levels = new LOD[heights.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                Transform child = root.Find("LOD" + i);
                var parts = child ? child.GetComponentsInChildren<MeshRenderer>(true) : null;
                if (parts == null || parts.Length == 0)
                {
                    Debug.LogWarning($"Missing MeshRenderer under LOD{i}. No changes applied.");
                    return;
                }
                levels[i] = new LOD(heights[i], parts);
            }
            int group = Undo.GetCurrentGroup();
            var lod = Undo.AddComponent<LODGroup>(root.gameObject);
            Undo.RecordObject(lod, "Configure mobile LOD");
            lod.fadeMode = LODFadeMode.CrossFade;
            lod.SetLODs(levels);
            lod.RecalculateBounds();
            foreach (Renderer r in levels[2].renderers)
            {
                Undo.RecordObject(r, "Disable distant shadows");
                r.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(lod);
            Undo.CollapseUndoOperations(group);
        }
    }
}
