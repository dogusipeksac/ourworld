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

#if UNITY_EDITOR
        /// <summary>What this pass added (for the "ways" check of the bot).</summary>
        public static readonly HashSet<Collider> Added = new HashSet<Collider>();
#endif
        private static T Add<T>(GameObject go) where T : Collider
        {
            T c = go.AddComponent<T>();
#if UNITY_EDITOR
            Added.Add(c);
#endif
            return c;
        }

        /// <summary>A new MeshCollider takes the drawn mesh by itself, which a phone cannot read: show it the collision shape instead.</summary>
        private static void AddShape(GameObject go, MeshFilter mf, Mesh body)
        {
            Mesh drawn = mf.sharedMesh;
            mf.sharedMesh = body;
            Add<MeshCollider>(go).sharedMesh = body;
            mf.sharedMesh = drawn;
        }

        private const float FrameBudgetSeconds = 0.0014f;
        private const float MinSolidSize = 0.25f;     // smaller than this: not an obstacle (bulbs, cups, wires)
        private const float FlatOverlayHeight = 0.12f; // thinner than this: ground overlay (decals, markings)
        private const float PavementHeight = 0.055f;
        private const float WalkableRoadMinHeight = 0.018f; // real road/asphalt/path slabs (1.8-5.5 cm) above -4.5 cm valley floor
        private const int MaxMeshColliderTriangles = 60000;
        private const float BigObjectSize = 6f;

        private static readonly string[] WalkableGroundKeywords =
        {
            "road", "asphalt", "boulevard", "blvd", "avenue", "promenade", "plaza", "walkway",
            "sidewalk", "path", "paving", "apron", "driveway", "drivelane", "track", "courtyard",
            "ring_", "connector_", "parking"
        };

        private static readonly string[] NonSolidGroundAccents =
        {
            "stripe", "dash", "line", "divider", "marking", "paint", "sign", "bayline",
            "crosswalk", "zebra", "manhole", "inlay", "rug", "carpet", "mat", "border",
            "trim", "gutter", "drain", "puddle", "shadow", "stop"
        };

        private static readonly string[] SlopedOrCurvedMeshKeywords =
        {
            "ramp", "stair", "merdiven", "step", "slope", "hill", "terrain", "ground",
            "bridge", "kopru", "roof", "cati", "dome", "kubbe", "hull", "boat", "ferry",
            "vapur", "rock", "cliff", "shore", "beach", "island", "tunnel", "arch", "kemer"
        };

        private static readonly float[] SweepDelays = { 0.25f, 3f, 12f };
        private static readonly Collider[] OverlapBuf = new Collider[64];

        // Never solid, whatever their shape: leaves, light, water, paint, cloth, wires. Matched at the start of a word.
        private static readonly string[] SoftKeywords =
        {
            "grass", "leaf", "leaves", "foliage", "crown", "reeds", "ivy", "vine", "fish_", "tail_", "brush",
            "decal", "streak", "weathering", "stain", "scuff", "grime", "shadow", "glow", "halo", "flare", "lightbeam", "beam_light", "lightcone", "bulb", "festoon",
            "water", "ocean", "skybox", "cloud", "steam", "smoke", "fog", "mist", "raindrop", "splash", "puddle", "jet_",
            "marking", "lane", "zebra", "crosswalk", "manhole",
            "marker", "arrow", "indicator", "waypoint", "highlight", "outline", "beacon",
            "wire", "cable", "rope", "laundry", "flag", "pennant", "curtain", "carpet", "rug", "cloth", "prayer",
            "propeller", "rotor", "fan_", "kapi", "portal", "portcullis",
            "label", "text", "hologram", "minimap", "icon"
        };

        // Open shapes: their exact shape may block, but one box around them would close the way through.
        private static readonly string[] OpenKeywords =
        {
            "gate", "entrance", "arch", "kemer", "courtyard", "avlu", "canopy", "pergola", "awning", "tente", "gazebo", "bridge", "kopru", "tunnel", "frame"
        };

        // Never skipped by name even if a skip keyword also matches (e.g. "FlagPole", "GatePost").
        private static readonly string[] ForceSolidKeywords = { "pole", "post", "column", "pillar", "bollard", "direk", "mast", "bench", "stand", "table", "chair" };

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
        private readonly HashSet<int> _asleep = new HashSet<int>();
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

            // Districts far from the start are switched off until the player comes near and streets are built on the way:
            // look again after every 40 m (also after fast travel) and now and then in place. Objects already seen cost one hash lookup.
            float begin = Time.time;
            int round = 0, extra = 0;
            float next = begin + SweepDelays[0];
            _sweptAt = PlayerPosition();
            var pause = new WaitForSeconds(0.4f);
            while (true)
            {
                bool arrived = PlayerWentFar();
                if (Time.time >= next || arrived)
                {
                    if (arrived) extra = 2; // districts switch themselves on a moment after the player is there
                    else round++;
                    do
                    {
                        _sweptAt = PlayerPosition();
                        yield return SweepRoutine();
                    }
                    while (PlayerWentFar());
                    next = extra > 0 ? Time.time + (extra-- == 2 ? 0.8f : 3f)
                        : round < SweepDelays.Length ? Mathf.Max(Time.time, begin + SweepDelays[round]) : Time.time + 25f;
                }
                yield return pause;
            }
        }

        private Vector3 _sweptAt;

        private Vector3 PlayerPosition()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            return mode != null && mode.FootController != null ? mode.FootController.transform.position : _sweptAt;
        }

        private bool PlayerWentFar() => (PlayerPosition() - _sweptAt).sqrMagnitude > 40f * 40f;

        /// <summary>Call after spawning new world content at runtime to make it solid immediately.</summary>
        public void CoverHierarchy(Transform root)
        {
            if (root == null) return;
            CollectDoorPoints();
            MeshRenderer[] rends = root.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < rends.Length; i++) TryCover(rends[i]);
        }

        /// <summary>One whole sweep in this frame (checks and tools; the game spreads it over frames).</summary>
        public void SweepNow()
        {
            CollectDoorPoints();
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)) TryCover(r);
        }

        private IEnumerator SweepRoutine()
        {
            int before = _meshColliders + _boxColliders + _trunkColliders;
            CollectDoorPoints();
            MeshRenderer[] rends = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            float frameStart = Time.realtimeSinceStartup;

            // What is around the player first, then the rest of the world.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < rends.Length; i++)
                {
                    MeshRenderer r = rends[i];
                    if (r != null && (pass == 1 || r.bounds.SqrDistance(_sweptAt) < 45f * 45f)) TryCover(r);
                    if (Time.realtimeSinceStartup - frameStart < FrameBudgetSeconds) continue;
                    yield return null;
                    frameStart = Time.realtimeSinceStartup;
                    if (pass == 1 && PlayerWentFar()) yield break; // the caller starts again at the new place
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
            if (!r.enabled && _asleep.Contains(id)) return; // known, still switched off: no strings, no garbage

            MeshFilter mf = go.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) { _processed.Add(id); return; }

            if (BrokenInstance(r)) { _processed.Add(id); return; }
            string n = go.name;

            // Tree trunks: capsule on the tree root (works for every LOD and even when LOD0 is disabled on Low tier).
            if (ContainsAny(n, TrunkKeywords))
            {
                _processed.Add(id);
                CoverTrunk(r);
                return;
            }

            if (!r.enabled) { _asleep.Add(id); return; } // may become enabled later; re-checked on the next sweep
            _processed.Add(id);

            if (go.layer == 5) return; // UI
            if (go.GetComponentInParent<CityHomes>() != null) return; // its rooms bring all their walls
            if (go.TryGetComponent(out Collider own) && !own.isTrigger)
            {
                // A round slab made from the built-in cylinder comes with a capsule that swells into an invisible dome as wide as the slab.
                if (!(own is CapsuleCollider dome) || mesh.name != "Cylinder" || IsMoving(go)) return;
                Vector3 wide = r.bounds.size;
                if (dome.bounds.size.y < wide.y * 1.2f + .15f) return;
                dome.enabled = false;
                Destroy(dome);
            }
            // Static-batched combined meshes span huge areas of empty air; their original parts already have exact colliders.
            if (r.isPartOfStaticBatch || mesh.name.StartsWith("Combined Mesh", StringComparison.OrdinalIgnoreCase)) return;

            if (IsMoving(go)) return;
            if (n == "Details" && go.transform.parent != null && go.transform.parent.name.StartsWith("CityScenery_", StringComparison.Ordinal)) return; // loose flowers of a whole square in one mesh
            if (WorldKit.IsKit(r)) { CoverKit(r, mesh); return; }
            if (IsSoft(r, n)) return;
            if (IsTree(r)) { CoverTrunk(r); return; }

            // Scenery built in code knows which of its parts are solid.
            Mesh body = SceneryMesh.CollisionOf(mesh);
            if (body != null)
            {
                AddShape(go, mf, body);
                _meshColliders++;
                return;
            }
            // Imported models: boxes measured from the real shape.
            Bounds[] measured = WorldKit.MeshBoxes(mesh);
            if (measured != null) { AddBoxes(go, r.bounds, measured); return; }

            // Open 4-legged power pylons / gantries / lattice towers: only solidify the 4 corner legs so the
            // player, bicycles, and cars can walk/drive freely underneath!
            if (ContainsAny(n, OpenPylonKeywords) ||
                (go.transform.parent != null && ContainsAny(go.transform.parent.name, OpenPylonKeywords)))
            {
                CoverOpenPylonLegs(go, mesh.bounds);
                return;
            }

            Bounds wb = r.bounds;
            Vector3 size = wb.size;
            float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (maxDim < MinSolidSize) return;
            bool cube = string.Equals(mesh.name, "Cube", StringComparison.Ordinal);
            bool walkableRoad = (cube || mesh.isReadable) && IsWalkableGroundSlab(n, wb);
            // Pavements, kerbs, roads and steps are thin but feet stand on them; anything thinner (or non-road) is a decal/marking.
            if (!walkableRoad && size.y < (cube || mesh.isReadable ? PavementHeight : FlatOverlayHeight)) return;
            if (!cube && HasOwnBuilder(go)) return;

            if (IsCoveredByParentCollider(go.transform, wb))
            {
                _skippedCovered++;
                return;
            }

            // Analytical BoxCollider for rectangular walkable road/plaza slabs (both Unity Cubes and 24-vert tiled meshes):
            // keeps exact visual top (0 mm foot sink) while extending downward >= 6 cm to prevent high-speed wheel tunneling.
            if (walkableRoad && (cube || mesh.vertexCount <= 24))
            {
                Bounds roadLb = mesh.bounds;
                BoxCollider roadBc = Add<BoxCollider>(go);
                float sy = Mathf.Max(0.001f, Mathf.Abs(go.transform.lossyScale.y));
                float thickY = Mathf.Max(roadLb.size.y, 0.06f / sy);
                roadBc.center = new Vector3(roadLb.center.x, roadLb.max.y - thickY * 0.5f, roadLb.center.z);
                roadBc.size = new Vector3(roadLb.size.x, thickY, roadLb.size.z);
                _boxColliders++;
                return;
            }

            // Fast analytical BoxCollider path for Unity primitives ("Cube", 24 verts) and compact rectangular props:
            // avoids cooking 1,300+ triangle BVH MeshColliders at runtime and speeds up PhysX SphereCasts 5-10x!
            bool isExactUnitCube = cube;
            bool isCompactBoxCandidate = !isExactUnitCube &&
                                         maxDim < 3.4f &&
                                         mesh.vertexCount <= 36 &&
                                         !ContainsAny(n, SlopedOrCurvedMeshKeywords) &&
                                         !BlocksADoor(wb);
            if (isExactUnitCube || isCompactBoxCandidate)
            {
                Bounds cubeLb = mesh.bounds;
                BoxCollider fastBc = Add<BoxCollider>(go);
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
                    MeshCollider mc = Add<MeshCollider>(go);
                    mc.convex = false;
                    mc.sharedMesh = mesh;
                    _meshColliders++;
                    return;
                }
            }

            // Non-readable imported mesh -> oriented box.
            if (ContainsWord(n, OpenKeywords) && maxDim > 1.5f) return;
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
            BoxCollider bc = Add<BoxCollider>(go);
            bc.center = lb.center;
            // Slightly inset XZ by 6% on compact props so players never snag on invisible bounding-box air.
            bc.size = new Vector3(
                Mathf.Max(lb.size.x * 0.94f, 0.05f),
                Mathf.Max(lb.size.y, 0.05f),
                Mathf.Max(lb.size.z * 0.94f, 0.05f));
            _boxColliders++;
        }

        /// <summary>Characters, vehicles, carried and dynamic things bring their own physics.</summary>
        private static bool IsMoving(GameObject go) =>
            go.GetComponentInParent<Rigidbody>() != null ||
                go.GetComponentInParent<CharacterController>() != null ||
                go.GetComponentInParent<Animator>() != null ||
                go.GetComponentInParent<ProceduralHumanoid>() != null ||
                go.GetComponentInParent<DynamicWorldProp>() != null ||
                go.GetComponentInParent<CarryableProp>() != null ||
                // Held in the hand, but not hung on the player: a solid rod pushed the angler off the pier.
                go.GetComponentInParent<OurWorld.Fishing.FishingSession>() != null ||
                go.GetComponentInParent<ServiceTools>() != null ||
                go.GetComponentInParent<Camera>() != null ||
                go.GetComponentInParent<OurWorld.Agro.AgroMachineView>() != null ||
                // Swimming fish: a solid body round every fish stopped the speargun from ever aiming at one.
                go.TryGetComponent(out OurWorld.Fishing.FishVisual _) ||
                go.GetComponentInParent<OurWorld.Diving.DiveLife>() != null ||
                go.GetComponentInParent<SeaTraffic>() != null ||
                go.TryGetComponent(out LakeFishSchool _);

        /// <summary>Areas whose builder already placed walls and leaves passages open: only exact shapes are added there, never a guessed box.</summary>
        private static bool HasOwnBuilder(GameObject go) =>
            go.GetComponentInParent<OurWorld.IslandRules.SelmanCrossing>() != null ||
                go.GetComponentInParent<TrafficSignalNetwork>() != null ||
                go.GetComponentInParent<OurWorld.Agro.AgroManager>() != null ||
                go.GetComponentInParent<LakeScenery>() != null ||
                go.GetComponentInParent<PrisonSystem>() != null ||
                IsInsideAuthoredCompound(go.transform);

        private static readonly string[] KitMovingKeywords = { "_Door", "Farm_Gate", "Pool_Gate", "PastureGate", "CellDoor", "_Flag" };

        /// <summary>WorldKit models bring a few boxes made from their real shape in Blender (WK_Colliders.json).</summary>
        private void CoverKit(MeshRenderer r, Mesh mesh)
        {
            if (!mesh.name.EndsWith("_LOD0", StringComparison.Ordinal)) return;
            if (r.gameObject.GetComponent<Collider>() != null) return;
            if (ContainsAny(mesh.name, KitMovingKeywords) || IsDoorName(r.name)) return;
            if (mesh.isReadable) // natural rock: walk on the rock itself
            {
                Add<MeshCollider>(r.gameObject).sharedMesh = mesh;
                _meshColliders++;
                return;
            }
            string modelName = mesh.name.Substring(0, mesh.name.Length - 5);
            AddBoxes(r.gameObject, r.bounds, WorldKit.CollisionBoxes(modelName));
            CoverBuiltInBalconies(r.gameObject, modelName);
        }

        /// <summary>
        /// WK_Colliders.json only samples the ground band (0.28..2.0 m), so upper-floor cantilevered balconies
        /// and entrance canopies built into house meshes lack colliders. Add exact local slab + 3-side railing
        /// BoxColliders matching scripts/blender/worldkit/houses.py so players can never pass through balconies.
        /// </summary>
        private void CoverBuiltInBalconies(GameObject go, string modelName)
        {
            switch (modelName)
            {
                case "Sultanbeyli_ModernApartman":
                    AddBalconyColliders(go, -3.20f, 5.10f, 1f, 3.43f, 3.50f, 1.15f);
                    AddBalconyColliders(go, -3.20f, 5.10f, 1f, 6.48f, 3.50f, 1.15f);
                    AddBalconyColliders(go, -3.20f, 5.10f, 1f, 9.53f, 3.50f, 1.15f);
                    AddLocalSolidBox(go, new Vector3(0f, 2.77f, 5.75f), new Vector3(2.60f, 0.14f, 1.30f)); // entrance canopy
                    break;
                case "Sultanbeyli_YellowApartman":
                    AddBalconyColliders(go, 0f, 4.90f, 1f, 3.41f, 3.00f, 1.10f);
                    AddBalconyColliders(go, 0f, 4.90f, 1f, 6.46f, 3.00f, 1.10f);
                    AddLocalSolidBox(go, new Vector3(0f, 2.69f, 5.50f), new Vector3(2.50f, 0.14f, 1.20f)); // entrance canopy
                    break;
                case "Sultanbeyli_House81_Rose":
                    AddBalconyColliders(go, 0f, -0.40f, 1f, 3.40f, 2.90f, 1.10f);
                    break;
                case "Sultanbeyli_BlueApartman81":
                    AddBalconyColliders(go, 1.60f, 0.90f, 1f, 3.38f, 4.20f, 1.25f);
                    break;
                case "Sultanbeyli_GreyPinkHouse46":
                    AddBalconyColliders(go, -1.80f, 0.80f, 1f, 3.68f, 3.40f, 1.10f);
                    AddBalconyColliders(go, -1.80f, 0.80f, 1f, 6.68f, 3.40f, 1.10f);
                    break;
                case "Sultanbeyli_WhiteVillaEast":
                    AddBalconyColliders(go, 0f, 1.20f, 1f, 3.40f, 3.60f, 1.35f);
                    break;
                case "Sultanbeyli_PinkApartman":
                    AddBalconyColliders(go, 0f, -4.40f, -1f, 3.30f, 2.60f, 1.00f);
                    AddBalconyColliders(go, 0f, -4.40f, -1f, 6.40f, 2.60f, 1.00f);
                    break;
                case "Sultanbeyli_MahalleApartman":
                    AddBalconyColliders(go, 0f, 4.80f, 1f, 3.47f, 3.60f, 1.10f);
                    AddBalconyColliders(go, 0f, 4.80f, 1f, 6.82f, 3.60f, 1.10f);
                    break;
            }
        }

        private void AddBalconyColliders(GameObject go, float u, float wallZ, float outSign, float topY, float width, float depth)
        {
            const float slabH = 0.16f;
            const float railH = 1.00f;
            const float railT = 0.10f;
            float midZ = wallZ + outSign * (depth * 0.5f);
            float outerZ = wallZ + outSign * (depth - railT * 0.5f);
            float railCenterY = topY + railH * 0.5f;

            // Walkable concrete floor slab + solid front, left and right perimeter railings
            AddLocalSolidBox(go, new Vector3(u, topY - slabH * 0.5f, midZ), new Vector3(width, slabH, depth));
            AddLocalSolidBox(go, new Vector3(u, railCenterY, outerZ), new Vector3(width, railH, railT));
            AddLocalSolidBox(go, new Vector3(u - width * 0.5f + railT * 0.5f, railCenterY, midZ), new Vector3(railT, railH, depth));
            AddLocalSolidBox(go, new Vector3(u + width * 0.5f - railT * 0.5f, railCenterY, midZ), new Vector3(railT, railH, depth));
        }

        private void AddLocalSolidBox(GameObject go, Vector3 center, Vector3 size)
        {
            BoxCollider bc = Add<BoxCollider>(go);
            bc.center = center;
            bc.size = size;
            _boxColliders++;
        }

        private void AddBoxes(GameObject go, Bounds wb, Bounds[] boxes)
        {
            bool filled = IsFilledByParentCollider(go.transform, wb); // then only the steps in front are missing
            if (filled) _skippedCovered++;
            // Something you can walk into and that already has its own walls: only thin parts and steps are added, no filled volume.
            bool enterable = !filled && Mathf.Min(wb.size.x, wb.size.z) > 4.5f && HasAuthoredCollidersInside(wb, go.transform);
            int firstTread = WorldKit.FirstTread(boxes);
            for (int i = 0; i < boxes.Length; i++)
            {
                Vector3 s = RotatedSize(go.transform, Vector3.Scale(boxes[i].size, go.transform.lossyScale));
                bool step = i >= firstTread;
                if (!step && filled) continue;
                if (!step && enterable && Mathf.Min(s.x, s.z) > 1.2f) continue;
                if (!step && BlocksADoor(new Bounds(go.transform.TransformPoint(boxes[i].center), s))) continue;
                BoxCollider bc = Add<BoxCollider>(go);
                bc.center = boxes[i].center;
                bc.size = boxes[i].size;
                _boxColliders++;
            }
        }

        /// <summary>True when a collider of a parent already fills most of this model (a small one somewhere inside does not count).</summary>
        private static bool IsFilledByParentCollider(Transform t, Bounds wb)
        {
            float area = Mathf.Max(0.01f, wb.size.x * wb.size.z * wb.size.y), filled = 0f;
            Transform p = t.parent;
            for (int depth = 0; depth < 4 && p != null; depth++, p = p.parent)
                foreach (Collider c in p.GetComponents<Collider>())
                {
                    if (c.isTrigger || !c.enabled) continue;
                    Vector3 lo = Vector3.Max(c.bounds.min, wb.min), hi = Vector3.Min(c.bounds.max, wb.max), d = Vector3.Max(hi - lo, Vector3.zero);
                    filled += d.x * d.y * d.z;
                }
            return filled > area * 0.7f;
        }

        // A renderer whose transform has no size would make PhysX reject the shape.
        private static bool BrokenInstance(MeshRenderer r)
        {
            Vector3 s = r.transform.lossyScale;
            return Mathf.Abs(s.x) < 1e-4f || Mathf.Abs(s.y) < 1e-4f || Mathf.Abs(s.z) < 1e-4f;
        }

        private static readonly string[] ShrubKeywords = { "bush", "shrub", "flower", "hedge" };

        private static bool IsTree(MeshRenderer r)
        {
            if (ContainsAny(r.name, ShrubKeywords)) return false; // low and dense: a whole body, not a stem
            foreach (Material m in r.sharedMaterials) if (m != null && ContainsAny(m.name, TrunkKeywords)) return true;
            return false;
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
                BoxCollider bc = Add<BoxCollider>(go);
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

            // The tree (or its upgraded root) already blocks: keep the authored collider. A grove further up does not count.
            Vector3 foot = new Vector3(host.position.x, r.bounds.min.y + 0.8f, host.position.z);
            Transform t = host;
            for (int depth = 0; depth < 3 && t != null; depth++, t = t.parent)
                foreach (Collider existing in t.GetComponents<Collider>())
                    if (!existing.isTrigger && existing.enabled && existing.bounds.Contains(foot) && existing.bounds.size.x < 5f && existing.bounds.size.z < 5f) return;
            if (host.GetComponentInParent<Rigidbody>() != null) return;

            Bounds wb = r.bounds;
            float height = Mathf.Clamp(wb.size.y * 0.45f, 1.6f, 3.4f);
            // A cypress is green down to the ground: its column blocks, not just the thin stem inside.
            bool column = wb.size.y > Mathf.Min(wb.size.x, wb.size.z) * 2.5f && Mathf.Min(wb.size.x, wb.size.z) > 0.7f;
            float radius = Mathf.Clamp(Mathf.Min(wb.size.x, wb.size.z) * (column ? 0.3f : 0.06f), 0.18f, column ? 0.8f : 0.55f);

            CapsuleCollider cc = Add<CapsuleCollider>(host.gameObject);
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

        /// <summary>For the box generator: an imported model that should block and does not move.</summary>
        public static bool WantsBoxes(MeshRenderer r) => !IsMoving(r.gameObject) && !IsSoft(r, r.name) && !IsTree(r) && !ContainsAny(r.name, TrunkKeywords);

        private static bool IsWalkableGroundSlab(string goName, Bounds wb)
        {
            Vector3 s = wb.size;
            if (s.y < WalkableRoadMinHeight || s.y >= PavementHeight) return false;
            if (wb.min.y < -0.30f || wb.max.y > 0.40f) return false;
            if (Mathf.Min(s.x, s.z) < 1.5f || Mathf.Max(s.x, s.z) < 3.0f) return false;
            if (ContainsWord(goName, NonSolidGroundAccents)) return false;
            return ContainsWord(goName, WalkableGroundKeywords);
        }

        private static bool IsSoft(MeshRenderer r, string goName)
        {
            if (ContainsAny(goName, ForceSolidKeywords)) return false;
            if (IsDoorName(goName) || ContainsWord(goName, SoftKeywords)) return true;
            // Tree LOD2 billboards are foliage; advertising billboards stay solid.
            if (goName.IndexOf("billboard", StringComparison.OrdinalIgnoreCase) >= 0 &&
                goName.IndexOf("lod", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            Transform p = r.transform.parent;
            if (p != null && (IsDoorName(p.name) || p.name.IndexOf("Weathering", StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            Material m = r.sharedMaterial;
            if (m != null)
            {
                if (ContainsWord(m.name, SoftMaterials)) return true;
                string sh = m.shader != null ? m.shader.name : string.Empty;
                if (sh.IndexOf("Particle", StringComparison.OrdinalIgnoreCase) >= 0 || sh.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sh.IndexOf("Ocean", StringComparison.OrdinalIgnoreCase) >= 0 || sh.IndexOf("Bosphorus", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (sh.IndexOf("Unlit", StringComparison.OrdinalIgnoreCase) >= 0 && m.renderQueue >= 3000))
                {
                    return true; // water and transparent unlit VFX
                }
            }
            return goName.StartsWith("StreetDecals_Cell", StringComparison.Ordinal) ||
                goName.StartsWith("FacadeKit_Cell", StringComparison.Ordinal) ||
                goName.StartsWith("AtlasFacade", StringComparison.Ordinal) ||
                goName.StartsWith("AtlasLettering", StringComparison.Ordinal);
        }

        private static readonly string[] SoftMaterials = { "grass", "leaf", "leaves", "foliage", "decal", "shadow", "glow", "halo", "water", "smoke" };

        /// <summary>Like ContainsAny, but the keyword has to begin a word: "arch" is in Farm_Arch and not in March, "lane" not in Plane.</summary>
        private static bool ContainsWord(string text, string[] keywords)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < keywords.Length; i++)
            {
                int at = -1;
                while ((at = text.IndexOf(keywords[i], at + 1, StringComparison.OrdinalIgnoreCase)) >= 0)
                    if (at == 0 || !char.IsLetter(text[at - 1]) || (char.IsUpper(text[at]) && !char.IsUpper(text[at - 1]))) return true;
            }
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
            // One block standing in for the whole building: nobody gets in there anyway.
            for (int i = 0; i < count; i++)
                if (OverlapBuf[i] is BoxCollider block && block.transform != self && block.attachedRigidbody == null && block.bounds.size.y > 2f &&
                    block.bounds.size.x > wb.size.x * 0.5f && block.bounds.size.z > wb.size.z * 0.5f) return false;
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
