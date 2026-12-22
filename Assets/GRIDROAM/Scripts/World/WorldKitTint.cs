using UnityEngine;

namespace OurWorld.World
{
    /// <summary>Keeps the accent of a kit model that was placed while the scene was built (the shader user value is not stored in scenes).</summary>
    [DisallowMultipleComponent]
    public sealed class WorldKitTint : MonoBehaviour
    {
        public uint value;

        private void Awake()
        {
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true)) r.SetShaderUserValue(value);
        }
    }
}
