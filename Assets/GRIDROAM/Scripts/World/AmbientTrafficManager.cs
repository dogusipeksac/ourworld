using OurWorld.IslandRules;
using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    [Serializable]
    public class TrafficStopLine
    {
        public Vector3 stopPosition;
        public Vector3 approachDirection = Vector3.forward;
        public TrafficLightCycler trafficLight;
    }

    /// <summary>
    /// Spawns and recycles lightweight ambient traffic vehicles strictly within a radius around the player
    /// using SimpleObjectPool. Stops at red traffic light stop lines and brakes smoothly for the player car,
    /// pedestrians, and other vehicles within an 8 m forward SphereCast.
    /// </summary>
    public class AmbientTrafficManager : MonoBehaviour
    {
        public static AmbientTrafficManager Instance { get; private set; }

        [Header("Pooled Prefab")]
        [SerializeField] private GameObject trafficVehiclePrefab;
        [SerializeField] private GameObject drivableReplacementPrefab;
        /// <summary>The WheelCollider drivable car used for hijacks; other systems (valet) spawn customer cars from it.</summary>
        public GameObject DrivableCarPrefab => drivableReplacementPrefab;
        /// <summary>Lightweight ambient traffic car visual prefab shared with Istanbul city districts.</summary>
        public GameObject TrafficVehiclePrefab => trafficVehiclePrefab;
        [SerializeField] private int poolPrewarmCount = 14;

        [Header("Density & Distance Culling")]
        [SerializeField] private int maxActiveLowTier = 4;
        [SerializeField] private int maxActiveMediumTier = 8;
        [SerializeField] private float activeRadius = 135f;
        [SerializeField] private float minSpawnDistanceFromPlayer = 22f;
        [SerializeField] private float cruiseSpeed = 11.0f;
        [SerializeField] private float obstacleStopDistance = 7.2f;

        [Header("Looping Coastal Route Waypoints & Signal Stop Lines")]
        [SerializeField] private List<Transform> loopWaypoints = new List<Transform>();
        [SerializeField] private List<TrafficStopLine> stopLines = new List<TrafficStopLine>();

        [SerializeField] private Material crossingPaint, crossingMetal, crossingLens;

        private class ActiveAgent
        {
            public GameObject Go;
            public Rigidbody Rb;
            public int WaypointIndex;
            public float TargetCruiseSpeed;
            public float CurrentSpeed;
            public float PrevSpeed;
            public float BlockedByPlayerSeconds;
            public float HornCooldown;
            public float JammedSeconds;
            public float YieldCreepSeconds;
            public List<Renderer> HeadlightRenderers;
            public List<Renderer> TaillightRenderers;
            public List<Transform> WheelTransforms;
            public Transform BodyVisual;
            public float BodyPitch;
            public float RainSprayTimer;
            public bool LastNightLightState;
            public bool LastBrakingLightState;
            public bool LightsInit;
            public readonly LanePassing Pass = new LanePassing();
            public float LettingThrough;
        }

        /// <summary>
        /// The corners of the town loop. Every leg keeps to the right half of its road (see IslandRoads), as the bus and the taxi do;
        /// when these ran on the wrong side they met the bus head on and nobody could move.
        /// </summary>
        public static readonly Vector3[] TownLoopCorners =
        {
            // Mürşit east, Udeh north, Havadis west, Seyyid Kutup south to the end, Kadife east, Udeh north, Selman west, Seyyid Kutup north
            new Vector3(-83.65f, 0.05f, 44.4f), new Vector3(100.5f, 0.05f, 44.4f), new Vector3(100.5f, 0.05f, 187.2f), new Vector3(-86.5f, 0.05f, 187.2f),
            new Vector3(-86.5f, 0.05f, -187.2f), new Vector3(100.5f, 0.05f, -187.2f), new Vector3(100.5f, 0.05f, 1.7f), new Vector3(-83.65f, 0.05f, 1.7f),
            // the same north half again, then Selman east, Udeh south, Kadife west, Seyyid Kutup north
            new Vector3(-83.65f, 0.05f, 44.4f), new Vector3(100.5f, 0.05f, 44.4f), new Vector3(100.5f, 0.05f, 187.2f), new Vector3(-86.5f, 0.05f, 187.2f),
            new Vector3(-86.5f, 0.05f, -1.7f), new Vector3(97.5f, 0.05f, -1.7f), new Vector3(97.5f, 0.05f, -184.8f), new Vector3(-83.65f, 0.05f, -184.8f)
        };

        /// <summary>Rounds the corners off and puts a point on every 24 metres of the straights.</summary>
        public static List<Vector3> SmoothLoop(IReadOnlyList<Vector3> corners)
        {
            var pts = new List<Vector3>(160); int n = corners.Count;
            var from = new Vector3[n]; var to = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = (corners[i] - corners[(i + n - 1) % n]).normalized, b = (corners[(i + 1) % n] - corners[i]).normalized;
                float r = Vector3.Cross(a, b).y > 0f ? 4.2f : 5.5f;      // to the right it is the tight one
                from[i] = corners[i] - a * r; to[i] = corners[i] + b * r;
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 centre = from[i] + to[i] - corners[i];
                for (int k = 0; k <= 5; k++) pts.Add(centre + Vector3.Slerp(from[i] - centre, to[i] - centre, k / 5f));
                Vector3 next = from[(i + 1) % n]; float len = Vector3.Distance(to[i], next); int parts = Mathf.Max(1, Mathf.RoundToInt(len / 24f));
                for (int k = 1; k < parts; k++) pts.Add(Vector3.Lerp(to[i], next, k / (float)parts));
            }
            return pts;
        }

        private void UseTownLoop()
        {
            var holder = new GameObject("TownLoop").transform; holder.SetParent(transform, false);
            loopWaypoints = new List<Transform>();
            foreach (Vector3 p in SmoothLoop(TownLoopCorners))
            {
                Transform t = new GameObject("WP").transform; t.SetParent(holder, false); t.position = p; loopWaypoints.Add(t);
            }
        }

        private Vector3 LegDir(int waypoint)
        {
            int n = loopWaypoints.Count;
            Vector3 d = loopWaypoints[waypoint % n].position - loopWaypoints[(waypoint + n - 1) % n].position; d.y = 0f;
            return d.normalized;
        }

        /// <summary>Metres until the road bends.</summary>
        private float StraightAhead(int waypoint, float toWaypoint)
        {
            Vector3 dir = LegDir(waypoint);
            for (int k = 1; k < 5 && toWaypoint < 90f; k++)
            {
                if (Vector3.Dot(dir, LegDir(waypoint + k)) < .995f) return toWaypoint;
                toWaypoint += Vector3.Distance(loopWaypoints[(waypoint + k - 1) % loopWaypoints.Count].position, loopWaypoints[(waypoint + k) % loopWaypoints.Count].position);
            }
            return toWaypoint;
        }

        private void Retire(int i)
        {
            ActiveAgent agent = _activeAgents[i];
            if (agent.BodyVisual != null) agent.BodyVisual.localRotation = Quaternion.identity;
            LanePassing.Unregister(agent.Go.transform);
            _pool.Release(agent.Go);
            _activeAgents.RemoveAt(i);
            agent.Go = null;
            agent.Rb = null;
            _agentPool.Push(agent);
        }

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private readonly Dictionary<Renderer, Material[]> _lightOrigMats = new Dictionary<Renderer, Material[]>(128);
        private Camera _cachedMainCam;

        public struct ColliderMeta
        {
            public bool IsGroundOrRoadName;
            public bool IsVehicle;
            public Transform VehicleTransform;
            public bool IsPedestrian;
            public bool IsPlayerOrCyclist;
            public bool IsAnimalOrPed;
            public SedanVehicleController Sedan;
        }

        private static readonly Dictionary<int, ColliderMeta> _colliderMetaCache = new Dictionary<int, ColliderMeta>(512);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticTrafficCaches()
        {
            _colliderMetaCache.Clear();
        }

        public IReadOnlyList<TrafficStopLine> StopLines => stopLines;
        private bool IsInView(Vector3 p)
        {
            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled) _cachedMainCam = Camera.main;
            Camera cam = _cachedMainCam;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(p + Vector3.up * 0.8f);
            return v.z > -3f && v.x > -0.2f && v.x < 1.2f && v.y > -0.2f && v.y < 1.2f;
        }

        private Collider _lastObstacle;
        /// <summary>What makes the given traffic car stand still, for the playtest bot.</summary>
        public string WhyStanding(Transform car)
        {
            foreach (ActiveAgent a in _activeAgents)
            {
                if (a.Go == null || !car.IsChildOf(a.Go.transform)) continue;
                Transform t = a.Go.transform;
                Vector3 to = loopWaypoints[a.WaypointIndex].position - t.position; to.y = 0f;
                _lastObstacle = null;
                bool hit = HasForwardObstacle(t, to.normalized, 8f, null, out _, out _, out _);
                float gap = StopLineGap(t.position, to.normalized, out bool red, out bool occupied);
                return $"car {t.position} to waypoint {loopWaypoints[a.WaypointIndex].position}: red={red} crossing={occupied} gap={gap:0.0} obstacle={(hit && _lastObstacle != null ? _lastObstacle.transform.root.name + "/" + _lastObstacle.name + " " + _lastObstacle.bounds : "none")}";
            }
            return "";
        }
        public int ActiveVehicleCount => _activeAgents.Count;

        public bool TryGetActiveVehicleState(int index, out Vector3 worldPos, out Vector3 forward, out float speedMs)
        {
            worldPos = Vector3.zero;
            forward = Vector3.forward;
            speedMs = 0f;
            if (index < 0 || index >= _activeAgents.Count) return false;
            ActiveAgent a = _activeAgents[index];
            if (a == null || a.Go == null || !a.Go.activeInHierarchy) return false;
            worldPos = a.Go.transform.position;
            forward = a.Go.transform.forward;
            speedMs = a.CurrentSpeed;
            return true;
        }

        private sealed class CachedVehicleVisuals
        {
            public List<Renderer> HeadlightRenderers;
            public List<Renderer> TaillightRenderers;
            public List<Transform> WheelTransforms;
            public Transform BodyVisual;
        }

        private readonly Dictionary<GameObject, CachedVehicleVisuals> _visualCache = new Dictionary<GameObject, CachedVehicleVisuals>(16);
        private readonly Stack<ActiveAgent> _agentPool = new Stack<ActiveAgent>(16);
        private readonly RaycastHit[] _castHits = new RaycastHit[8];
        private readonly Collider[] _bumperOverlapHits = new Collider[8];
        private SimpleObjectPool _pool;
        private readonly List<ActiveAgent> _activeAgents = new List<ActiveAgent>();
        private int _currentMaxActive;
        private float _spawnCheckTimer;

        private int _hijackedCounter;
        private int _spawnPaintSeq;
        private int _lastSpawnPaintIdx = -1;

        public void Configure(
            GameObject prefab,
            List<Transform> waypoints,
            List<TrafficStopLine> signalStops = null,
            GameObject drivablePrefab = null)
        {
            trafficVehiclePrefab = prefab;
            loopWaypoints = waypoints;
            if (signalStops != null)
            {
                stopLines = signalStops;
            }
            if (drivablePrefab != null)
            {
                drivableReplacementPrefab = drivablePrefab;
            }
        }

        public void SetStopLines(List<TrafficStopLine> signalStops)
        {
            stopLines = signalStops != null ? signalStops : new List<TrafficStopLine>();
        }

        public void RegisterStopLines(IReadOnlyList<TrafficStopLine> additional)
        {
            if (additional == null || additional.Count == 0) return;
            if (stopLines == null) stopLines = new List<TrafficStopLine>(additional.Count);
            for (int i = 0; i < additional.Count; i++)
            {
                TrafficStopLine line = additional[i];
                if (line != null && !stopLines.Contains(line))
                {
                    stopLines.Add(line);
                }
            }
        }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (crossingPaint && crossingMetal && crossingLens && stopLines.Count == 0 && SelmanCrossing.Instance == null)
            {
                var crossing = new GameObject("Selman Yaya Geçidi");
                crossing.transform.SetParent(transform, false);
                crossing.AddComponent<SelmanCrossing>().Build(stopLines, crossingPaint, crossingMetal, crossingLens);
            }
            _currentMaxActive = maxActiveMediumTier;
            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.OnTierChanged += HandleGraphicsTierChanged;
                HandleGraphicsTierChanged(GraphicsProfileManager.Instance.CurrentTier);
            }

            if (trafficVehiclePrefab != null && loopWaypoints != null && loopWaypoints.Count >= 2)
            {
                UseTownLoop();
                _pool = new SimpleObjectPool(trafficVehiclePrefab, transform, poolPrewarmCount);
                if (PlayerModeController.Instance != null)
                {
                    PlayerModeController.Instance.RefreshInteractablesCache();
                }
            }

            StartCoroutine(MakeAllWorldCarsDrivableRoutine());
        }

        private System.Collections.IEnumerator MakeAllWorldCarsDrivableRoutine()
        {
            yield return new WaitForSeconds(2.1f);
            if (drivableReplacementPrefab == null) yield break;

            int added = 0;
            int inspected = 0;
            GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            var stack = new Stack<Transform>(256);
            for (int r = 0; r < roots.Length; r++)
            {
                GameObject rg = roots[r];
                if (rg == null || !rg.activeInHierarchy) continue;
                string rn = rg.name;
                // Skip massive procedural street/building/NPC/UI hierarchies that contain zero static parked cars
                if (rn == "OurWorld_HamidiyeFullStreetNetwork" ||
                    rn == "OurWorld_LivingNeighborhoodPopulator" ||
                    rn == "OurWorld_IstanbulDiverseCitizens" ||
                    rn == "OurWorld_FacadeDetailDresser" ||
                    rn == "OurWorld_StreetSurfaceDetailer" ||
                    rn == "OurWorld_IstanbulAtmosphereVFX" ||
                    rn == "GRIDROAM_HUD")
                {
                    continue;
                }
                stack.Push(rg.transform);
            }

            while (stack.Count > 0)
            {
                Transform tr = stack.Pop();
                if (tr == null) continue;
                string n = tr.name;
                bool isCarRoot = n.IndexOf("ParkedCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 n.IndexOf("MallCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 n.IndexOf("StaticCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 n.IndexOf("ValetCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 n.IndexOf("ShowroomCar", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isCarRoot)
                {
                    if (tr.GetComponentInParent<SedanVehicleController>() == null &&
                        tr.GetComponentInParent<InteractableTrigger>() == null &&
                        tr.GetComponentInChildren<Renderer>(true) != null)
                    {
                        InteractableTrigger trig = tr.gameObject.AddComponent<InteractableTrigger>();
                        trig.Configure(InteractableKind.TownVehicle, $"world_car_{added:00}", "ui.btn.drive", 4.2f);
                        added++;
                    }
                    continue;
                }

                int childCount = tr.childCount;
                for (int c = 0; c < childCount; c++)
                {
                    Transform ch = tr.GetChild(c);
                    if (ch != null) stack.Push(ch);
                }

                if ((++inspected & 511) == 0)
                {
                    yield return null;
                }
            }

            if (added > 0 && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RefreshInteractablesCache();
            }
        }

        private void OnDestroy()
        {
            _colliderMetaCache.Clear();
            _cachedMainCam = null;
            if (Instance == this)
            {
                Instance = null;
            }
            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.OnTierChanged -= HandleGraphicsTierChanged;
            }
        }

        /// <summary>
        /// Converts an active ambient traffic car into a real WheelCollider drivable vehicle
        /// so the player can enter and drive ANY moving car in the open world.
        /// </summary>
        public SedanVehicleController TryHijackTrafficCar(GameObject trafficCarObj)
        {
            return TryHijackTrafficCar(trafficCarObj, out _, autoEjectOccupants: true);
        }

        public SedanVehicleController TryHijackTrafficCar(
            GameObject trafficCarObj,
            out VehicleOccupants.OccupantSnapshot evictedOccupants,
            bool autoEjectOccupants = false)
        {
            evictedOccupants = default;
            if (trafficCarObj == null || drivableReplacementPrefab == null)
            {
                return null;
            }

            ActiveAgent found = null;
            int foundIdx = -1;
            for (int i = 0; i < _activeAgents.Count; i++)
            {
                ActiveAgent agent = _activeAgents[i];
                if (agent.Go == null) continue;
                if (agent.Go == trafficCarObj || trafficCarObj.transform.IsChildOf(agent.Go.transform))
                {
                    found = agent;
                    foundIdx = i;
                    break;
                }
            }

            bool isLoopTraffic = found != null;
            Vector3 pos;
            Quaternion rot;
            Color? preservedPaint = null;
            var originalRig = trafficCarObj.GetComponentInParent<VehicleRig>();
            var preservedModel = originalRig ? originalRig.Style : CoachStyle.Classic;

            if (isLoopTraffic)
            {
                VehicleOccupants.TryCaptureOccupants(found.Go, out evictedOccupants);
                preservedPaint = TrySampleCarBodyColor(found.Go);
                pos = found.Go.transform.position;
                rot = found.Go.transform.rotation;
                LanePassing.Unregister(found.Go.transform);
                if (_pool != null)
                {
                    _pool.Release(found.Go);
                }
                else
                {
                    found.Go.SetActive(false);
                }
                // Sync PhysX immediately so the deactivated traffic car collider cannot collide with the spawned replacement!
                Physics.SyncTransforms();
                _activeAgents.RemoveAt(foundIdx);
            }
            else
            {
                // Universal support: convert ANY moving or parked car on the entire map (Istanbul traffic,
                // parked neighborhood cars, yellow taxis, etc.) into a real WheelCollider drivable car!
                Transform rootTr = originalRig != null ? originalRig.transform : trafficCarObj.transform;
                InteractableTrigger existingTrig = trafficCarObj.GetComponentInParent<InteractableTrigger>();
                if (existingTrig != null && (originalRig == null || !existingTrig.transform.IsChildOf(rootTr)))
                {
                    rootTr = existingTrig.transform;
                }

                VehicleOccupants.TryCaptureOccupants(rootTr.gameObject, out evictedOccupants);
                pos = rootTr.position;
                rot = rootTr.rotation;
                preservedPaint = TrySampleCarBodyColor(rootTr.gameObject);
                // Destroy() is deferred until end-of-frame: strip colliders & deactivate immediately so the new car
                // does NOT spawn inside the old collider and catapult into the sky!
                SedanVehicleController.DisableHierarchyCollidersImmediate(rootTr.gameObject, disableColliders: true);
                Destroy(rootTr.gameObject);
            }

            // Snap cleanly onto real road ground (never car roofs or floating elevations) and verify footprint clearance.
            Quaternion uprightRot = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            bool onBridge = pos.x >= -769f && pos.x <= -551f && Mathf.Abs(pos.z) < 9f;
            float spawnMinY = onBridge ? pos.y - 1.5f : Mathf.Min(-0.35f, pos.y - 1.2f);
            float spawnMaxY = onBridge ? pos.y + 1.2f : Mathf.Max(1.15f, pos.y + 0.6f);
            Vector3 groundedPos = pos;
            if (SedanVehicleController.TrySampleDrivableGroundY(
                    pos, pos.y + 4.5f, 10f, spawnMinY, spawnMaxY, null,
                    out float roadGroundY, rejectWater: !onBridge, allowUnderRoof: pos.y < -1.5f))
            {
                groundedPos = new Vector3(pos.x, roadGroundY + SedanVehicleController.VehicleGroundClearanceY, pos.z);
            }
            else
            {
                groundedPos = new Vector3(pos.x, Mathf.Max(0.08f, pos.y), pos.z);
            }
            Vector3 spawnPos = SedanVehicleController.IsVehicleFootprintClear(
                new Vector3(groundedPos.x, groundedPos.y - SedanVehicleController.VehicleGroundClearanceY, groundedPos.z), uprightRot)
                ? groundedPos
                : SedanVehicleController.FindClearSpot(null, groundedPos, uprightRot);

            _hijackedCounter++;
            GameObject drivableGo = Instantiate(drivableReplacementPrefab, spawnPos, uprightRot);
            drivableGo.name = $"HijackedTrafficCar_{_hijackedCounter:00}";
            drivableGo.SetActive(true);
            SedanVehicleController controller = drivableGo.GetComponent<SedanVehicleController>();
            if (controller != null)
            {
                controller.ApplyTrafficModel(preservedModel);
                controller.TeleportAndReset(spawnPos, uprightRot);
            }
            if (preservedPaint.HasValue)
            {
                ApplyCarBodyColor(drivableGo, preservedPaint.Value);
            }
            InteractableTrigger trig = drivableGo.GetComponent<InteractableTrigger>();
            if (trig == null)
            {
                trig = drivableGo.AddComponent<InteractableTrigger>();
            }
            trig.Configure(InteractableKind.TownVehicle, $"traffic_car_{_hijackedCounter:00}", "ui.btn.drive", 4.2f);

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RefreshInteractablesCache();
            }

            // Real-world carjacking consequence whenever ANY occupied moving vehicle (Selman or Istanbul/District!) is stolen
            bool wasOccupied = isLoopTraffic || evictedOccupants.HasDriver || evictedOccupants.HasPassenger;
            bool en = LocalizationService.IsEnglish;
            RealWorldDetailsSystem.PlayCarAlarmChirp(pos, highTone: true);
            if (wasOccupied)
            {
                if (autoEjectOccupants && (evictedOccupants.HasDriver || evictedOccupants.HasPassenger))
                {
                    VehicleHijackEjection.SpawnEvictedOccupants(drivableGo.transform, evictedOccupants, controller);
                }
                NpcWorldAwareness.NotifyViolence(pos, pos, null);
                NeighborhoodConsequenceSystem conseq = NeighborhoodConsequenceSystem.EnsureInstance();
                conseq.PlayZabitaWhistle(0.62f);
                conseq.ReportOffense(
                    NeighborhoodOffenseKind.CarTheft,
                    pos,
                    en ? "Stolen Traffic Car" : "Trafikten Alınan Araç",
                    repPenalty: 20,
                    immediateFineTl: 70,
                    heatDelta: 1.75f);
                if (evictedOccupants.HasPassenger)
                {
                    PlayerModeController.Instance?.RaiseStatusMessage(en
                        ? "🚨 You pulled the driver out and the passenger bailed in panic! Municipal Security alerted (-70 ₺ · -20 Reputation)."
                        : "🚨 Sürücüyü koltuktan attın, yanındaki yolcu da panikle inip kaçtı! Zabıta ihbar edildi (-70 ₺ · -20 Saygınlık).");
                }
                else
                {
                    PlayerModeController.Instance?.RaiseStatusMessage(en
                        ? "🚨 You pulled the driver out and took the car! Municipal Security alerted (-70 ₺ · -20 Reputation)."
                        : "🚨 Sürücüyü koltuktan atıp arabaya bindin! Zabıta ihbar edildi (-70 ₺ · -20 Saygınlık).");
                }
            }
            else
            {
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? "🚗 Hopped into the parked car! Ready to drive."
                    : "🚗 Park halindeki araca bindin! Sürmeye hazırsın.");
            }

            return controller;
        }

        private static Color? TrySampleCarBodyColor(GameObject car)
        {
            if (car == null) return null;
            if (car.TryGetComponent(out VehicleRig rig) && rig.PaintOverride.HasValue) return rig.PaintOverride.Value;
            Renderer[] rends = car.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || r.sharedMaterial == null) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("body") || n.Contains("chassis") || n.Contains("hood") || n.Contains("roof"))
                {
                    if (r.sharedMaterial.HasProperty("_BaseColor")) return r.sharedMaterial.GetColor("_BaseColor");
                    return r.sharedMaterial.color;
                }
            }
            return null;
        }

        private static readonly Dictionary<(Material, Color32), Material> HijackPaintCache = new();

        private static void ApplyCarBodyColor(GameObject car, Color paint)
        {
            if (car == null) return;
            Color32 keyCol = paint;
            Renderer[] rends = car.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || r.sharedMaterial == null) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("body") || n.Contains("chassis") || n.Contains("hood") || n.Contains("roof"))
                {
                    var key = (r.sharedMaterial, keyCol);
                    if (!HijackPaintCache.TryGetValue(key, out Material m) || m == null)
                    {
                        m = new Material(r.sharedMaterial) { enableInstancing = true };
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", paint);
                        m.color = paint;
                        HijackPaintCache[key] = m;
                    }
                    r.sharedMaterial = m;
                }
            }
        }

        private void HandleGraphicsTierChanged(GraphicsTier tier)
        {
            int target = tier switch
            {
                GraphicsTier.Low => maxActiveLowTier,
                GraphicsTier.High => maxActiveMediumTier + 3,
                GraphicsTier.Ultra => maxActiveMediumTier + 5,
                _ => maxActiveMediumTier
            };
            if (Application.platform == RuntimePlatform.Android)
            {
                int androidCap = tier switch
                {
                    GraphicsTier.Low => 4,
                    GraphicsTier.High => 10,
                    GraphicsTier.Ultra => 12,
                    _ => 8
                };
                target = Mathf.Min(target, androidCap);
            }
            _currentMaxActive = target;
            // Let excess cars leave through the normal distance cull instead of popping out.
        }

        private static readonly string[] trHorns =
        {
            "Yoldan çekilsene kardeşim!",
            "Trafiği tıkama, yürü!",
            "Korna basıyorum, kenara geç!"
        };
        private static readonly string[] enHorns =
        {
            "Hey! Get out of the road!",
            "Don't block traffic, move aside!",
            "Beep beep! Clear the lane!"
        };

        private void Update()
        {
            if (_pool == null || loopWaypoints == null || loopWaypoints.Count < 2)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0.00001f) return;

            Vector3 playerPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : Vector3.zero;

            bool isNight = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
            bool isEn = LocalizationService.IsEnglish;

            for (int i = _activeAgents.Count - 1; i >= 0; i--)
            {
                ActiveAgent agent = _activeAgents[i];
                if (agent.Go == null)
                {
                    _activeAgents.RemoveAt(i);
                    continue;
                }

                UpdateAgentNightHeadlights(agent, isNight);

                float distToPlayer = Vector3.Distance(agent.Go.transform.position, playerPos);
                if (distToPlayer > activeRadius)
                {
                    Retire(i);
                    continue;
                }

                // The place in the lane; while passing something the car itself is beside it.
                Vector3 lanePos = agent.Go.transform.position - Vector3.Cross(LegDir(agent.WaypointIndex), Vector3.up) * agent.Pass.Side;
                Vector3 toTarget = Vector3.zero;
                float remaining = 0f;
                for (int hop = 0; hop < 4; hop++)
                {
                    toTarget = loopWaypoints[agent.WaypointIndex].position - lanePos;
                    toTarget.y = 0f;
                    remaining = toTarget.magnitude;
                    if (remaining > 0.8f && Vector3.Dot(toTarget, LegDir(agent.WaypointIndex)) > 0f) break;
                    agent.WaypointIndex = (agent.WaypointIndex + 1) % loopWaypoints.Count;
                }
                if (remaining < 0.05f) continue;

                Vector3 dir = toTarget / remaining;
                float straight = StraightAhead(agent.WaypointIndex, remaining);
                Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
                Quaternion nextRot = Quaternion.Slerp(agent.Go.transform.rotation, desiredRot, dt * 5f);

                float gap = StopLineGap(agent.Go.transform.position, dir, out bool redLight, out bool crossingOccupied);
                bool crossingHold = redLight || crossingOccupied;
                float dynStopDist = Mathf.Clamp(obstacleStopDistance + agent.CurrentSpeed * 0.36f, 5.8f, 11.5f);
                // Round a bend it only matters what is right ahead: further on the look leaves the road and ends in a lamp post.
                bool inBend = Vector3.Dot(LegDir(agent.WaypointIndex), LegDir(agent.WaypointIndex + 1)) < .995f && remaining < 3f;
                dynStopDist = inBend ? 2.2f : Mathf.Min(dynStopDist, straight + 2.2f);
                bool obstacle = HasForwardObstacle(agent.Go.transform, dir, dynStopDist, agent.Pass.Around, out bool immediateBumperBlock, out bool blockedByPlayer, out bool blockedByPedOrAnimal);
                float limit = StreetRules.ApproachSpeed(agent.TargetCruiseSpeed, gap, redLight, crossingOccupied, false);
                limit = Mathf.Min(limit, Mathf.Sqrt(5.5f * 5.5f + 7f * (inBend ? 0f : straight)));
                bool turnsLeft = straight < 7f && straight > .4f && !inBend && Vector3.Cross(LegDir(agent.WaypointIndex), LegDir(agent.WaypointIndex + 1)).y < -.05f;
                if (turnsLeft && agent.LettingThrough < 9f && LanePassing.MustLetThrough(agent.Go.transform, dir, agent.LettingThrough < 3f)) { agent.LettingThrough += dt; limit = 0f; }
                else if (!turnsLeft) agent.LettingThrough = 0f;
                agent.Pass.Step(agent.Go.transform, dir, _lastObstacle, obstacle || immediateBumperBlock, Mathf.Min(straight, gap), agent.CurrentSpeed * dt, dt);
                if (agent.Pass.Passing) { limit = Mathf.Min(limit, 5f); agent.BlockedByPlayerSeconds = 0f; }
                bool mustStop = obstacle || immediateBumperBlock || limit < 0.01f;

                if (agent.HornCooldown > 0f) agent.HornCooldown -= dt;

                // Deadlock & mid-road stall protection: cars must wait for red lights, crosswalks & player,
                // but must NEVER freeze indefinitely in the middle of the road due to corner locks or lingering blockers!
                bool stalledByTrafficOrProp = (obstacle || immediateBumperBlock) && !crossingHold && !blockedByPlayer;
                agent.JammedSeconds = stalledByTrafficOrProp ? agent.JammedSeconds + dt : 0f;

                if (stalledByTrafficOrProp && agent.JammedSeconds > 2.4f && agent.HornCooldown <= 0f)
                {
                    // Gentle warning honk alerts nearby pedestrians/animals to step onto the sidewalk!
                    agent.HornCooldown = 5.5f;
                    NpcWorldAwareness.NotifyHorn(agent.Go.transform.position, dir);
                }

                // If jammed off-screen or far enough away, recycle quickly so lanes stay fluid
                if (agent.JammedSeconds > 6.5f && (distToPlayer > 22f && !IsInView(agent.Go.transform.position)))
                {
                    Retire(i);
                    continue;
                }

                // Even while in view, break persistent non-player mid-road deadlocks after 7.5s by creeping cleanly past
                // non-bumper blockers; one that is boxed in goes back to the pool as soon as nobody looks (never in plain view).
                if (stalledByTrafficOrProp && !blockedByPedOrAnimal && agent.JammedSeconds > 7.5f && !immediateBumperBlock)
                {
                    agent.YieldCreepSeconds = 1.6f;
                    agent.JammedSeconds = 0f;
                }
                else if (stalledByTrafficOrProp && agent.JammedSeconds > 14.0f && !IsInView(agent.Go.transform.position))
                {
                    Retire(i);
                    continue;
                }

                if (agent.YieldCreepSeconds > 0f)
                {
                    agent.YieldCreepSeconds -= dt;
                    if (!crossingHold && !blockedByPlayer && !blockedByPedOrAnimal && !immediateBumperBlock)
                    {
                        obstacle = false;
                        mustStop = limit < 0.01f;
                    }
                }

                if (!crossingHold && !blockedByPedOrAnimal && blockedByPlayer && distToPlayer < 14f)
                {
                    agent.BlockedByPlayerSeconds += dt;
                    if (agent.BlockedByPlayerSeconds >= 1.45f && agent.HornCooldown <= 0f)
                    {
                        agent.HornCooldown = 5.5f;
                        agent.BlockedByPlayerSeconds = 0.4f;
                        GameFeelAudio.PlayCarHorn();
                        string line = isEn
                            ? enHorns[UnityEngine.Random.Range(0, enHorns.Length)]
                            : trHorns[UnityEngine.Random.Range(0, trHorns.Length)];
                        NpcSpeechBubbleManager.Say(
                            agent.Go.transform,
                            isEn ? "Driver" : "Sürücü",
                            line,
                            2.6f,
                            NpcBubbleMood.Alert,
                            3.0f);
                    }
                }
                else
                {
                    agent.BlockedByPlayerSeconds = Mathf.Max(0f, agent.BlockedByPlayerSeconds - dt * 2f);
                }

                float desiredSpeed = (obstacle || immediateBumperBlock) ? 0f : limit;
                float accel = obstacle ? (blockedByPedOrAnimal ? 28f : 22f) : limit < agent.CurrentSpeed ? 4.5f : 7.5f;
                agent.PrevSpeed = agent.CurrentSpeed;
                agent.CurrentSpeed = immediateBumperBlock ? 0f : Mathf.MoveTowards(agent.CurrentSpeed, desiredSpeed, accel * dt);

                if (crossingHold) agent.CurrentSpeed = Mathf.Min(agent.CurrentSpeed, Mathf.Max(0f, gap - 1.5f) / dt);
                bool brakingNow = mustStop || (agent.PrevSpeed - agent.CurrentSpeed) > 0.35f * dt;
                UpdateAgentBrakeLights(agent, brakingNow, isNight);

                // Spin all 4 wheel meshes proportional to real forward travel speed
                if (agent.WheelTransforms != null && agent.WheelTransforms.Count > 0 && agent.CurrentSpeed > 0.05f)
                {
                    float spinDeg = (agent.CurrentSpeed * dt / Mathf.Max(.2f, agent.WheelTransforms[0].localPosition.y)) * Mathf.Rad2Deg;
                    for (int w = 0; w < agent.WheelTransforms.Count; w++)
                    {
                        if (agent.WheelTransforms[w] != null)
                        {
                            agent.WheelTransforms[w].Rotate(spinDeg, 0f, 0f, Space.Self);
                        }
                    }
                }

                // Subtle braking nose-dive & acceleration squat on AI car chassis
                if (agent.BodyVisual != null)
                {
                    float longAccel = (agent.CurrentSpeed - agent.PrevSpeed) / Mathf.Max(0.001f, dt);
                    float targetPitch = Mathf.Clamp(-longAccel * 0.22f, -2.4f, 2.2f);
                    agent.BodyPitch = Mathf.Lerp(agent.BodyPitch, targetPitch, 1f - Mathf.Exp(-9f * dt));
                    agent.BodyVisual.localRotation = Quaternion.Euler(agent.BodyPitch, 0f, 0f);
                }

                // Wet rain tire spray behind moving AI cars during summer showers
                if (agent.CurrentSpeed > 4.2f && distToPlayer < 48f &&
                    NeighborhoodWeatherSystem.Instance != null &&
                    NeighborhoodWeatherSystem.Instance.CurrentWeather == NeighborhoodWeatherState.SummerShower)
                {
                    agent.RainSprayTimer -= dt;
                    if (agent.RainSprayTimer <= 0f)
                    {
                        agent.RainSprayTimer = 0.22f;
                        Vector3 rearSpray = agent.Go.transform.TransformPoint(new Vector3(0f, 0.16f, -1.65f));
                        VisualEffectsManager.SpawnWaterSplash(rearSpray, bigDive: false);
                    }
                }

                Vector3 nextPos = agent.Go.transform.position;
                if (agent.CurrentSpeed > 0.01f)
                {
                    nextPos = lanePos + dir * (agent.CurrentSpeed * dt) + Vector3.Cross(LegDir(agent.WaypointIndex), Vector3.up) * agent.Pass.Side;
                    // The nose follows the way the car really goes while it swings out and back.
                    Vector3 way = nextPos - agent.Go.transform.position; way.y = 0f;
                    if (agent.Pass.Side > .05f && way.sqrMagnitude > 1e-6f) nextRot = Quaternion.Slerp(agent.Go.transform.rotation, Quaternion.LookRotation(way), dt * 5f);
                }

                // Kinematic Rigidbody attached (isKinematic=true, ContinuousSpeculative) moves smoothly in Update() via transform sync
                agent.Go.transform.SetPositionAndRotation(nextPos, nextRot);
            }

            _spawnCheckTimer -= dt;
            float hour = DayNightCycle.Instance ? DayNightCycle.Instance.CurrentHour : 12f;
            int targetLimit = StreetRules.TrafficLimit(_currentMaxActive, hour);
            if (_spawnCheckTimer <= 0f && _activeAgents.Count < targetLimit)
            {
                _spawnCheckTimer = _activeAgents.Count < 3 ? 0.25f : 0.70f;
                TrySpawnNearPlayer(playerPos);
            }
        }

        private float StopLineGap(Vector3 carPos, Vector3 moveDir, out bool isRedOrAmber, out bool isCrossingOccupied)
        {
            float nearest = float.PositiveInfinity;
            isRedOrAmber = false;
            isCrossingOccupied = false;
            if (stopLines == null) return nearest;
            SelmanCrossing crossing = SelmanCrossing.Instance;
            bool crossingPed = TrafficSignalNetwork.Instance == null && crossing != null && crossing.SampleOccupied();     // otherwise the network answers for it

            for (int i = 0; i < stopLines.Count; i++)
            {
                TrafficStopLine line = stopLines[i];
                if (line == null || line.trafficLight == null) continue;

                bool lineRed = line.trafficLight.IsRedOrAmber;
                bool lineOcc = (crossingPed && crossing.OwnsStopLine(line))
                               || TrafficSignalNetwork.IsCrosswalkOccupiedForStopLine(line);
                if (!lineRed && !lineOcc) continue;

                // Check same lane direction
                if (Vector3.Dot(moveDir, line.approachDirection) < 0.65f) continue;

                Vector3 toLine = line.stopPosition - carPos;
                toLine.y = 0f;

                float lateral = Mathf.Abs(Vector3.Dot(toLine, new Vector3(-moveDir.z, 0f, moveDir.x)));
                if (lateral > 3.6f) continue;

                float forwardDist = Vector3.Dot(toLine, moveDir);
                // Once the bumper is inside the crossing the car must clear it.
                float gap = forwardDist - 2.21f;
                if (gap >= 0f && gap < 34f && gap < nearest)
                {
                    nearest = gap;
                    isRedOrAmber = lineRed;
                    isCrossingOccupied = lineOcc;
                }
            }
            return nearest;
        }

        private CachedVehicleVisuals GetOrBuildVisuals(GameObject go)
        {
            if (_visualCache.TryGetValue(go, out CachedVehicleVisuals cached)) return cached;

            VehicleRig.Traffic(go, _visualCache.Count, withOccupants: true);
            cached = new CachedVehicleVisuals
            {
                HeadlightRenderers = new List<Renderer>(4),
                TaillightRenderers = new List<Renderer>(4),
                WheelTransforms = new List<Transform>(4),
                BodyVisual = go.transform.Find("VisualRoot") ?? go.transform.Find("Body")
            };

            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < rends.Length; r++)
            {
                if (rends[r] == null) continue;
                string n = rends[r].gameObject.name;
                bool isHead = n.IndexOf("Headlight", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isTail = !isHead && (n.IndexOf("Taillight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          n.IndexOf("BrakeLight", StringComparison.OrdinalIgnoreCase) >= 0);
                if (!isHead && !isTail) continue;

                if (isHead) cached.HeadlightRenderers.Add(rends[r]);
                else cached.TaillightRenderers.Add(rends[r]);
                if (!_lightOrigMats.ContainsKey(rends[r]))
                {
                    _lightOrigMats[rends[r]] = rends[r].sharedMaterials;
                }
            }

            Transform[] allT = go.GetComponentsInChildren<Transform>(true);
            for (int t = 0; t < allT.Length; t++)
            {
                if (allT[t] == null || allT[t] == go.transform) continue;
                string n = allT[t].name;
                if ((n.StartsWith("TrafficWheel_") || n.StartsWith("Wheel_")) &&
                    n.IndexOf("Steering", StringComparison.OrdinalIgnoreCase) < 0 &&
                    allT[t].GetComponent<WheelCollider>() == null)
                {
                    cached.WheelTransforms.Add(allT[t]);
                }
            }

            _visualCache[go] = cached;
            return cached;
        }

        private void UpdateAgentNightHeadlights(ActiveAgent agent, bool isNight)
        {
            if (agent == null || agent.Go == null) return;
            if (agent.LightsInit && agent.LastNightLightState == isNight) return;

            if (agent.HeadlightRenderers == null)
            {
                CachedVehicleVisuals vis = GetOrBuildVisuals(agent.Go);
                agent.HeadlightRenderers = vis.HeadlightRenderers;
                agent.TaillightRenderers = vis.TaillightRenderers;
                agent.WheelTransforms = vis.WheelTransforms;
                agent.BodyVisual = vis.BodyVisual;
            }

            agent.LightsInit = true;
            agent.LastNightLightState = isNight;
            Color col = isNight ? new Color(1.0f, 0.94f, 0.76f) * 3.8f : Color.black;
            ApplyAgentLightEmission(agent.HeadlightRenderers, col, isNight);
            UpdateAgentBrakeLights(agent, agent.LastBrakingLightState, isNight, force: true);
        }

        private void UpdateAgentBrakeLights(ActiveAgent agent, bool braking, bool isNight, bool force = false)
        {
            if (agent == null || agent.TaillightRenderers == null || agent.TaillightRenderers.Count == 0) return;
            if (!force && agent.LastBrakingLightState == braking) return;
            agent.LastBrakingLightState = braking;

            bool lit = braking || isNight;
            Color tailCol = braking
                ? new Color(1.0f, 0.10f, 0.06f) * 4.6f
                : (isNight ? new Color(0.95f, 0.12f, 0.08f) * 1.35f : Color.black);
            ApplyAgentLightEmission(agent.TaillightRenderers, tailCol, lit);
        }

        private void ApplyAgentLightEmission(List<Renderer> renderers, Color emission, bool enableEmission)
        {
            for (int r = 0; r < renderers.Count; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null) continue;
                if (!_lightOrigMats.TryGetValue(rend, out Material[] origMats) || origMats == null)
                {
                    origMats = rend.sharedMaterials;
                    _lightOrigMats[rend] = origMats;
                }
                if (origMats == null || origMats.Length == 0) continue;
                if (rend.HasPropertyBlock()) rend.SetPropertyBlock(null);

                if (origMats.Length == 1)
                {
                    Material orig = origMats[0];
                    if (orig != null)
                    {
                        rend.sharedMaterial = enableEmission
                            ? RuntimeMaterialCache.GetEmissiveVariant(orig, emission, enableEmissionKeyword: true)
                            : RuntimeMaterialCache.GetEmissiveVariant(orig, Color.black, enableEmissionKeyword: false);
                    }
                    continue;
                }

                Material[] swapped = new Material[origMats.Length];
                for (int m = 0; m < origMats.Length; m++)
                {
                    Material orig = origMats[m];
                    swapped[m] = orig != null
                        ? RuntimeMaterialCache.GetEmissiveVariant(orig, enableEmission ? emission : Color.black, enableEmissionKeyword: enableEmission)
                        : null;
                }
                rend.sharedMaterials = swapped;
            }
        }

        private bool HasForwardObstacle(Transform selfTr, Vector3 dir, float castDistance, Transform around, out bool immediateBumperBlock, out bool blockedByPlayer, out bool blockedByPedOrAnimal)
        {
            immediateBumperBlock = false;
            blockedByPlayer = false;
            blockedByPedOrAnimal = false;
            _lastObstacle = null;
            float nearest = float.MaxValue;

            Vector3 right = new Vector3(dir.z, 0f, -dir.x);

            // 1. Immediate front-bumper OverlapBox: lane-accurate half-width (0.74m) catches cars, buses & players
            // directly in our lane without falsely clipping sidewalk bollards, poles, or opposing-lane mirrors!
            Vector3 bumperCenter = selfTr.position + Vector3.up * 0.82f + dir * 2.65f;
            int nearCount = Physics.OverlapBoxNonAlloc(
                bumperCenter,
                new Vector3(0.74f, 0.54f, 0.58f),
                _bumperOverlapHits,
                Quaternion.LookRotation(dir, Vector3.up),
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nearCount; i++)
            {
                Collider c = _bumperOverlapHits[i];
                if (around != null && c != null && c.transform.IsChildOf(around)) continue;
                if (ShouldIgnoreObstacleCollider(selfTr, dir, right, c, c != null ? c.bounds.center : Vector3.zero, isImmediateBumper: true))
                {
                    continue;
                }

                immediateBumperBlock = true;
                _lastObstacle = c;
                ClassifyObstacleCollider(c, ref blockedByPlayer, ref blockedByPedOrAnimal);
                return true;
            }

            // 2. Forward SphereCast (radius 0.72m) starting inside front hood (+0.65m) so close obstacles are caught
            // without tripping on adjacent-lane cars or sidewalk props on 7.6m-wide streets!
            Vector3 origin = selfTr.position + Vector3.up * 0.82f + dir * 0.65f;
            int count = Physics.SphereCastNonAlloc(
                origin,
                0.72f,
                dir,
                _castHits,
                castDistance + 1.4f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool anyBlocked = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _castHits[i];
                if (hit.collider == null || hit.normal.y > 0.76f || (around != null && hit.collider.transform.IsChildOf(around)))
                {
                    continue;
                }
                if (ShouldIgnoreObstacleCollider(selfTr, dir, right, hit.collider, hit.point, isImmediateBumper: false))
                {
                    continue;
                }

                anyBlocked = true;
                if (hit.distance < nearest) { nearest = hit.distance; _lastObstacle = hit.collider; }
                if (hit.distance < 2.45f) immediateBumperBlock = true;
                ClassifyObstacleCollider(hit.collider, ref blockedByPlayer, ref blockedByPedOrAnimal);
            }

            return anyBlocked;
        }

        private static readonly string[] GroundNames =
        {
            "Road", "Ground", "Asphalt", "Terrain", "Sidewalk", "Curb", "Boulevard", "Promenade", "Plaza", "Walkway", "Apron", "Ring_", "Connector_"
        };

        private static bool IsGroundName(string n)
        {
            for (int i = 0; i < GroundNames.Length; i++)
                if (n.IndexOf(GroundNames[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>What a collider is to a driver. Kept per collider, so asking every frame is cheap.</summary>
        public static ColliderMeta GetColliderMeta(Collider c)
        {
            int id = c.GetInstanceID();
            if (_colliderMetaCache.TryGetValue(id, out ColliderMeta cached))
            {
                return cached;
            }

            // People, animals and vehicles first: "Ground" in the name of a person must not make them part of the road.
            ColliderMeta meta = new ColliderMeta();
            Transform rootTr = c.transform;
            SedanVehicleController sedan = rootTr.GetComponentInParent<SedanVehicleController>();
            meta.Sedan = sedan;
            meta.IsVehicle = sedan != null ||
                             rootTr.GetComponentInParent<VehicleRig>() != null ||
                             rootTr.GetComponentInParent<IslandBusSystem>() != null;
            if (meta.IsVehicle)
            {
                Rigidbody rb = rootTr.GetComponentInParent<Rigidbody>();
                meta.VehicleTransform = rb != null ? rb.transform : rootTr.root;
            }

            bool hasPedComp = rootTr.GetComponentInParent<TownPedestrian>() != null ||
                              rootTr.GetComponentInParent<LivingNpcColliderBridge>() != null;
            meta.IsPedestrian = hasPedComp || rootTr.GetComponentInParent<CrosswalkCitizenActor>() != null;
            meta.IsPlayerOrCyclist = rootTr.GetComponentInParent<PlayerFootController>() != null ||
                                     rootTr.GetComponentInParent<BicycleController>() != null;
            meta.IsAnimalOrPed = hasPedComp ||
                                 rootTr.GetComponentInParent<StreetCatController>() != null ||
                                 rootTr.GetComponentInParent<OurWorld.Agro.AgroAnimalActor>() != null;
            meta.IsGroundOrRoadName = !meta.IsVehicle && !meta.IsPedestrian && !meta.IsPlayerOrCyclist && !meta.IsAnimalOrPed &&
                                      IsGroundName(c.name);

            if (_colliderMetaCache.Count > 4096)
            {
                _colliderMetaCache.Clear();
            }
            _colliderMetaCache[id] = meta;
            return meta;
        }

        private static bool ShouldIgnoreObstacleCollider(Transform selfTr, Vector3 dir, Vector3 right, Collider c, Vector3 hitPoint, bool isImmediateBumper)
        {
            if (c == null || c.transform == selfTr || c.transform.IsChildOf(selfTr)) return true;

            if (c.bounds.max.y <= selfTr.position.y + 0.16f) return true;

            ColliderMeta meta = GetColliderMeta(c);
            if (meta.IsGroundOrRoadName)
            {
                return true;
            }

            Transform rootTr = c.transform;
            Vector3 relCenter = c.bounds.center - selfTr.position;
            relCenter.y = 0f;
            float lateralCenter = Mathf.Abs(Vector3.Dot(relCenter, right));

            // Ignore opposing-lane traffic cars/buses passing safely in the opposite lane!
            if (meta.IsVehicle)
            {
                Transform vehTr = meta.VehicleTransform != null ? meta.VehicleTransform : rootTr.root;
                Vector3 otherFwd = vehTr.forward;
                otherFwd.y = 0f;
                if (otherFwd.sqrMagnitude > 0.01f)
                {
                    otherFwd.Normalize();
                    // Oncoming traffic in opposite lane -> never lock nose-to-nose if laterally separated
                    if (Vector3.Dot(otherFwd, dir) < -0.45f && lateralCenter > 1.55f)
                    {
                        return true;
                    }
                    // Same-direction parked/parallel car clearly outside our lane centerline
                    if (lateralCenter > 1.85f && Mathf.Abs(Vector3.Dot(otherFwd, dir)) > 0.7f)
                    {
                        return true;
                    }
                    if (LanePassing.GoesFirst(selfTr, dir, vehTr)) return true;
                }
                return false;
            }

            // Ignore pedestrians standing safely on the sidewalk (outside roadway & laterally clear of lane)!
            if (meta.IsPedestrian)
            {
                Vector3 pedPos = c.bounds.center;
                if (!isImmediateBumper && lateralCenter > 1.25f && !NpcSmartNavigation.IsOnVehicleRoadway(pedPos, out _, out _))
                {
                    return true;
                }
                return false;
            }

            // Player & cyclists always get full safety priority
            if (meta.IsPlayerOrCyclist)
            {
                return false;
            }

            // Static roadside props (poles, street lamps, bollards, signs, planters, trees, fences)
            // sitting off the lane centerline (> 1.15m) must never stall traffic mid-road!
            if (c.attachedRigidbody == null && lateralCenter > 1.15f)
            {
                Vector3 relHit = hitPoint - selfTr.position;
                relHit.y = 0f;
                if (Mathf.Abs(Vector3.Dot(relHit, right)) > 0.92f)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ClassifyObstacleCollider(Collider c, ref bool blockedByPlayer, ref bool blockedByPedOrAnimal)
        {
            if (c == null) return;
            ColliderMeta meta = GetColliderMeta(c);
            if (meta.IsPlayerOrCyclist)
            {
                blockedByPlayer = true;
                blockedByPedOrAnimal = true;
            }
            else if (meta.IsAnimalOrPed)
            {
                blockedByPedOrAnimal = true;
            }
            else if (meta.Sedan != null && meta.Sedan.IsPlayerDriving)
            {
                blockedByPlayer = true;
            }
        }

        private void TrySpawnNearPlayer(Vector3 playerPos)
        {
            int count = loopWaypoints.Count;
            int startIndex = UnityEngine.Random.Range(0, count);

            for (int offset = 0; offset < count; offset++)
            {
                int idx = (startIndex + offset) % count;
                Transform wp = loopWaypoints[idx];
                if (wp == null) continue;

                float dist = Vector3.Distance(wp.position, playerPos);
                if (dist < minSpawnDistanceFromPlayer || dist > activeRadius * 0.85f)
                {
                    continue;
                }

                if (IsSpaceOccupied(wp.position))
                {
                    continue;
                }

                int nextIdx = (idx + 1) % count;
                if (Vector3.Dot(LegDir(idx), LegDir(nextIdx)) < .995f || Vector3.Dot(LegDir(nextIdx), LegDir(nextIdx + 1)) < .995f) continue;     // not in a bend
                if (dist < 70f && IsInView(wp.position)) continue;
                Vector3 dir = loopWaypoints[nextIdx].position - wp.position;
                dir.y = 0f;
                Quaternion rot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;

                if (!SedanVehicleController.IsVehicleFootprintClear(wp.position, rot))
                {
                    continue;
                }

                GameObject go = _pool.Get(wp.position, rot);
                Rigidbody trafficRb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(go);
                InteractableTrigger trig = go.GetComponent<InteractableTrigger>();
                if (trig == null)
                {
                    trig = go.AddComponent<InteractableTrigger>();
                    trig.Configure(InteractableKind.TownVehicle, "traffic_car", "ui.btn.drive", 4.4f);
                    if (PlayerModeController.Instance != null)
                    {
                        PlayerModeController.Instance.RefreshInteractablesCache();
                    }
                }
                float cruise = cruiseSpeed * UnityEngine.Random.Range(0.85f, 1.12f);
                CachedVehicleVisuals vis = GetOrBuildVisuals(go);
                if (go.TryGetComponent(out VehicleRig spawnRig))
                {
                    int nearPaintA = -1, nearPaintB = -1;
                    for (int a = 0; a < _activeAgents.Count; a++)
                    {
                        GameObject other = _activeAgents[a].Go;
                        if (other == null) continue;
                        if ((other.transform.position - wp.position).sqrMagnitude > 55f * 55f) continue;
                        if (other.TryGetComponent(out VehicleRig otherRig) && otherRig.PaintIndex >= 0)
                        {
                            if (nearPaintA < 0) nearPaintA = otherRig.PaintIndex;
                            else if (nearPaintB < 0 && otherRig.PaintIndex != nearPaintA) nearPaintB = otherRig.PaintIndex;
                        }
                    }
                    int pIdx = VehicleRig.PickTrafficPaintIndex(++_spawnPaintSeq, nearPaintA >= 0 ? nearPaintA : _lastSpawnPaintIdx, nearPaintB);
                    _lastSpawnPaintIdx = pIdx;
                    spawnRig.SetTrafficPaint(VehicleRig.GetTrafficPaint(pIdx), pIdx);
                }
                if (vis.BodyVisual != null) vis.BodyVisual.localRotation = Quaternion.identity;

                ActiveAgent recycled = _agentPool.Count > 0 ? _agentPool.Pop() : new ActiveAgent();
                recycled.Go = go;
                recycled.Pass.Reset();
                recycled.LettingThrough = 0f;
                LanePassing.Register(go.transform);
                recycled.Rb = trafficRb;
                recycled.WaypointIndex = nextIdx;
                recycled.TargetCruiseSpeed = cruise;
                recycled.CurrentSpeed = cruise * 0.5f;
                recycled.PrevSpeed = recycled.CurrentSpeed;
                recycled.BlockedByPlayerSeconds = 0f;
                recycled.JammedSeconds = 0f;
                recycled.YieldCreepSeconds = 0f;
                recycled.HornCooldown = 0f;
                recycled.BodyPitch = 0f;
                recycled.RainSprayTimer = 0f;
                recycled.HeadlightRenderers = vis.HeadlightRenderers;
                recycled.TaillightRenderers = vis.TaillightRenderers;
                recycled.WheelTransforms = vis.WheelTransforms;
                recycled.BodyVisual = vis.BodyVisual;
                recycled.LightsInit = false;
                recycled.LastNightLightState = false;
                recycled.LastBrakingLightState = false;
                _activeAgents.Add(recycled);
                return;
            }
        }

        private bool IsSpaceOccupied(Vector3 pos)
        {
            for (int i = 0; i < _activeAgents.Count; i++)
            {
                ActiveAgent agent = _activeAgents[i];
                if (agent.Go != null && (agent.Go.transform.position - pos).sqrMagnitude < 144f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
