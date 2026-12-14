using UnityEngine;

namespace OurWorld.IslandRules
{
    public struct CrowdBudget
    {
        float next, last;
        bool started;

        // One struct field per agent. Run only cosmetic decisions here.
        public bool Due(int stableId, float distanceSquared, float now, out float elapsed)
        {
            elapsed = 0f;
            float period = distanceSquared < 225f ? 0.05f : distanceSquared < 2025f ? 0.2f : 0.8f;
            if (!started)
            {
                started = true;
                last = now;
                next = now + period * ((stableId * 37) & 63) / 64f;
            }
            next = Mathf.Min(next, now + period);
            if (now < next) return false;
            elapsed = Mathf.Clamp(now - last, 0f, 0.8f);
            last = now;
            next = now + period;
            return true;
        }

        // Preserve all unselected layers, notably Default, UI and interactables.
        public static void SetCull(Camera camera, LayerMask props, LayerMask extras)
        {
            if (!camera) return;
            float[] distances = camera.layerCullDistances;
            for (int i = 8; i < 32; i++)
            {
                if ((props.value & (1 << i)) != 0) distances[i] = 38f;
                else if ((extras.value & (1 << i)) != 0) distances[i] = 85f;
            }
            camera.layerCullDistances = distances;
        }
    }
}
