using UnityEngine;

namespace OurWorld.World
{
    /// <summary>Bind the shared animated water shader to scene-authored pool and fountain slabs.</summary>
    public sealed class PoolWaterAnimator : MonoBehaviour
    {
        private Material _water;

        private void Awake()
        {
            Shader shader = Resources.Load<Shader>("ClearPoolSurface");
            if (shader == null || !TryGetComponent(out Renderer surface)) return;
            Vector3 size = transform.lossyScale;
            bool fountain = name == "Park_FountainWater";
            _water = new Material(shader) { name = name + "_Water" };
            _water.SetVector("_Size", new Vector4(size.x, size.z, fountain ? 0 : 1, fountain ? 1 : 0));
            _water.SetFloat("_Depth", fountain ? .24f : 1.13f);
            if (fountain)
            {
                // The original slab ends 4 cm below the solid stone rim.
                transform.localPosition += Vector3.up * .052f;
            }
            else
            {
                _water.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
                _water.SetFloat("_WriteDepth", 0);
                _water.SetShaderPassEnabled("DepthOnly", false);
                _water.SetOverrideTag("RenderType", "Transparent");
            }
            surface.sharedMaterial = _water;
        }

        private void OnDestroy()
        {
            if (_water != null) Destroy(_water);
        }
    }
}
