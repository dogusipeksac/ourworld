using System.Collections;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Mobile GPU saver: after the runtime world finished building, turns shadow casting off for static detail
    /// meshes whose shadow is invisible in practice (props smaller than ~60 cm, flat road stripes / decals / rugs).
    /// Boot census: ~9.500 of ~13.600 renderers cast shadows; within the 92 m shadow distance each of them is drawn
    /// a second time in the shadow pass. Characters, animated rigs and physics objects (balls...) keep their shadows.
    /// </summary>
    public sealed class MobileShadowCasterOptimizer : MonoBehaviour
    {
        public const float SmallObjectMaxSize = 1.45f;
        public const float FlatObjectMaxHeight = 0.22f;
        public const float RunDelaySec = 5f;

        public static int LastDisabledCount { get; private set; }
        public static int LastCheckedCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LastDisabledCount = 0;
            LastCheckedCount = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            if (FindAnyObjectByType<MobileShadowCasterOptimizer>() != null) return;
            new GameObject("OurWorld_MobileShadowCasterOptimizer").AddComponent<MobileShadowCasterOptimizer>();
        }

        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(RunDelaySec);
            // Spread over frames (~13k renderers, parent walks) so the pass never shows up as a hitch.
            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            int disabled = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (TryDisable(renderers[i])) disabled++;
                if (i % 1500 == 1499) yield return null;
            }
            Report(disabled, renderers.Length);
            Destroy(gameObject);
        }

        /// <summary>Pure size rule (tests): is a mesh of this world size too small / flat for a visible shadow?</summary>
        public static bool IsShadowNegligible(Vector3 worldSize)
        {
            float max = Mathf.Max(worldSize.x, Mathf.Max(worldSize.y, worldSize.z));
            return max < SmallObjectMaxSize || worldSize.y < FlatObjectMaxHeight;
        }

        /// <summary>Turns off shadow casting on eligible renderers; returns how many were changed.</summary>
        public static int RunOnce()
        {
            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            int disabled = 0;
            for (int i = 0; i < renderers.Length; i++) if (TryDisable(renderers[i])) disabled++;
            Report(disabled, renderers.Length);
            return disabled;
        }

        private static bool TryDisable(MeshRenderer r)
        {
            if (r == null) return false;
            bool isAndroid = Application.platform == RuntimePlatform.Android;
            Vector3 sz = r.bounds.size;
            float maxDim = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
            float sizeCutoff = isAndroid ? 2.65f : SmallObjectMaxSize;
            bool smallOrFlat = maxDim < sizeCutoff || sz.y < FlatObjectMaxHeight || IsGroundOrFlatSurfaceByName(r.name);
            if (!smallOrFlat) return false;
            if (IsDynamicOrCharacter(r.transform)) return false;

            bool changed = false;
            if (r.shadowCastingMode == ShadowCastingMode.On)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                changed = true;
            }
            if (isAndroid)
            {
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (maxDim < 1.6f && !IsGroundOrFlatSurfaceByName(r.name))
                {
                    r.receiveShadows = false;
                }
            }
            return changed;
        }

        private static bool IsGroundOrFlatSurfaceByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("asphalt") || n.Contains("sidewalk") || n.Contains("curb") ||
                   n.Contains("lanelines") || n.Contains("stripe") || n.Contains("crosswalk") ||
                   n.Contains("pavement") || n.Contains("kilit") || n.Contains("grass") ||
                   n.Contains("lawn") || n.Contains("carpet") || n.Contains("rug") ||
                   n.Contains("floor") || n.Contains("manhole") || n.Contains("decal");
        }

        private static void Report(int disabled, int checkedCount)
        {
            LastCheckedCount = checkedCount;
            LastDisabledCount = disabled;
            Debug.Log($"[MobileShadows] Shadow casting off on {disabled} small/flat static details (of {checkedCount} mesh renderers).");
        }

        private static bool IsDynamicOrCharacter(Transform t)
        {
            if (t.GetComponentInParent<Rigidbody>() != null) return true;      // balls, carryables, vehicles
            if (t.GetComponentInParent<Animator>() != null) return true;       // animated rigs / props
            if (t.GetComponentInParent<ProceduralHumanoid>() != null) return true; // procedural characters
            if (t.GetComponentInParent<PlayerFootController>() != null) return true;
            return false;
        }
    }
}
