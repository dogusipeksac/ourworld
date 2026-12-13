using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Post-boot runtime world sanitizer:
    /// 1. Removes bogus oversized / phantom colliders on small street props (e.g. 5m BoxColliders on
    ///    fire hydrant chains/caps, hanging brass lanterns, or fishing rods) that create invisible walls on roads.
    /// 2. Relocates (or hides at intersections) any tree, bush, or flowerbed whose trunk sits inside
    ///    drivable road asphalt across both the 715-segment Hamidiye street network and baked core avenues.
    /// </summary>
    public sealed class RoadClearanceAndColliderSanitizer : MonoBehaviour
    {
        public static RoadClearanceAndColliderSanitizer Instance { get; private set; }
        public static int LastFixedOversizedColliders { get; private set; }
        public static int LastMovedRoadTrees { get; private set; }
        public static int LastHiddenRoadTrees { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            LastFixedOversizedColliders = 0;
            LastMovedRoadTrees = 0;
            LastHiddenRoadTrees = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_RoadClearanceSanitizer");
            go.AddComponent<RoadClearanceAndColliderSanitizer>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private IEnumerator Start()
        {
            // Wait for HamidiyeFullStreetNetworkBuilder, SultanbeyliDistrictsBuilder, IstanbulThemeOverhaul,
            // WorldExpansionAndFarmBuilder, and RealisticTreeUpgrader to finish spawning.
            yield return new WaitForSecondsRealtime(4.0f);
            RunSanitizePass();
            Destroy(gameObject);
        }

        public static void RunSanitizePass()
        {
            int fixedCols = SanitizeOversizedPropColliders();
            (int movedTrees, int hiddenTrees) = ClearTreesAndBushesFromRoads();

            LastFixedOversizedColliders = fixedCols;
            LastMovedRoadTrees = movedTrees;
            LastHiddenRoadTrees = hiddenTrees;

            Debug.Log($"[RoadSanitizer] Fixed {fixedCols} oversized/phantom prop colliders; cleared {movedTrees + hiddenTrees} trees/bushes from roads (moved={movedTrees}, hidden={hiddenTrees}).");
        }

        private static int SanitizeOversizedPropColliders()
        {
            int fixedCount = 0;
            Collider[] cols = FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null || !c.enabled || c.isTrigger || c is TerrainCollider || c is WheelCollider) continue;
                if (c.GetComponentInParent<SedanVehicleController>() != null ||
                    c.GetComponentInParent<PlayerFootController>() != null ||
                    c.GetComponentInParent<ProceduralHumanoid>() != null) continue;

                string n = c.name;
                // Known CC0 / Blender sub-meshes whose baked local unit BoxColliders scale up to 5-7m invisible cubes
                bool isKnownBogusSubCollider =
                    n.IndexOf("fire_hydrant_chain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("fire_hydrant_cap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (n.Equals("OW_IstanbulLantern", StringComparison.OrdinalIgnoreCase) && c.bounds.size.x > 2.0f) ||
                    (n.Equals("RodBody", StringComparison.OrdinalIgnoreCase) && c.transform.parent != null && c.transform.parent.name.Contains("OW_FishingRod"));

                if (isKnownBogusSubCollider)
                {
                    c.enabled = false;
                    fixedCount++;
                    continue;
                }

                // Generic guard: if a small prop's own MeshRenderer is way smaller than its collider (>2.5x + 1.2m),
                // it creates an invisible wall sticking out into empty-looking streets.
                if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider)
                {
                    MeshRenderer mr = c.GetComponent<MeshRenderer>();
                    if (mr != null && mr.enabled)
                    {
                        Vector3 cs = c.bounds.size;
                        Vector3 rs = mr.bounds.size;
                        if (cs.x > 1.8f && cs.z > 1.8f && cs.x < 20f && cs.z < 20f &&
                            (cs.x > rs.x * 2.6f + 1.2f || cs.z > rs.z * 2.6f + 1.2f))
                        {
                            c.enabled = false;
                            fixedCount++;
                        }
                    }
                }
            }
            return fixedCount;
        }

        private static (int moved, int hidden) ClearTreesAndBushesFromRoads()
        {
            HamidiyeFullStreetNetworkBuilder net = HamidiyeFullStreetNetworkBuilder.Instance;

            // Also collect individual baked core road rectangles (excluding 260m merged chunk meshes!)
            var coreRoads = CollectCoreBakedRoadRects();

            var candidates = new HashSet<Transform>();
            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (IsTreeOrBushRoot(t))
                {
                    candidates.Add(t);
                }
            }

            int moved = 0;
            int hidden = 0;
            foreach (Transform tree in candidates)
            {
                if (tree == null || !tree.gameObject.activeInHierarchy) continue;
                Vector3 pos = tree.position;

                if (!IsPointOnAnyRoad(pos.x, pos.z, 0.30f, net, coreRoads, out Vector2 pushDir, out float clearDist))
                {
                    continue;
                }

                // Try pushing off the road onto the adjacent sidewalk; if that hits another road, try opposite side
                Vector3 tryA = pos + new Vector3(pushDir.x * clearDist, 0f, pushDir.y * clearDist);
                Vector3 tryB = pos - new Vector3(pushDir.x * (clearDist + 4f), 0f, pushDir.y * (clearDist + 4f));

                if (!IsPointOnAnyRoad(tryA.x, tryA.z, 0.0f, net, coreRoads, out _, out _))
                {
                    tree.position = tryA;
                    moved++;
                }
                else if (!IsPointOnAnyRoad(tryB.x, tryB.z, 0.0f, net, coreRoads, out _, out _))
                {
                    tree.position = tryB;
                    moved++;
                }
                else
                {
                    // Boxed in at an intersection — hide cleanly so the road stays 100% passable
                    tree.gameObject.SetActive(false);
                    hidden++;
                }
            }

            return (moved, hidden);
        }

        public static List<Bounds> CollectCoreBakedRoadRects()
        {
            var list = new List<Bounds>(64);
            Renderer[] rends = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || !r.enabled) continue;
                // Skip merged 260m chunk meshes (those are queried via exact RoadSegments in HamidiyeFullStreetNetworkBuilder)
                if (r.transform.root != null && r.transform.root.name == "OurWorld_HamidiyeFullStreetNetwork") continue;

                string n = r.name.ToLowerInvariant();
                bool isRoad = (n.Contains("road") || n.Contains("asphalt") || n.Contains("avenue") || n.Contains("bulvar") || n.Contains("cadde")) &&
                              !n.Contains("stripe") && !n.Contains("marking") && !n.Contains("dash") &&
                              !n.Contains("curb") && !n.Contains("sidewalk") && !n.Contains("sign") &&
                              !n.Contains("lamp") && !n.Contains("parking");
                if (!isRoad) continue;

                Bounds b = r.bounds;
                if (b.size.y > 0.6f) continue;
                float minSide = Mathf.Min(b.size.x, b.size.z);
                float maxSide = Mathf.Max(b.size.x, b.size.z);
                if (minSide < 4.0f || minSide > 28f || maxSide < 8.0f) continue;
                list.Add(b);
            }
            return list;
        }

        public static bool IsPointOnAnyRoad(
            float x,
            float z,
            float insetMargin,
            HamidiyeFullStreetNetworkBuilder net,
            List<Bounds> coreRoads,
            out Vector2 pushDir,
            out float clearDist)
        {
            if (net != null && net.IsPointOnRoadAsphalt(x, z, insetMargin, out _, out pushDir, out clearDist))
            {
                return true;
            }

            for (int i = 0; i < coreRoads.Count; i++)
            {
                Bounds b = coreRoads[i];
                float minX = b.min.x + insetMargin;
                float maxX = b.max.x - insetMargin;
                float minZ = b.min.z + insetMargin;
                float maxZ = b.max.z - insetMargin;
                if (x > minX && x < maxX && z > minZ && z < maxZ)
                {
                    // Push out along the narrower axis of the road slab
                    if (b.size.x < b.size.z)
                    {
                        float sign = x >= b.center.x ? 1f : -1f;
                        pushDir = new Vector2(sign, 0f);
                        clearDist = (b.extents.x + 2.0f) - Mathf.Abs(x - b.center.x);
                    }
                    else
                    {
                        float sign = z >= b.center.z ? 1f : -1f;
                        pushDir = new Vector2(0f, sign);
                        clearDist = (b.extents.z + 2.0f) - Mathf.Abs(z - b.center.z);
                    }
                    return true;
                }
            }

            pushDir = Vector2.right;
            clearDist = 0f;
            return false;
        }

        private static bool IsTreeOrBushRoot(Transform t)
        {
            string n = t.name;
            if (n.StartsWith("OW_PlaneTree", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("OW_CypressTree", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("OW_AydosPineTree", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("District_CinarTree", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("District_AydosPine", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("SpringBlossomTree", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("AydosPine", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("Seyyid_Tree", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("Havadis_Tree", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("Ataturk_Pine", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("OW_BushCluster", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("OW_FloweringShrub", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("OW_FlowerPlanter", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("ScenicFlowerBed", StringComparison.OrdinalIgnoreCase))
            {
                // Avoid double-picking nested OW_PlaneTree inside District_CinarTree (pick the outer root)
                if (t.parent != null && IsTreeOrBushRoot(t.parent)) return false;
                return true;
            }
            return false;
        }
    }
}
