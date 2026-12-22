using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Guarantees that every solid, visible world object blocks the player, NPCs and vehicles.
    /// Runs time-sliced sweeps after the runtime builders (and again later for lazily spawned content such as
    /// FacadeDetailDresser cells and RealisticTreeUpgrader trees) and adds a collider to every MeshRenderer that
    /// has none of its own and is not already covered by a parent collider:
    ///  - readable meshes (runtime-built geometry, combined cells) get an exact static MeshCollider,
    ///  - non-readable imported meshes get an oriented BoxCollider fitted to the mesh bounds,
    ///  - tree bark/trunk meshes get a trunk capsule on the tree root.
    /// Skipped on purpose: characters/vehicles/dynamic props (they own their physics), foliage, grass, decals,
    /// flat ground overlays, light/VFX meshes, water, doors/entrances (entry triggers), and big imported
    /// meshes whose volume already contains authored colliders (enterable shells with their own walls).
    /// </summary>
    public sealed class UniversalColliderCoverage : MonoBehaviour
    {
        public static UniversalColliderCoverage Instance { get; private set; }

        private const float FrameBudgetSeconds = 0.0014f;
        private const float MinSolidSize = 0.25f;     // smaller than this: not an obstacle (bulbs, cups, wires)
        private const float FlatOverlayHeight = 0.12f; // thinner than this: ground overlay (roads, decals, markings)
        private const int MaxMeshColliderTriangles = 60000;
        private const float BigObjectSize = 6f;

        private static readonly string[] SlopedOrCurvedMeshKeywords =
        {
            "ramp", "stair", "merdiven", "step", "slope", "hill", "terrain", "ground",
            "bridge", "kopru", "roof", "cati", "dome", "kubbe", "hull", "boat", "ferry",
            "vapur", "rock", "cliff", "shore", "beach", "island", "tunnel", "arch", "kemer"
        };

        private static readonly float[] SweepDelays = { 0.25f, 3f, 12f };
        private static readonly Collider[] OverlapBuf = new Collider[16];

        private static readonly string[] SkipKeywords =
        {
            "grass", "leaf", "leaves", "canopy", "foliage", "crown",
            "decal", "shadow", "glow", "halo", "flare", "lightbeam", "light_beam", "lightcone", "light_cone", "bulb", "festoon",
            "water", "lake", "ocean", "sea_", "skybox", "cloud", "steam", "smoke", "fog", "mist", "raindrop", "splash", "puddle",
            "marking", "lane_", "_lane", "zebra", "crosswalk",
            "marker", "arrow", "indicator", "waypoint", "highlight", "outline", "beacon",
            "wire", "cable", "rope", "laundry", "flag", "curtain", "carpet", "rug", "cloth",
            "blade", "propeller", "rotor", "_fan", "fan_",
            "kapi", "gate", "entrance", "portal", "arch", "kemer", "portcullis",
            "courtyard", "avlu", "canopy", "pergola", "awning", "tente", "gazebo", "bridge", "kopru", "tunnel",
            "label", "_text", "text_", "hologram", "minimap", "icon"
        };

        // Never skipped by name even if a skip keyword also matches (e.g. "FlagPole", "GatePost").
        private static readonly string[] ForceSolidKeywords = { "pole", "post", "column", "pillar", "bollard", "direk" };

        private static readonly string[] TrunkKeywords = { "bark", "trunk", "govde" };
        private static readonly string[] InteriorKeywords = { "interior", "room", "kitchen", "bedroom", "living", "salon", "mutfak", "bathroom" };
        private static readonly string[] OpenPylonKeywords = { "pylon", "hvpylon", "highvoltage", "gantry", "truss", "lattice" };
        private static readonly string[] SolidBuildingKeywords = { "building", "bina", "apt", "apart", "house", "duvar", "wall", "block", "kiosk", "container", "silo", "tank", "garage", "store", "shop", "market", "mosque", "cami", "school", "okul" };

        private readonly HashSet<int> _processed = new HashSet<int>();
        private int _meshColliders;
        private int _boxColliders;
        private int _trunkColliders;
        private int _skippedCovered;
        private readonly List<string> _skippedBigNames = new List<string>(24);
        private readonly List<Vector3> _doorPoints = new List<Vector3>(128);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_UniversalColliderCoverage");
            go.AddComponent<UniversalColliderCoverage>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private IEnumerator Start()
        {
            // Let IslandThemeOverhaul, district/mall/farm builders and WorldPhysicsSolidifier's first pass run first.
            for (int i = 0; i < 4; i++) yield return null;

            float elapsed = 0f;
            for (int s = 0; s < SweepDelays.Length; s++)
            {
                float wait = SweepDelays[s] - elapsed;
                if (wait > 0f) yield return new WaitForSeconds(wait);
                elapsed = SweepDelays[s];
                yield return SweepRoutine();
            }
        }

        /// <summary>Call after spawning new world content at runtime to make it solid immediately.</summary>
        public void CoverHierarchy(Transform root)
        {
            if (root == null) return;
            CollectDoorPoints();
            MeshRenderer[] rends = root.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < rends.Length; i++) TryCover(rends[i]);
        }

        private IEnumerator SweepRoutine()
        {
            int before = _meshColliders + _boxColliders + _trunkColliders;
            CollectDoorPoints();
            MeshRenderer[] rends = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            float frameStart = Time.realtimeSinceStartup;

            for (int i = 0; i < rends.Length; i++)
            {
                TryCover(rends[i]);
                if (Time.realtimeSinceStartup - frameStart >= FrameBudgetSeconds)
                {
                    yield return null;
                    frameStart = Time.realtimeSinceStartup;
                }
            }

            int added = _meshColliders + _boxColliders + _trunkColliders - before;
            if (added > 0)
            {
                Debug.Log($"[UniversalColliderCoverage] +{added} collider (toplam mesh={_meshColliders}, box={_boxColliders}, gövde={_trunkColliders}, zaten kapalı={_skippedCovered}).");
            }
            if (_skippedBigNames.Count > 0)
            {
                Debug.Log("[UniversalColliderCoverage] İçinde collider olduğu için atlanan büyük nesneler: " + string.Join(", ", _skippedBigNames));
                _skippedBigNames.Clear();
            }
        }

        private void TryCover(MeshRenderer r)
        {
            if (r == null) return;
            GameObject go = r.gameObject;
            int id = go.GetInstanceID();
            if (_processed.Contains(id)) return;

            MeshFilter mf = go.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) { _processed.Add(id); return; }

            string n = go.name;

            // Tree trunks: capsule on the tree root (works for every LOD and even when LOD0 is disabled on Low tier).
            if (ContainsAny(n, TrunkKeywords))
            {
                _processed.Add(id);
                CoverTrunk(r);
                return;
            }

            if (!r.enabled) return; // may become enabled later; re-checked on the next sweep
            _processed.Add(id);

            if (go.layer == 5) return; // UI
            if (go.GetComponent<Collider>() != null) return;
            // Static-batched combined meshes span huge areas of empty air; their original parts already have exact colliders.
            if (r.isPartOfStaticBatch || mesh.name.StartsWith("Combined Mesh", StringComparison.OrdinalIgnoreCase)) return;

            if (WorldKit.IsKit(r)) { CoverKit(r, mesh); return; }

            // Open 4-legged power pylons / gantries / lattice towers: only solidify the 4 corner legs so the
            // player, bicycles, and cars can walk/drive freely underneath!
            if (ContainsAny(n, OpenPylonKeywords) ||
                (go.transform.parent != null && ContainsAny(go.transform.parent.name, OpenPylonKeywords)))
            {
                CoverOpenPylonLegs(go, mesh.bounds);
                return;
            }

            if (ShouldSkipByName(r, n)) return;

            Bounds wb = r.bounds;
            Vector3 size = wb.size;
            float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (maxDim < MinSolidSize) return;
            if (size.y < FlatOverlayHeight) return;

            // Things that move or own their physics: characters, vehicles, dynamic/carryable props, animals, and batched scenery (own exact colliders).
            if (OwnsItsPhysics(go)) return;

            if (IsCoveredByParentCollider(go.transform, wb))
            {
                _skippedCovered++;
                return;
            }

            // Fast analytical BoxCollider path for Unity primitives ("Cube", 24 verts) and compact rectangular props:
            // avoids cooking 1,300+ triangle BVH MeshColliders at runtime and speeds up PhysX SphereCasts 5-10x!
            bool isExactUnitCube = string.Equals(mesh.name, "Cube", StringComparison.Ordinal);
            bool isCompactBoxCandidate = !isExactUnitCube &&
                                         maxDim < 3.4f &&
                                         mesh.vertexCount <= 36 &&
                                         !ContainsAny(n, SlopedOrCurvedMeshKeywords) &&
                                         !BlocksADoor(wb);
            if (isExactUnitCube || isCompactBoxCandidate)
            {
                Bounds cubeLb = mesh.bounds;
                BoxCollider fastBc = go.AddComponent<BoxCollider>();
                fastBc.center = cubeLb.center;
                float inset = isExactUnitCube ? 1.0f : 0.94f;
                fastBc.size = new Vector3(
                    Mathf.Max(cubeLb.size.x * inset, 0.05f),
                    Mathf.Max(cubeLb.size.y, 0.05f),
                    Mathf.Max(cubeLb.size.z * inset, 0.05f));
                _boxColliders++;
                return;
            }

            if (mesh.isReadable && mesh.vertexCount > 2)
            {
                int tris = EstimateTriangles(mesh);
                if (tris <= MaxMeshColliderTriangles)
                {
                    MeshCollider mc = go.AddComponent<MeshCollider>();
                    mc.convex = false;
                    mc.sharedMesh = mesh;
                    _meshColliders++;
                    return;
                }
            }

            // Non-readable imported mesh -> oriented box.
            // Guard big shells/compounds/arches: slapping a solid BoxCollider onto a large non-readable multi-part
            // mesh creates huge invisible walls over empty streets, courtyards, and castle gateways!
            if (maxDim >= 4.5f || IsLargeInteriorSet(go.transform, size))
            {
                if (HasAuthoredCollidersInside(wb, go.transform))
                {
                    if (_skippedBigNames.Count < 20) _skippedBigNames.Add(n);
                    return;
                }
                if (IsLargeInteriorSet(go.transform, size))
                {
                    // A whole furnished room as one mesh: a box would fill the room and trap the player.
                    if (_skippedBigNames.Count < 20) _skippedBigNames.Add(n + " (oda seti)");
                    return;
                }
                // Large non-readable meshes spanning >4m in both X and Z (and >2.6m tall) that are NOT solid buildings
                // are almost always open frames, arches, pergolas, shelters, or multi-part shells — a solid BoxCollider
                // would seal walkable space underneath them!
                if ((size.x > 10f && size.z > 10f) ||
                    (size.x > 4.0f && size.z > 4.0f && size.y > 2.6f && !ContainsAny(n, SolidBuildingKeywords) &&
                     (go.transform.parent == null || !ContainsAny(go.transform.parent.name, SolidBuildingKeywords))))
                {
                    if (_skippedBigNames.Count < 20) _skippedBigNames.Add(n + " (açık kabuk)");
                    return;
                }
            }

            // A box is a solid block: never let one swallow a doorway (whole enterable house shell imported as one
            // non-readable mesh, or a step/frame piece sitting in the opening) — the player could not get inside.
            if (BlocksADoor(wb))
            {
                if (_skippedBigNames.Count < 20) _skippedBigNames.Add(n + " (kapı)");
                return;
            }

            Bounds lb = mesh.bounds;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = lb.center;
            // Slightly inset XZ by 6% on compact props so players never snag on invisible bounding-box air.
            bc.size = new Vector3(
                Mathf.Max(lb.size.x * 0.94f, 0.05f),
                Mathf.Max(lb.size.y, 0.05f),
                Mathf.Max(lb.size.z * 0.94f, 0.05f));
            _boxColliders++;
        }

        private static bool OwnsItsPhysics(GameObject go) =>
            go.GetComponentInParent<Rigidbody>() != null ||
                go.GetComponentInParent<CharacterController>() != null ||
                go.GetComponentInParent<Animator>() != null ||
                go.GetComponentInParent<DynamicWorldProp>() != null ||
                go.GetComponentInParent<CarryableProp>() != null ||
                go.GetComponentInParent<OurWorld.IslandRules.SelmanCrossing>() != null ||
                go.GetComponentInParent<OurWorld.Agro.AgroManager>() != null ||
                go.GetComponentInParent<LakeScenery>() != null ||
                go.GetComponentInParent<LakeFishSchool>() != null ||
                go.GetComponentInParent<CityDistrictScenery>() != null ||
                go.GetComponentInParent<SportsComplexScenery>() != null ||
                go.GetComponentInParent<PrisonSystem>() != null ||
                IsInsideAuthoredCompound(go.transform);

        // Open structures are safe for kit models: their boxes only cover the posts, never the way through.
        private static readonly string[] KitOpenKeywords = { "canopy", "pergola", "gazebo", "awning", "tente", "arch", "kemer", "entrance", "flag" };

        /// <summary>WorldKit models bring a few boxes made from their real shape in Blender (WK_Colliders.json).</summary>
        private void CoverKit(MeshRenderer r, Mesh mesh)
        {
            GameObject go = r.gameObject;
            if (!mesh.name.EndsWith("_LOD0", StringComparison.Ordinal)) return;
            if (ShouldSkipByName(r, go.name) && !ContainsAny(mesh.name, KitOpenKeywords)) return;
            Bounds wb = r.bounds;
            if (OwnsItsPhysics(go)) return;
            if (IsCoveredByParentCollider(go.transform, wb)) { _skippedCovered++; return; }
            // Something you can walk into and that already has its own walls.
            if (Mathf.Min(wb.size.x, wb.size.z) > 4.5f && HasAuthoredCollidersInside(wb, go.transform)) return;
            Bounds[] boxes = WorldKit.CollisionBoxes(mesh.name.Substring(0, mesh.name.Length - 5));
            for (int i = 0; i < boxes.Length; i++)
            {
                Vector3 s = go.transform.lossyScale;
                if (BlocksADoor(new Bounds(go.transform.TransformPoint(boxes[i].center), RotatedSize(go.transform, Vector3.Scale(boxes[i].size, s))))) continue;
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.center = boxes[i].center;
                bc.size = boxes[i].size;
                _boxColliders++;
            }
        }

        private static Vector3 RotatedSize(Transform t, Vector3 size)
        {
            Vector3 x = t.right * size.x, y = t.up * size.y, z = t.forward * size.z;
            return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
        }

        private void CoverOpenPylonLegs(GameObject go, Bounds lb)
        {
            if (lb.size.x < 1.2f || lb.size.z < 1.2f) return;

            // Remove any baked solid BoxCollider on the pylon parent/self that blocks the entire open road underneath!
            Transform p = go.transform.parent;
            if (p != null)
            {
                BoxCollider[] parentBoxes = p.GetComponents<BoxCollider>();
                for (int i = 0; i < parentBoxes.Length; i++)
                {
                    if (parentBoxes[i] != null && !parentBoxes[i].isTrigger &&
                        parentBoxes[i].size.x > 1.5f && parentBoxes[i].size.z > 1.5f)
                    {
                        parentBoxes[i].enabled = false;
                    }
                }
            }

            float legW = Mathf.Clamp(Mathf.Min(lb.size.x, lb.size.z) * 0.08f, 0.24f, 0.44f);
            float legH = Mathf.Min(lb.size.y, 4.5f);
            float baseCenterY = lb.min.y + legH * 0.5f;
            float ox = lb.extents.x - legW * 0.6f;
            float oz = lb.extents.z - legW * 0.6f;

            Vector3[] corners =
            {
                new Vector3(lb.center.x - ox, baseCenterY, lb.center.z - oz),
                new Vector3(lb.center.x + ox, baseCenterY, lb.center.z - oz),
                new Vector3(lb.center.x - ox, baseCenterY, lb.center.z + oz),
                new Vector3(lb.center.x + ox, baseCenterY, lb.center.z + oz)
            };
            for (int i = 0; i < 4; i++)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.center = corners[i];
                bc.size = new Vector3(legW, legH, legW);
                _boxColliders++;
            }
        }

        private void CoverTrunk(MeshRenderer r)
        {
            Transform host = r.transform;
            LODGroup lod = r.GetComponentInParent<LODGroup>();
            if (lod != null) host = lod.transform;
            else if (host.parent != null) host = host.parent;

            // The tree (or its upgraded root) already blocks: keep the authored collider.
            Transform t = host;
            for (int depth = 0; depth < 3 && t != null; depth++, t = t.parent)
            {
                Collider existing = t.GetComponent<Collider>();
                if (existing != null && !existing.isTrigger) return;
            }
            if (host.GetComponentInParent<Rigidbody>() != null) return;

            Bounds wb = r.bounds;
            float height = Mathf.Clamp(wb.size.y * 0.45f, 1.6f, 3.4f);
            float radius = Mathf.Clamp(Mathf.Min(wb.size.x, wb.size.z) * 0.06f, 0.18f, 0.55f);

            CapsuleCollider cc = host.gameObject.AddComponent<CapsuleCollider>();
            Vector3 lossy = host.lossyScale;
            float sy = Mathf.Max(0.01f, Mathf.Abs(lossy.y));
            float sxz = Mathf.Max(0.01f, Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z)));
            Vector3 baseWorld = new Vector3(host.position.x, wb.min.y, host.position.z);
            Vector3 centerLocal = host.InverseTransformPoint(baseWorld + Vector3.up * (height * 0.5f));
            cc.direction = 1;
            cc.center = centerLocal;
            cc.height = height / sy;
            cc.radius = radius / sxz;
            _trunkColliders++;
        }

        private static bool ShouldSkipByName(MeshRenderer r, string goName)
        {
            if (ContainsAny(goName, ForceSolidKeywords)) return false;
            if (IsDoorName(goName)) return true;
            // Tree LOD2 billboards are foliage; advertising billboards stay solid.
            if (goName.IndexOf("billboard", StringComparison.OrdinalIgnoreCase) >= 0 &&
                goName.IndexOf("lod", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (ContainsAny(goName, SkipKeywords)) return true;
            Transform p = r.transform.parent;
            if (p != null && (ContainsAny(p.name, SkipKeywords) || IsDoorName(p.name)) &&
                !ContainsAny(p.name, ForceSolidKeywords)) return true;
            Material m = r.sharedMaterial;
            if (m != null)
            {
                string mn = m.name;
                if (ContainsAny(mn, SkipKeywords)) return true;
                string sh = m.shader != null ? m.shader.name : string.Empty;
                if (sh.IndexOf("Particle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (sh.IndexOf("Unlit", StringComparison.OrdinalIgnoreCase) >= 0 && m.renderQueue >= 3000))
                {
                    return true; // transparent unlit VFX
                }
            }
            if (goName.StartsWith("StreetDecals_Cell", StringComparison.Ordinal) ||
                goName.StartsWith("FacadeKit_Cell", StringComparison.Ordinal) ||
                goName.StartsWith("AtlasFacade", StringComparison.Ordinal) ||
                goName.StartsWith("AtlasLettering", StringComparison.Ordinal)) return true;
            return false;
        }

        private void CollectDoorPoints()
        {
            _doorPoints.Clear();
            DoorInteractable[] doors = FindObjectsByType<DoorInteractable>(FindObjectsInactive.Include);
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] != null) _doorPoints.Add(doors[i].transform.position);
            }
            InteractableTrigger[] triggers = FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include);
            for (int i = 0; i < triggers.Length; i++)
            {
                InteractableTrigger t = triggers[i];
                if (t != null && t.Kind == InteractableKind.Door) _doorPoints.Add(t.transform.position);
            }
        }

        private bool BlocksADoor(Bounds wb)
        {
            if (_doorPoints.Count == 0) return false;
            wb.Expand(new Vector3(0.9f, 0.3f, 0.9f));
            for (int i = 0; i < _doorPoints.Count; i++)
            {
                Vector3 p = _doorPoints[i];
                if (wb.Contains(p) || wb.Contains(p + Vector3.up * 1.0f)) return true;
            }
            return false;
        }

        private static bool IsDoorName(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (text.IndexOf("door", StringComparison.OrdinalIgnoreCase) < 0) return false;
            return text.IndexOf("indoor", StringComparison.OrdinalIgnoreCase) < 0 &&
                   text.IndexOf("outdoor", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static bool IsCoveredByParentCollider(Transform t, Bounds wb)
        {
            Transform p = t.parent;
            for (int depth = 0; depth < 4 && p != null; depth++, p = p.parent)
            {
                Collider[] cols = p.GetComponents<Collider>();
                for (int i = 0; i < cols.Length; i++)
                {
                    Collider c = cols[i];
                    if (c == null || c.isTrigger || !c.enabled) continue;
                    if (c.bounds.Contains(wb.center)) return true;
                }
            }
            return false;
        }

        private static bool IsInsideAuthoredCompound(Transform t)
        {
            for (int depth = 0; depth < 6 && t != null; depth++, t = t.parent)
            {
                string n = t.name;
                if (n.IndexOf("OW_AydosCastle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Aydos_Kalesi", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("ÇınarlıMall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("AtlasMall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("TacticalArena", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsLargeInteriorSet(Transform t, Vector3 size)
        {
            if (size.x < 2.5f || size.z < 2.5f) return false;
            Transform p = t;
            for (int depth = 0; depth < 5 && p != null; depth++, p = p.parent)
            {
                if (ContainsAny(p.name, InteriorKeywords)) return true;
            }
            return false;
        }

        private static bool HasAuthoredCollidersInside(Bounds wb, Transform self)
        {
            // Ignore the bottom 0.4 m so the ground collider under every building does not count.
            Vector3 c = wb.center;
            Vector3 e = wb.extents;
            float bottom = wb.min.y + 0.4f;
            if (bottom >= wb.max.y) return false;
            Vector3 center = new Vector3(c.x, (bottom + wb.max.y) * 0.5f, c.z);
            Vector3 half = new Vector3(e.x * 0.8f, (wb.max.y - bottom) * 0.5f, e.z * 0.8f);

            int count = Physics.OverlapBoxNonAlloc(center, half, OverlapBuf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = OverlapBuf[i];
                if (col == null || col.attachedRigidbody != null) continue;
                if (col.transform == self || col.transform.IsChildOf(self)) continue;
                // A ground/terrain slab much wider than the object is not an authored wall.
                Vector3 cs = col.bounds.size;
                if (cs.y < 0.6f && (cs.x > wb.size.x * 1.5f || cs.z > wb.size.z * 1.5f)) continue;
                return true;
            }
            return false;
        }

        private static int EstimateTriangles(Mesh mesh)
        {
            long total = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) total += mesh.GetIndexCount(s) / 3;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        private static bool ContainsAny(string text, string[] keywords)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < keywords.Length; i++)
            {
                if (text.IndexOf(keywords[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
    }
}
