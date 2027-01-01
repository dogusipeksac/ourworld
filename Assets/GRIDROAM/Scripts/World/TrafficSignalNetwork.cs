using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.IslandRules;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Signalized pedestrian crosswalk zone tracked by <see cref="TrafficSignalNetwork"/>.
    /// Allows both vehicles (yield to pedestrians + stop at red) and pedestrians (wait at curb on red,
    /// cross on green, finish if already in road) to obey signals with zero per-frame allocations.
    /// </summary>
    public sealed class TrafficCrosswalkZone
    {
        public string Id;
        public Vector3 Center;
        /// <summary>Unit vector along the pedestrian walking direction across the street.</summary>
        public Vector3 CrossAxis;
        /// <summary>Unit vector along the road traffic direction (perpendicular to CrossAxis).</summary>
        public Vector3 RoadAxis;
        public float HalfRoadWidth;
        public float CrosswalkHalfSpan;
        public TrafficLightCycler Signal;
        public readonly List<TrafficStopLine> OwnedStopLines = new List<TrafficStopLine>(2);

        private float _nextProbeTime;
        private float _releaseUntil;
        private bool _occupied;
        private static readonly Collider[] SharedProbeHits = new Collider[24];

        public bool OwnsStopLine(TrafficStopLine line)
        {
            if (line == null) return false;
            for (int i = 0; i < OwnedStopLines.Count; i++)
            {
                if (OwnedStopLines[i] == line) return true;
            }
            return Signal != null && line.trafficLight == Signal;
        }

        /// <summary>
        /// Returns true if a pedestrian at <paramref name="pos"/> moving along <paramref name="moveDir"/>
        /// is at the curb about to step into this crosswalk while the pedestrian signal is RED.
        /// Pedestrians already inside the roadway return false so they finish crossing safely.
        /// </summary>
        public bool ShouldPedestrianWaitAtCurb(Vector3 pos, Vector3 moveDir, out Vector3 faceAcrossDir)
        {
            faceAcrossDir = CrossAxis;
            if (Signal == null || Signal.IsPedestrianGreen) return false;

            Vector3 rel = pos - Center;
            rel.y = 0f;

            float alongRoad = Mathf.Abs(Vector3.Dot(rel, RoadAxis));
            if (alongRoad > CrosswalkHalfSpan + 1.45f) return false;

            float signedCross = Vector3.Dot(rel, CrossAxis);
            float absCross = Mathf.Abs(signedCross);

            // Already inside the asphalt road -> let them finish crossing!
            if (absCross < HalfRoadWidth - 0.25f) return false;
            // Beyond the sidewalk curb wait band -> unaffected
            if (absCross > HalfRoadWidth + 2.35f) return false;

            // Direction pointing FROM this curb INTO the road
            Vector3 dirIntoRoad = signedCross >= 0f ? -CrossAxis : CrossAxis;
            faceAcrossDir = dirIntoRoad;

            Vector3 flatMove = moveDir;
            flatMove.y = 0f;
            if (flatMove.sqrMagnitude < 0.0001f) return false;
            flatMove.Normalize();

            return Vector3.Dot(flatMove, dirIntoRoad) > 0.28f;
        }

        private float _heldSince = -1f;

        /// <summary>
        /// Occupied, but not for ever: with people stepping on it one after another nobody could drive on at green. After some seconds the
        /// cars roll up to it; each still stops for a person right in front of it.
        /// </summary>
        public bool HoldsTraffic()
        {
            if (!SampleOccupied()) { _heldSince = -1f; return false; }
            if (_heldSince < 0f) _heldSince = Time.time;
            return Time.time - _heldSince < 7f;
        }

        public bool SampleOccupied()
        {
            float now = Time.time;
            if (now < _nextProbeTime) return _occupied;
            _nextProbeTime = now + 0.10f;

            Quaternion rot = Quaternion.LookRotation(RoadAxis, Vector3.up);
            // Keep a 0.48m buffer inside the curb so pedestrians politely waiting on the sidewalk
            // at RED never clip the roadway probe and falsely hold green-light traffic!
            Vector3 halfExtents = new Vector3(Mathf.Max(0.8f, HalfRoadWidth - 0.48f), 1.25f, CrosswalkHalfSpan + 0.35f);
            int count = Physics.OverlapBoxNonAlloc(
                Center + Vector3.up * 1.15f,
                halfExtents,
                SharedProbeHits,
                rot,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider col = SharedProbeHits[i];
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                Transform t = col.transform;

                if (t.GetComponentInParent<CrosswalkCitizenActor>() != null ||
                    t.GetComponentInParent<TownPedestrian>() != null ||
                    t.GetComponentInParent<LivingNpcColliderBridge>() != null ||
                    t.GetComponentInParent<PlayerFootController>() != null ||
                    t.GetComponentInParent<BicycleController>() != null ||
                    t.GetComponentInParent<StreetCatController>() != null)
                {
                    if (PlayerModeController.Instance != null && PlayerModeController.Instance.IsDriving &&
                        t.GetComponentInParent<PlayerFootController>() != null)
                    {
                        continue;
                    }
                    found = true;
                    break;
                }
            }

            if (found) _releaseUntil = now + 0.35f;
            _occupied = now < _releaseUntil;
            return _occupied;
        }
    }

    /// <summary>
    /// World-wide realistic Turkish traffic light &amp; zebra crosswalk system for Our World:
    /// - Builds high-visibility overhead cantilever traffic light masts with white-bordered reflective backing
    ///   plates, hooded Red/Amber/Green lenses, glowing halos, dedicated Pedestrian DUR/GEÇ signal boxes,
    ///   blue-and-white Yaya Geçidi signs, crisp zebra crosswalks, tactile curb warning strips, and stop lines.
    /// - Registers all stop lines with <see cref="AmbientTrafficManager"/> (so ambient traffic, buses, and
    ///   EDS red-light cameras obey every intersection automatically).
    /// - Provides zero-GC queries for <see cref="IslandLivingDistrictsPopulator"/> coastal vehicles and
    ///   ALL pedestrian NPCs (<see cref="NpcSmartNavigation"/>, <see cref="TownPedestrian"/>,
    ///   <see cref="LivingNeighborhoodPopulator"/>, <see cref="IslandCitizensPopulator"/>).
    /// - Spawns dedicated living crosswalk citizens on key Selman Sokağı crossings who visibly wait on red
    ///   and cross cleanly on green.
    /// </summary>
    public sealed class TrafficSignalNetwork : MonoBehaviour
    {
        public static TrafficSignalNetwork Instance { get; private set; }

        private readonly List<TrafficCrosswalkZone> _crosswalks = new List<TrafficCrosswalkZone>(32);
        private readonly List<TrafficStopLine> _allStopLines = new List<TrafficStopLine>(40);
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>(64);
        private readonly List<CrosswalkCitizenActor> _crosswalkCitizens = new List<CrosswalkCitizenActor>(12);

        public IReadOnlyList<TrafficCrosswalkZone> Crosswalks => _crosswalks;
        public IReadOnlyList<TrafficStopLine> AllStopLines => _allStopLines;
        public IReadOnlyList<CrosswalkCitizenActor> CrosswalkCitizens => _crosswalkCitizens;

        private Material _poleMetalMat;
        private Material _housingBlackMat;
        private Material _backingWhiteMat;
        private Material _stripeYellowMat;
        private Material _zebraWhiteMat;
        private Material _signBlueMat;
        private Material _lensMat;
        private Material _haloMat;
        private Mesh _cubeMesh;
        private Mesh _cylMesh;
        private Mesh _sphereMesh;
        private Mesh _quadMesh;

        private bool _built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_TrafficSignalNetwork");
            go.AddComponent<TrafficSignalNetwork>();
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

        private void Start()
        {
            StartCoroutine(BuildAfterWorldReady());
        }

        private void Update()
        {
            int n = _crosswalkCitizens.Count;
            if (n == 0) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            PlayerModeController mode = PlayerModeController.Instance;
            Vector3 playerPos = mode != null ? mode.ActiveWorldPosition : Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                CrosswalkCitizenActor c = _crosswalkCitizens[i];
                if (c != null) c.TickFromManager(dt, playerPos);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Destroy(_owned[i]);
            }
            _owned.Clear();
            _crosswalks.Clear();
            _allStopLines.Clear();
            _crosswalkCitizens.Clear();
            if (Instance == this) Instance = null;
        }

        private IEnumerator BuildAfterWorldReady()
        {
            // Wait 3 frames so AmbientTrafficManager, SelmanCrossing & WorldExpansion finish initializing
            for (int i = 0; i < 3; i++) yield return null;
            if (_built) yield break;
            _built = true;

            PrepareSharedAssets();
            BuildAllIntersections();

            // Register every generated stop line with AmbientTrafficManager so ambient cars, buses & EDS obey them!
            if (AmbientTrafficManager.Instance != null && _allStopLines.Count > 0)
            {
                AmbientTrafficManager.Instance.RegisterStopLines(_allStopLines);
            }

            // Also mirror SelmanCrossing as a crosswalk zone so pedestrians obey SelmanCrossing's signal too!
            RegisterSelmanCrossingZoneIfPresent();

            // Spawn living crosswalk citizens at high-visibility Selman Sokağı crossings
            SpawnCrosswalkCitizens();

            // Spawn Cycles-baked cast-iron ISKI manhole covers & curbside storm drain grates along main roads (GPU-instanced, LOD-culled)
            SpawnRoadMicroDetails();

            Debug.Log($"[TrafficSignalNetwork] Built {_crosswalks.Count} signalized crosswalks & {_allStopLines.Count} vehicle stop lines ({_crosswalkCitizens.Count} crosswalk citizens).");
        }

        // ==================== STATIC QUERIES (ZERO-GC) ====================

        /// <summary>
        /// Called by pedestrian movement (<see cref="NpcSmartNavigation"/>) so ALL pedestrian NPCs wait
        /// cleanly at the curb on RED and cross on GREEN (never freezing mid-road).
        /// </summary>
        public static bool ShouldPedestrianWait(Vector3 pos, Vector3 moveDir, out Vector3 faceAcrossDir)
        {
            faceAcrossDir = Vector3.forward;
            TrafficSignalNetwork net = Instance;
            if (net == null) return false;

            List<TrafficCrosswalkZone> list = net._crosswalks;
            for (int i = 0; i < list.Count; i++)
            {
                TrafficCrosswalkZone z = list[i];
                if (z == null) continue;
                // Quick squared-distance reject before dot products
                float dx = pos.x - z.Center.x;
                float dz = pos.z - z.Center.z;
                if (dx * dx + dz * dz > 81f) continue;

                if (z.ShouldPedestrianWaitAtCurb(pos, moveDir, out faceAcrossDir))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Checks whether any crosswalk associated with <paramref name="line"/> currently has a pedestrian crossing.
        /// </summary>
        public static bool IsCrosswalkOccupiedForStopLine(TrafficStopLine line)
        {
            if (line == null) return false;
            TrafficSignalNetwork net = Instance;
            if (net == null) return false;

            List<TrafficCrosswalkZone> list = net._crosswalks;
            for (int i = 0; i < list.Count; i++)
            {
                TrafficCrosswalkZone z = list[i];
                if (z != null && z.OwnsStopLine(line))
                {
                    return z.HoldsTraffic();
                }
            }
            return false;
        }

        /// <summary>
        /// Vehicle stop-line query for secondary traffic managers (such as <see cref="IslandLivingDistrictsPopulator"/>).
        /// Returns distance in meters to the nearest active red/amber/occupied stop line ahead, or PositiveInfinity.
        /// </summary>
        public static float QueryVehicleStopGap(Vector3 carPos, Vector3 moveDir, out bool isRedOrAmber, out bool isCrossingOccupied)
        {
            float nearest = float.PositiveInfinity;
            isRedOrAmber = false;
            isCrossingOccupied = false;

            TrafficSignalNetwork net = Instance;
            if (net == null) return nearest;

            List<TrafficStopLine> lines = net._allStopLines;
            for (int i = 0; i < lines.Count; i++)
            {
                TrafficStopLine line = lines[i];
                if (line == null || line.trafficLight == null) continue;

                bool red = line.trafficLight.IsRedOrAmber;
                bool occ = !red && IsCrosswalkOccupiedForStopLine(line);
                if (!red && !occ) continue;

                if (Vector3.Dot(moveDir, line.approachDirection) < 0.65f) continue;

                Vector3 toLine = line.stopPosition - carPos;
                toLine.y = 0f;

                float lateral = Mathf.Abs(Vector3.Dot(toLine, new Vector3(-moveDir.z, 0f, moveDir.x)));
                if (lateral > 4.2f) continue;

                float forwardDist = Vector3.Dot(toLine, moveDir);
                float gap = forwardDist - 2.35f;
                if (gap >= 0f && gap < 30f && gap < nearest)
                {
                    nearest = gap;
                    isRedOrAmber = red;
                    isCrossingOccupied = occ;
                }
            }
            return nearest;
        }

        // ==================== SHARED PROCEDURAL MATERIALS & MESHES ====================

        private void PrepareSharedAssets()
        {
            Shader lit = Resources.Load<Shader>("Shaders/GridroamMobilePBR")
                         ?? Shader.Find("GRIDROAM/MobilePBR")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;

            Material MakeLit(string name, Color col, float metallic, float smooth, bool emissive = false)
            {
                Material m = new Material(lit) { name = name, enableInstancing = true };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                m.color = col;
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (m.HasProperty("_EmissionNightBoost")) m.SetFloat("_EmissionNightBoost", 1.0f);
                if (emissive)
                {
                    m.EnableKeyword("_EMISSION_ON");
                    if (m.HasProperty("_UseEmission")) m.SetFloat("_UseEmission", 1f);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                }
                _owned.Add(m);
                return m;
            }

            _poleMetalMat    = MakeLit("MAT_TrafficMastSteel",   new Color(0.24f, 0.27f, 0.30f, 1f), 0.65f, 0.52f);
            _housingBlackMat = MakeLit("MAT_TrafficHousing",     new Color(0.08f, 0.09f, 0.10f, 1f), 0.15f, 0.38f);
            _backingWhiteMat = MakeLit("MAT_TrafficBackplate",   new Color(0.95f, 0.96f, 0.97f, 1f), 0.05f, 0.30f);
            _stripeYellowMat = MakeLit("MAT_TrafficTactileYlw",  new Color(0.96f, 0.78f, 0.12f, 1f), 0.05f, 0.28f);
            _zebraWhiteMat   = MakeLit("MAT_ZebraThermoplast",   new Color(0.96f, 0.96f, 0.95f, 1f), 0.00f, 0.22f);
            _signBlueMat     = MakeLit("MAT_CrosswalkSignBlue",  new Color(0.09f, 0.36f, 0.78f, 1f), 0.12f, 0.55f);
            _lensMat         = MakeLit("MAT_TrafficSignalLens",  new Color(0.12f, 0.12f, 0.12f, 1f), 0.05f, 0.88f, emissive: true);

            // Soft radial additive halo texture so active Red/Amber/Green signals are unmistakable from 60+ m
            Texture2D haloTex = BuildRadialGlowTexture(64);
            _haloMat = new Material(unlit) { name = "MAT_TrafficSignalHalo" };
            if (_haloMat.HasProperty("_BaseMap")) _haloMat.SetTexture("_BaseMap", haloTex);
            _haloMat.mainTexture = haloTex;
            if (_haloMat.HasProperty("_Surface")) _haloMat.SetFloat("_Surface", 1f); // Transparent
            if (_haloMat.HasProperty("_Blend")) _haloMat.SetFloat("_Blend", 2f);     // Additive
            if (_haloMat.HasProperty("_SrcBlend")) _haloMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (_haloMat.HasProperty("_DstBlend")) _haloMat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (_haloMat.HasProperty("_ZWrite")) _haloMat.SetFloat("_ZWrite", 0f);
            _haloMat.renderQueue = (int)RenderQueue.Transparent;
            _haloMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _owned.Add(_haloMat);

            _cubeMesh   = GrabPrimitiveMesh(PrimitiveType.Cube);
            _cylMesh    = GrabPrimitiveMesh(PrimitiveType.Cylinder);
            _sphereMesh = GrabPrimitiveMesh(PrimitiveType.Sphere);
            _quadMesh   = GrabPrimitiveMesh(PrimitiveType.Quad);
        }

        private Texture2D BuildRadialGlowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * a;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _owned.Add(tex);
            return tex;
        }

        private static Mesh GrabPrimitiveMesh(PrimitiveType type)
        {
            GameObject tmp = GameObject.CreatePrimitive(type);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return m;
        }

        // ==================== INTERSECTION & CROSSWALK LAYOUT ====================

        private void BuildAllIntersections()
        {
            // 1. Selman Sokağı Core Mid-Block Crossing (right in front of Shop 58 Bakkal / No:63 — immediately visible on spawn!)
            BuildMidBlockCrossing(
                "Selman_Center_Crossing",
                new Vector3(-3.5f, 0.025f, 0f),
                roadAxis: Vector3.right,
                halfRoadWidth: 3.8f,
                phaseOffset: 2.0f,
                halfCycleSeconds: 9.5f);

            // 2. Selman Sokağı × Seyyid Kutup Caddesi (West Major 4-Way Intersection, X=-85, Z=0)
            BuildFourWayIntersection("Int_Selman_SeyyidKutup", new Vector3(-85.0f, 0.025f, 0f), 4.0f, 3.8f, baseOffset: 0f);

            // 3. Selman Sokağı × Abdülkadir Udeh Caddesi (East Major 4-Way Intersection by Mosque, X=+99, Z=0)
            BuildFourWayIntersection("Int_Selman_AbdulkadirUdeh", new Vector3(99.0f, 0.025f, 0f), 4.0f, 3.8f, baseOffset: 5f);

            // 4. Seyyid Kutup Cd. × Mürşit Cd. (X=-85, Z=+46)
            BuildFourWayIntersection("Int_SeyyidKutup_Mursit", new Vector3(-85.0f, 0.025f, 46.0f), 4.0f, 3.9f, baseOffset: 4f);

            // 5. Abdülkadir Udeh Cd. × Mürşit Cd. (X=+99, Z=+46)
            BuildFourWayIntersection("Int_AbdulkadirUdeh_Mursit", new Vector3(99.0f, 0.025f, 46.0f), 4.0f, 3.9f, baseOffset: 9f);

            // 6. Seyyid Kutup Cd. × Fatih Bulvarı (X=-85, Z=+136)
            BuildFourWayIntersection("Int_SeyyidKutup_Fatih", new Vector3(-85.0f, 0.025f, 136.0f), 4.0f, 4.2f, baseOffset: 2f);

            // 7. Abdülkadir Udeh Cd. × Fatih Bulvarı (X=+99, Z=+136)
            BuildFourWayIntersection("Int_AbdulkadirUdeh_Fatih", new Vector3(99.0f, 0.025f, 136.0f), 4.0f, 4.2f, baseOffset: 7f);

            // 8. Seyyid Kutup Cd. × Petrol Yolu Cd. (X=-85, Z=-79.5)
            BuildFourWayIntersection("Int_SeyyidKutup_PetrolYolu", new Vector3(-85.0f, 0.025f, -79.5f), 4.0f, 4.0f, baseOffset: 3f);

            // 9. Abdülkadir Udeh Cd. × Petrol Yolu Cd. (X=+99, Z=-79.5)
            BuildFourWayIntersection("Int_AbdulkadirUdeh_PetrolYolu", new Vector3(99.0f, 0.025f, -79.5f), 4.0f, 4.0f, baseOffset: 8f);

            // 10. Istanbul Anadolu Sahil Yolu (Kadıköy <-> Üsküdar coastal crosswalk, X=-530, Z=+56 — clear of StuntRamp_10 at Z=+110 and General Asım Gündüz Cd. at Z=+86)
            BuildMidBlockCrossing(
                "Istanbul_AnadoluSahil_Crossing",
                new Vector3(-530.0f, 0.055f, 56.0f),
                roadAxis: Vector3.forward,
                halfRoadWidth: 5.5f,
                phaseOffset: 1.5f,
                halfCycleSeconds: 10.5f);

            // 11. Istanbul Avrupa Sahil Yolu (Beşiktaş <-> Galata coastal crosswalk, X=-785, Z=+100)
            BuildMidBlockCrossing(
                "Istanbul_AvrupaSahil_Crossing",
                new Vector3(-785.0f, 0.055f, 100.0f),
                roadAxis: Vector3.forward,
                halfRoadWidth: 5.8f,
                phaseOffset: 6.5f,
                halfCycleSeconds: 10.5f);
        }

        private void RegisterSelmanCrossingZoneIfPresent()
        {
            SelmanCrossing sc = SelmanCrossing.Instance;
            if (sc == null || sc.Signal == null) return;

            var zone = new TrafficCrosswalkZone
            {
                Id = "SelmanCrossing_Existing",
                Center = new Vector3(sc.transform.position.x, 0.025f, sc.transform.position.z),
                CrossAxis = Vector3.forward,
                RoadAxis = Vector3.right,
                HalfRoadWidth = 3.85f,
                CrosswalkHalfSpan = 1.65f,
                Signal = sc.Signal
            };
            if (AmbientTrafficManager.Instance != null)
            {
                IReadOnlyList<TrafficStopLine> lines = AmbientTrafficManager.Instance.StopLines;
                for (int i = 0; i < lines.Count; i++)
                {
                    if (sc.OwnsStopLine(lines[i])) zone.OwnedStopLines.Add(lines[i]);
                }
            }
            _crosswalks.Add(zone);
        }

        /// <summary>
        /// Builds a complete 2-phase 4-way signalized intersection:
        /// - Phase A (East-West traffic Green) paired with Phase B (North-South traffic Red, shifted by +halfCycle)
        /// - 4 high-visibility overhead cantilever masts on the 4 curb corners
        /// - 4 crisp zebra crosswalks + tactile yellow curb strips + 4 white vehicle stop lines
        /// </summary>
        private void BuildFourWayIntersection(string id, Vector3 center, float nsHalfWidth, float ewHalfWidth, float baseOffset)
        {
            const float halfCycle = 10.5f;
            GameObject root = new GameObject(id);
            root.transform.SetParent(transform, false);
            root.transform.position = center;

            TrafficLightCycler ewSignal = root.AddComponent<TrafficLightCycler>();
            ewSignal.Configure(null, null, null, baseOffset, halfCycle);

            GameObject nsSigGo = new GameObject("NS_PhaseSignal");
            nsSigGo.transform.SetParent(root.transform, false);
            TrafficLightCycler nsSignal = nsSigGo.AddComponent<TrafficLightCycler>();
            nsSignal.Configure(null, null, null, baseOffset + halfCycle, halfCycle);

            // 4 corner masts (just outside the asphalt curb, never blocking lanes!)
            float poleX = nsHalfWidth + 1.25f;
            float poleZ = ewHalfWidth + 1.25f;

            // SW corner: serves Eastbound traffic (approaching from -X -> +X), arm extends North (+Z) over E-bound lane
            BuildCantileverSignalAssembly(root.transform, "Mast_SW_Eastbound",
                new Vector3(-poleX, 0f, -poleZ),
                faceTrafficDir: Vector3.left,    // faces approaching Eastbound drivers coming from West (-X)
                armDir: Vector3.forward,         // cantilevers over the South/Eastbound lane
                pedFaceDir: Vector3.forward,     // pedestrian signal visible from North curb across EW road
                ewSignal, nsSignal);

            // NE corner: serves Westbound traffic (approaching from +X -> -X), arm extends South (-Z) over W-bound lane
            BuildCantileverSignalAssembly(root.transform, "Mast_NE_Westbound",
                new Vector3(poleX, 0f, poleZ),
                faceTrafficDir: Vector3.right,   // faces approaching Westbound drivers coming from East (+X)
                armDir: Vector3.back,
                pedFaceDir: Vector3.back,
                ewSignal, nsSignal);

            // SE corner: serves Northbound traffic (approaching from -Z -> +Z), arm extends West (-X) over N-bound lane
            BuildCantileverSignalAssembly(root.transform, "Mast_SE_Northbound",
                new Vector3(poleX, 0f, -poleZ),
                faceTrafficDir: Vector3.back,    // faces approaching Northbound drivers coming from South (-Z)
                armDir: Vector3.left,
                pedFaceDir: Vector3.left,
                nsSignal, ewSignal);

            // NW corner: serves Southbound traffic (approaching from +Z -> -Z), arm extends East (+X) over S-bound lane
            BuildCantileverSignalAssembly(root.transform, "Mast_NW_Southbound",
                new Vector3(-poleX, 0f, poleZ),
                faceTrafficDir: Vector3.forward, // faces approaching Southbound drivers coming from North (+Z)
                armDir: Vector3.right,
                pedFaceDir: Vector3.right,
                nsSignal, ewSignal);

            // 4 Zebra Crosswalks + Vehicle Stop Lines (outside intersection box)
            float cwOffsetX = nsHalfWidth + 2.35f;
            float cwOffsetZ = ewHalfWidth + 2.35f;

            // West & East crosswalks cross the E-W street (pedestrians walk North-South when EW vehicles are RED!)
            BuildCrosswalkMarkingsAndZone(root.transform, id + "_CW_W", center + new Vector3(-cwOffsetX, 0f, 0f),
                roadAxis: Vector3.right, crossAxis: Vector3.forward, halfRoadWidth: ewHalfWidth,
                stopSideSign: -1f, approachDir: Vector3.right, signal: ewSignal);

            BuildCrosswalkMarkingsAndZone(root.transform, id + "_CW_E", center + new Vector3(cwOffsetX, 0f, 0f),
                roadAxis: Vector3.right, crossAxis: Vector3.forward, halfRoadWidth: ewHalfWidth,
                stopSideSign: 1f, approachDir: Vector3.left, signal: ewSignal);

            // South & North crosswalks cross the N-S street (pedestrians walk East-West when NS vehicles are RED!)
            BuildCrosswalkMarkingsAndZone(root.transform, id + "_CW_S", center + new Vector3(0f, 0f, -cwOffsetZ),
                roadAxis: Vector3.forward, crossAxis: Vector3.right, halfRoadWidth: nsHalfWidth,
                stopSideSign: -1f, approachDir: Vector3.forward, signal: nsSignal);

            BuildCrosswalkMarkingsAndZone(root.transform, id + "_CW_N", center + new Vector3(0f, 0f, cwOffsetZ),
                roadAxis: Vector3.forward, crossAxis: Vector3.right, halfRoadWidth: nsHalfWidth,
                stopSideSign: 1f, approachDir: Vector3.back, signal: nsSignal);
        }

        /// <summary>
        /// Builds a mid-block signalized pedestrian crossing (2 opposing cantilever masts, 1 shared zebra crossing,
        /// 2 opposing vehicle stop lines, pedestrian DUR/GEÇ boxes on both curbs).
        /// </summary>
        private void BuildMidBlockCrossing(string id, Vector3 center, Vector3 roadAxis, float halfRoadWidth, float phaseOffset, float halfCycleSeconds)
        {
            GameObject root = new GameObject(id);
            root.transform.SetParent(transform, false);
            root.transform.position = center;

            Vector3 crossAxis = Vector3.Cross(Vector3.up, roadAxis).normalized; // perpendicular across the street

            TrafficLightCycler signal = root.AddComponent<TrafficLightCycler>();
            signal.Configure(null, null, null, phaseOffset, halfCycleSeconds);

            float curbDist = halfRoadWidth + 0.85f;

            // Side A mast (right curb for +roadAxis traffic)
            BuildCantileverSignalAssembly(root.transform, "Mast_A",
                -roadAxis * 2.35f + crossAxis * curbDist,
                faceTrafficDir: -roadAxis,
                armDir: -crossAxis,
                pedFaceDir: -crossAxis,
                vehicleSignal: signal,
                pedSignal: signal);

            // Side B mast (right curb for -roadAxis traffic)
            BuildCantileverSignalAssembly(root.transform, "Mast_B",
                roadAxis * 2.35f - crossAxis * curbDist,
                faceTrafficDir: roadAxis,
                armDir: crossAxis,
                pedFaceDir: crossAxis,
                vehicleSignal: signal,
                pedSignal: signal);

            // Crisp zebra stripes + tactile strips + both vehicle stop lines
            BuildZebraStripesMesh(root.transform, id + "_Zebra", Vector3.zero, roadAxis, crossAxis, halfRoadWidth, drawBothStopLines: true, stopSideSign: 0f);

            var stopPos = new TrafficStopLine
            {
                stopPosition = center - roadAxis * 3.35f + crossAxis * (halfRoadWidth * 0.35f),
                approachDirection = roadAxis,
                trafficLight = signal
            };
            var stopNeg = new TrafficStopLine
            {
                stopPosition = center + roadAxis * 3.35f - crossAxis * (halfRoadWidth * 0.35f),
                approachDirection = -roadAxis,
                trafficLight = signal
            };
            _allStopLines.Add(stopPos);
            _allStopLines.Add(stopNeg);

            var zone = new TrafficCrosswalkZone
            {
                Id = id,
                Center = center,
                CrossAxis = crossAxis,
                RoadAxis = roadAxis,
                HalfRoadWidth = halfRoadWidth,
                CrosswalkHalfSpan = 1.70f,
                Signal = signal
            };
            zone.OwnedStopLines.Add(stopPos);
            zone.OwnedStopLines.Add(stopNeg);
            _crosswalks.Add(zone);
        }

        private void BuildCrosswalkMarkingsAndZone(
            Transform parent,
            string id,
            Vector3 worldCenter,
            Vector3 roadAxis,
            Vector3 crossAxis,
            float halfRoadWidth,
            float stopSideSign,
            Vector3 approachDir,
            TrafficLightCycler signal)
        {
            Vector3 localCenter = worldCenter - parent.position;
            BuildZebraStripesMesh(parent, id + "_Zebra", localCenter, roadAxis, crossAxis, halfRoadWidth, drawBothStopLines: false, stopSideSign: stopSideSign);

            // Right-hand lane center for approaching vehicles
            Vector3 rightOfApproach = Vector3.Cross(Vector3.up, approachDir).normalized;
            var stopLine = new TrafficStopLine
            {
                stopPosition = worldCenter - approachDir * 2.85f + rightOfApproach * (halfRoadWidth * 0.35f),
                approachDirection = approachDir,
                trafficLight = signal
            };
            _allStopLines.Add(stopLine);

            var zone = new TrafficCrosswalkZone
            {
                Id = id,
                Center = worldCenter,
                CrossAxis = crossAxis,
                RoadAxis = roadAxis,
                HalfRoadWidth = halfRoadWidth,
                CrosswalkHalfSpan = 1.65f,
                Signal = signal
            };
            zone.OwnedStopLines.Add(stopLine);
            _crosswalks.Add(zone);
        }

        // ==================== HIGH-VISIBILITY CANTILEVER SIGNAL & ZEBRA GEOMETRY ====================

        private void BuildCantileverSignalAssembly(
            Transform parent,
            string name,
            Vector3 localBasePos,
            Vector3 faceTrafficDir,
            Vector3 armDir,
            Vector3 pedFaceDir,
            TrafficLightCycler vehicleSignal,
            TrafficLightCycler pedSignal)
        {
            GameObject mast = new GameObject(name);
            mast.transform.SetParent(parent, false);
            mast.transform.localPosition = localBasePos;

            // Combine static steel mast + concrete base + cantilever boom into 1 batched mesh
            var steelParts = new List<CombineInstance>(10);
            var blackParts = new List<CombineInstance>(14);
            var whiteParts = new List<CombineInstance>(6);
            var yellowParts = new List<CombineInstance>(4);

            // Concrete plinth + tall mast + overhead cantilever arm
            AddPart(steelParts, _cubeMesh, new Vector3(0f, 0.24f, 0f), Quaternion.identity, new Vector3(0.42f, 0.48f, 0.42f));
            AddPart(steelParts, _cylMesh,  new Vector3(0f, 2.75f, 0f), Quaternion.identity, new Vector3(0.18f, 2.65f, 0.18f));
            // Yellow reflective safety collar band on lower pole
            AddPart(yellowParts, _cylMesh, new Vector3(0f, 0.95f, 0f), Quaternion.identity, new Vector3(0.20f, 0.22f, 0.20f));
            AddPart(yellowParts, _cylMesh, new Vector3(0f, 1.50f, 0f), Quaternion.identity, new Vector3(0.20f, 0.18f, 0.20f));

            const float armLen = 2.65f;
            Quaternion armRot = Quaternion.LookRotation(armDir, Vector3.up);
            AddPart(steelParts, _cubeMesh, armDir * (armLen * 0.5f) + Vector3.up * 5.20f, armRot, new Vector3(0.14f, 0.14f, armLen));
            // Diagonal gusset brace supporting cantilever arm
            AddPart(steelParts, _cubeMesh, armDir * 0.60f + Vector3.up * 4.78f,
                armRot * Quaternion.Euler(-38f, 0f, 0f), new Vector3(0.09f, 0.09f, 1.35f));

            // 1. OVERHEAD VEHICLE SIGNAL HEAD (hanging over the lane at Y=4.55m)
            Quaternion trafficFaceRot = Quaternion.LookRotation(faceTrafficDir, Vector3.up);
            Vector3 overheadPos = armDir * (armLen - 0.35f) + Vector3.up * 4.58f;
            AddSignalHeadGeometry(blackParts, whiteParts, overheadPos, trafficFaceRot, scale: 1.0f);

            // 2. SECONDARY EYE-LEVEL POLE VEHICLE SIGNAL HEAD (Y=3.15m)
            Vector3 sideHeadPos = faceTrafficDir * 0.22f + Vector3.up * 3.15f;
            AddSignalHeadGeometry(blackParts, whiteParts, sideHeadPos, trafficFaceRot, scale: 0.78f);

            // 3. PEDESTRIAN SIGNAL BOX (DUR / GEÇ) facing across the crosswalk (Y=2.42m)
            Quaternion pedRot = Quaternion.LookRotation(pedFaceDir, Vector3.up);
            Vector3 pedHeadPos = pedFaceDir * 0.24f + Vector3.up * 2.42f;
            AddPart(blackParts, _cubeMesh, pedHeadPos, pedRot, new Vector3(0.32f, 0.64f, 0.24f));
            AddPart(whiteParts, _cubeMesh, pedHeadPos - pedFaceDir * 0.08f, pedRot, new Vector3(0.38f, 0.70f, 0.04f));
            // Visors over pedestrian red & green lenses
            AddPart(blackParts, _cubeMesh, pedHeadPos + pedFaceDir * 0.18f + Vector3.up * 0.24f, pedRot, new Vector3(0.24f, 0.03f, 0.18f));
            AddPart(blackParts, _cubeMesh, pedHeadPos + pedFaceDir * 0.18f - Vector3.up * 0.04f, pedRot, new Vector3(0.24f, 0.03f, 0.18f));

            // Blue-and-white Yaya Geçidi street sign below secondary signal
            GameObject signObj = MakeStaticChild(mast.transform, "CrosswalkSign", _cubeMesh, _signBlueMat,
                faceTrafficDir * 0.16f + Vector3.up * 2.15f, trafficFaceRot, new Vector3(0.52f, 0.52f, 0.04f));
            MakeStaticChild(signObj.transform, "SignTriangle", _cubeMesh, _backingWhiteMat,
                new Vector3(0f, 0f, 0.56f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.56f, 0.56f, 0.22f));

            CommitCombined(mast.transform, "MastSteel", steelParts, _poleMetalMat);
            CommitCombined(mast.transform, "SignalHousings", blackParts, _housingBlackMat);
            CommitCombined(mast.transform, "BackingPlates", whiteParts, _backingWhiteMat);
            CommitCombined(mast.transform, "SafetyStripes", yellowParts, _stripeYellowMat);

            // Thin pole-only CapsuleCollider (never blocks road or crosswalk!)
            CapsuleCollider cap = mast.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 2.65f, 0f);
            cap.radius = 0.14f;
            cap.height = 5.30f;

            // Dynamic glowing lenses (Overhead + Secondary vehicle heads)
            BuildVehicleLenses(mast.transform, overheadPos, faceTrafficDir, trafficFaceRot, 1.0f, vehicleSignal);
            BuildVehicleLenses(mast.transform, sideHeadPos, faceTrafficDir, trafficFaceRot, 0.78f, vehicleSignal);

            // Dynamic pedestrian DUR (Red) & GEÇ (Green) lenses
            Renderer pedRed = MakeLens(mast.transform, "PedLens_Red",
                pedHeadPos + pedFaceDir * 0.13f + Vector3.up * 0.14f, pedRot, new Vector3(0.21f, 0.21f, 0.09f));
            Renderer pedGreen = MakeLens(mast.transform, "PedLens_Green",
                pedHeadPos + pedFaceDir * 0.13f - Vector3.up * 0.14f, pedRot, new Vector3(0.21f, 0.21f, 0.09f));
            pedSignal.AddPedestrianLensRenderers(pedRed, pedGreen);
        }

        private void AddSignalHeadGeometry(List<CombineInstance> blackParts, List<CombineInstance> whiteParts, Vector3 center, Quaternion rot, float scale)
        {
            Vector3 fwd = rot * Vector3.forward;
            // Matte black box + crisp white contrast backing plate behind it
            AddPart(blackParts, _cubeMesh, center, rot, new Vector3(0.42f, 1.22f, 0.34f) * scale);
            AddPart(whiteParts, _cubeMesh, center - fwd * (0.14f * scale), rot, new Vector3(0.56f, 1.36f, 0.05f) * scale);
            // 3 deep hooded sun visors (Red top, Amber mid, Green bottom)
            for (int i = -1; i <= 1; i++)
            {
                float y = (i * 0.36f + 0.16f) * scale;
                AddPart(blackParts, _cubeMesh, center + fwd * (0.25f * scale) + Vector3.up * y, rot, new Vector3(0.32f, 0.035f, 0.24f) * scale);
            }
        }

        private void BuildVehicleLenses(Transform parent, Vector3 headCenter, Vector3 faceDir, Quaternion rot, float scale, TrafficLightCycler signal)
        {
            float dy = 0.36f * scale;
            Vector3 lensScale = new Vector3(0.28f, 0.28f, 0.11f) * scale;
            Vector3 haloScale = new Vector3(0.76f, 0.76f, 1f) * scale;
            Quaternion haloRot = Quaternion.LookRotation(-faceDir, Vector3.up); // Quad front faces -Z

            Vector3 rPos = headCenter + faceDir * (0.18f * scale) + Vector3.up * dy;
            Vector3 aPos = headCenter + faceDir * (0.18f * scale);
            Vector3 gPos = headCenter + faceDir * (0.18f * scale) - Vector3.up * dy;

            Renderer rLens = MakeLens(parent, "Lens_Red", rPos, rot, lensScale);
            Renderer aLens = MakeLens(parent, "Lens_Amber", aPos, rot, lensScale);
            Renderer gLens = MakeLens(parent, "Lens_Green", gPos, rot, lensScale);

            Renderer rHalo = MakeHalo(parent, "Halo_Red", rPos + faceDir * (0.07f * scale), haloRot, haloScale);
            Renderer aHalo = MakeHalo(parent, "Halo_Amber", aPos + faceDir * (0.07f * scale), haloRot, haloScale);
            Renderer gHalo = MakeHalo(parent, "Halo_Green", gPos + faceDir * (0.07f * scale), haloRot, haloScale);

            signal.AddVehicleLensRenderers(rLens, aLens, gLens, rHalo, aHalo, gHalo);
        }

        private void BuildZebraStripesMesh(
            Transform parent,
            string name,
            Vector3 localCenter,
            Vector3 roadAxis,
            Vector3 crossAxis,
            float halfRoadWidth,
            bool drawBothStopLines,
            float stopSideSign)
        {
            var whiteParts = new List<CombineInstance>(20);
            var yellowParts = new List<CombineInstance>(4);
            Quaternion rot = Quaternion.LookRotation(roadAxis, Vector3.up);

            // Crisp zebra bars spanning across the road (perpendicular to traffic!)
            const float barSpacing = 0.88f;
            float span = halfRoadWidth - 0.45f;
            int halfCount = Mathf.Max(2, Mathf.FloorToInt(span / barSpacing));
            for (int i = -halfCount; i <= halfCount; i++)
            {
                Vector3 barPos = localCenter + crossAxis * (i * barSpacing) + Vector3.up * 0.014f;
                AddPart(whiteParts, _cubeMesh, barPos, rot, new Vector3(0.46f, 0.012f, 2.90f));
            }

            // Solid white vehicle stop line(s) 2.65m before the zebra crossing
            if (drawBothStopLines)
            {
                AddPart(whiteParts, _cubeMesh, localCenter - roadAxis * 2.95f + crossAxis * (halfRoadWidth * 0.48f) + Vector3.up * 0.014f,
                    rot, new Vector3(halfRoadWidth * 0.88f, 0.012f, 0.38f));
                AddPart(whiteParts, _cubeMesh, localCenter + roadAxis * 2.95f - crossAxis * (halfRoadWidth * 0.48f) + Vector3.up * 0.014f,
                    rot, new Vector3(halfRoadWidth * 0.88f, 0.012f, 0.38f));
            }
            else if (Mathf.Abs(stopSideSign) > 0.1f)
            {
                // Stop line sits on the approach side across the approaching right lane
                Vector3 approach = -roadAxis * stopSideSign;
                Vector3 rightLane = Vector3.Cross(Vector3.up, approach).normalized;
                AddPart(whiteParts, _cubeMesh, localCenter + roadAxis * (stopSideSign * 2.80f) + rightLane * (halfRoadWidth * 0.46f) + Vector3.up * 0.014f,
                    rot, new Vector3(halfRoadWidth * 0.88f, 0.012f, 0.38f));
            }

            // Yellow tactile curb warning strips at both sidewalk entries of the crosswalk
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 tactilePos = localCenter + crossAxis * (side * (halfRoadWidth + 0.30f)) + Vector3.up * 0.022f;
                AddPart(yellowParts, _cubeMesh, tactilePos, rot, new Vector3(0.36f, 0.014f, 2.90f));
            }

            CommitCombined(parent, name, whiteParts, _zebraWhiteMat);
            CommitCombined(parent, name + "_Tactile", yellowParts, _stripeYellowMat);
        }

        private Renderer MakeLens(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            GameObject go = MakeStaticChild(parent, name, _sphereMesh, _lensMat, localPos, localRot, localScale);
            return go.GetComponent<Renderer>();
        }

        private Renderer MakeHalo(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            GameObject go = MakeStaticChild(parent, name, _quadMesh, _haloMat, localPos, localRot, localScale);
            return go.GetComponent<Renderer>();
        }

        private static GameObject MakeStaticChild(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void AddPart(List<CombineInstance> list, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(pos, rot, scale) });
        }

        private void CommitCombined(Transform parent, string name, List<CombineInstance> parts, Material mat)
        {
            if (parts.Count == 0) return;
            Mesh combined = new Mesh { name = name };
            combined.CombineMeshes(parts.ToArray(), true, true);
            combined.UploadMeshData(true);
            _owned.Add(combined);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = combined;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ==================== LIVING CROSSWALK CITIZENS ====================

        private void SpawnCrosswalkCitizens()
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            bool isLow = GraphicsProfileManager.Instance != null &&
                         GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;

            // Pick 6 high-visibility neighborhood crosswalks where the player immediately sees lively obeying pedestrians!
            string[] targetIds = isLow
                ? new[] { "Selman_Center_Crossing", "SelmanCrossing_Existing", "Int_Selman_SeyyidKutup_CW_E" }
                : new[]
                {
                    "Selman_Center_Crossing",
                    "SelmanCrossing_Existing",
                    "Int_Selman_SeyyidKutup_CW_E",
                    "Int_Selman_AbdulkadirUdeh_CW_W",
                    "Int_SeyyidKutup_Mursit_CW_S",
                    "Int_SeyyidKutup_PetrolYolu_CW_N"
                };

            Transform citRoot = new GameObject("CrosswalkCitizens").transform;
            citRoot.SetParent(transform, false);

            string[] names = { "Emre", "Zeynep", "Burak", "Elif", "Kaan", "Merve", "Can", "Selin" };
            CharacterArchetype[] archetypes =
            {
                CharacterArchetype.CasualMale, CharacterArchetype.CasualFemale,
                CharacterArchetype.Worker, CharacterArchetype.SportyYouth,
                CharacterArchetype.SportyYouth, CharacterArchetype.CasualFemale,
                CharacterArchetype.ElderMale, CharacterArchetype.ElderFemale
            };
            Color[] shirts =
            {
                new Color(0.18f, 0.42f, 0.68f), new Color(0.76f, 0.28f, 0.34f),
                new Color(0.24f, 0.56f, 0.42f), new Color(0.84f, 0.62f, 0.20f),
                new Color(0.36f, 0.30f, 0.58f), new Color(0.16f, 0.54f, 0.62f),
                new Color(0.52f, 0.44f, 0.36f), new Color(0.68f, 0.36f, 0.48f)
            };

            int idx = 0;
            for (int t = 0; t < targetIds.Length; t++)
            {
                TrafficCrosswalkZone zone = FindCrosswalkById(targetIds[t]);
                if (zone == null || zone.Signal == null) continue;

                // Spawn 2 citizens per crosswalk starting on opposite curbs
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 curbPos = zone.Center
                                      + zone.CrossAxis * (side * (zone.HalfRoadWidth + 1.15f))
                                      + zone.RoadAxis * (side * 0.65f);
                    curbPos.y = 0.06f;

                    GameObject npcGo = new GameObject($"CrosswalkCitizen_{names[idx % names.Length]}_{idx}");
                    npcGo.transform.SetParent(citRoot, false);
                    npcGo.transform.position = curbPos;
                    npcGo.transform.rotation = Quaternion.LookRotation(-zone.CrossAxis * side, Vector3.up);

                    CapsuleCollider col = npcGo.AddComponent<CapsuleCollider>();
                    col.center = new Vector3(0f, 0.90f, 0f);
                    col.radius = 0.30f;
                    col.height = 1.78f;

                    Rigidbody rb = npcGo.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                    rb.useGravity = false;

                    GameObject body = Instantiate(template.gameObject, npcGo.transform);
                    body.name = "HumanoidVisual";
                    body.transform.localPosition = Vector3.zero;
                    body.transform.localRotation = Quaternion.identity;
                    ProceduralHumanoid hum = body.GetComponent<ProceduralHumanoid>();
                    if (hum != null)
                    {
                        MixamoNpcSkin.TryAttach(hum, archetypes[idx % archetypes.Length], shirts[idx % shirts.Length], leatherCoat: false, tintStrength: 0.76f);
                        hum.SetLocomotion(0f, true, 0f);
                    }

                    CrosswalkCitizenActor actor = npcGo.AddComponent<CrosswalkCitizenActor>();
                    actor.Initialize(zone, hum, rb, names[idx % names.Length], side, side * 0.65f, 1.70f + (idx % 3) * 0.16f);
                    _crosswalkCitizens.Add(actor);
                    idx++;
                }
            }
        }

        private TrafficCrosswalkZone FindCrosswalkById(string id)
        {
            for (int i = 0; i < _crosswalks.Count; i++)
            {
                if (_crosswalks[i] != null && string.Equals(_crosswalks[i].Id, id, StringComparison.Ordinal))
                    return _crosswalks[i];
            }
            return null;
        }

        /// <summary>
        /// Spawns single-material SRP-batched WorldKit cast-iron ISKI manhole covers (Road_ManholeCover)
        /// and curbside storm drain grates (Road_StormDrain) along Selman Sokağı and major signalized intersections.
        /// Zero colliders and flush Y=+0.014m offset eliminate physics bumps and Z-fighting.
        /// Falls back to legacy RoadInfra meshes only if WorldKit models are unavailable.
        /// </summary>
        private void SpawnRoadMicroDetails()
        {
            bool useKitManhole = WorldKit.Has("Road_ManholeCover");
            bool useKitDrain = WorldKit.Has("Road_StormDrain");

            Mesh manholeMesh = null;
            Material manholeMat = null;
            Mesh drainMesh = null;
            Material drainMat = null;

            if (!useKitManhole)
            {
                GameObject manholePrefab = Resources.Load<GameObject>("RoadInfra/Street_ManholeCover");
                manholeMat = Resources.Load<Material>("RoadInfra/M_PBR_ManholeCover");
                manholeMesh = manholePrefab != null ? manholePrefab.GetComponentInChildren<MeshFilter>(true)?.sharedMesh : null;
            }
            if (!useKitDrain)
            {
                GameObject drainPrefab = Resources.Load<GameObject>("RoadInfra/Street_StormDrain");
                drainMat = Resources.Load<Material>("RoadInfra/M_PBR_StormDrain");
                drainMesh = drainPrefab != null ? drainPrefab.GetComponentInChildren<MeshFilter>(true)?.sharedMesh : null;
            }

            if (!useKitManhole && !useKitDrain && (manholeMesh == null || manholeMat == null) && (drainMesh == null || drainMat == null))
            {
                return;
            }

            Transform infraRoot = new GameObject("RoadSurfaceMicroDetails").transform;
            infraRoot.SetParent(transform, false);

            bool isMobile = Application.platform == RuntimePlatform.Android ||
                            Application.platform == RuntimePlatform.IPhonePlayer;
            float mobileCullScale = isMobile ? 1.65f : 1.0f;

            void PlaceMicroDetail(string name, string kitModel, bool useKit, Mesh fallbackMesh, Material fallbackMat, Vector3 pos, float yawDeg, float cullHeightPct)
            {
                if (useKit)
                {
                    WorldKit.Place(kitModel, infraRoot, pos, yawDeg, shadows: false, name: name);
                    return;
                }
                if (fallbackMesh == null || fallbackMat == null) return;
                GameObject go = new GameObject(name);
                go.transform.SetParent(infraRoot, false);
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = fallbackMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = fallbackMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                LODGroup lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(cullHeightPct * mobileCullScale, new Renderer[] { mr }) });
                lg.RecalculateBounds();
            }

            int manholeCount = 0;
            int drainCount = 0;

            // 1. Along Selman Sokağı (Z = 0, road width +-3.8m) every 26m: manhole in right lane + curbside storm drains
            for (float x = -72f; x <= 84f; x += 26f)
            {
                if (Mathf.Abs(x - (-3.5f)) < 5.5f) continue; // Keep clear of mid-block crosswalk zebra
                PlaceMicroDetail($"ISKI_Manhole_Selman_{manholeCount++}", "Road_ManholeCover", useKitManhole, manholeMesh, manholeMat,
                    new Vector3(x, 0.014f, 1.35f), (x * 17f) % 360f, 0.014f);
                PlaceMicroDetail($"StormDrain_SelmanN_{drainCount++}", "Road_StormDrain", useKitDrain, drainMesh, drainMat,
                    new Vector3(x + 6.5f, 0.014f, 3.35f), 0f, 0.016f);
                PlaceMicroDetail($"StormDrain_SelmanS_{drainCount++}", "Road_StormDrain", useKitDrain, drainMesh, drainMat,
                    new Vector3(x - 6.5f, 0.014f, -3.35f), 180f, 0.016f);
            }

            // 2. Pair every signalized crosswalk with curbside storm drain grates & nearby utility manhole
            for (int i = 0; i < _crosswalks.Count; i++)
            {
                TrafficCrosswalkZone z = _crosswalks[i];
                if (z == null) continue;
                float yaw = Mathf.Atan2(z.RoadAxis.x, z.RoadAxis.z) * Mathf.Rad2Deg;
                Vector3 curbA = z.Center + z.CrossAxis * (z.HalfRoadWidth - 0.35f) + z.RoadAxis * 3.8f;
                Vector3 curbB = z.Center - z.CrossAxis * (z.HalfRoadWidth - 0.35f) - z.RoadAxis * 3.8f;
                curbA.y = 0.014f;
                curbB.y = 0.014f;
                PlaceMicroDetail($"StormDrain_CW_{i}_A", "Road_StormDrain", useKitDrain, drainMesh, drainMat, curbA, yaw + 90f, 0.016f);
                PlaceMicroDetail($"StormDrain_CW_{i}_B", "Road_StormDrain", useKitDrain, drainMesh, drainMat, curbB, yaw - 90f, 0.016f);

                if (i % 2 == 0)
                {
                    Vector3 mhPos = z.Center + z.RoadAxis * 5.2f + z.CrossAxis * 1.25f;
                    mhPos.y = 0.014f;
                    PlaceMicroDetail($"ISKI_Manhole_CW_{manholeCount++}", "Road_ManholeCover", useKitManhole, manholeMesh, manholeMat, mhPos, (i * 47f) % 360f, 0.014f);
                }
            }
        }
    }

    /// <summary>
    /// Dedicated neighborhood citizen who visibly obeys their assigned traffic light:
    /// walks to the curb, waits patiently while the pedestrian signal is RED (facing the crossing &amp; signal),
    /// and walks briskly across the zebra stripes as soon as GREEN illuminates (finishing cleanly even if amber/red starts mid-road).
    /// </summary>
    public sealed class CrosswalkCitizenActor : MonoBehaviour
    {
        private TrafficCrosswalkZone _zone;
        private ProceduralHumanoid _hum;
        private Rigidbody _rb;
        private string _displayName;
        private int _currentSide; // -1 or +1 curb
        private float _laneOffset;
        private float _walkSpeed;
        private float _restTimer;
        private float _nextChatAt;
        private bool _wasWaitingAtRed;
        private float _cullTimer;
        private bool _inMidCrossing;

        public void Initialize(TrafficCrosswalkZone zone, ProceduralHumanoid hum, Rigidbody rb, string displayName, int startSide, float laneOffset, float walkSpeed)
        {
            _zone = zone;
            _hum = hum;
            _rb = rb;
            _displayName = displayName;
            _currentSide = startSide >= 0 ? 1 : -1;
            _laneOffset = laneOffset;
            _walkSpeed = walkSpeed;
            _restTimer = UnityEngine.Random.Range(1.2f, 3.8f);
            _nextChatAt = Time.time + UnityEngine.Random.Range(10f, 24f);
        }

        internal void TickFromManager(float dt, Vector3 playerPos)
        {
            if (_zone == null || _zone.Signal == null || dt <= 0f) return;

            float distSq = (playerPos - _zone.Center).sqrMagnitude;

            _cullTimer -= dt;
            if (_cullTimer <= 0f)
            {
                _cullTimer = 0.6f;
                bool visible = distSq <= 95f * 95f;
                if (_hum != null && _hum.gameObject.activeSelf != visible) _hum.gameObject.SetActive(visible);
            }
            if (_hum != null && !_hum.gameObject.activeSelf) return;

            int targetSide = -_currentSide;
            Vector3 targetCurb = _zone.Center
                                 + _zone.CrossAxis * (targetSide * (_zone.HalfRoadWidth + 1.15f))
                                 + _zone.RoadAxis * _laneOffset;
            targetCurb.y = transform.position.y;

            Vector3 toTarget = targetCurb - transform.position;
            toTarget.y = 0f;
            float remaining = toTarget.magnitude;

            if (remaining <= 0.45f)
            {
                _currentSide = targetSide;
                _inMidCrossing = false;
                _restTimer = UnityEngine.Random.Range(2.5f, 5.5f);
                _hum?.SetLocomotion(0f, true, 0f);
                return;
            }

            if (_restTimer > 0f && !_inMidCrossing)
            {
                _restTimer -= dt;
                // Face across the street while resting at the curb
                Vector3 lookDir = -_zone.CrossAxis * _currentSide;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir, Vector3.up), 1f - Mathf.Exp(-6f * dt));
                _hum?.SetLocomotion(0f, true, 0f);
                return;
            }

            Vector3 moveDir = toTarget / remaining;

            // Check curb red-light obedience! Once in mid-crossing, finish briskly to far curb.
            if (!_inMidCrossing && _zone.ShouldPedestrianWaitAtCurb(transform.position, moveDir, out Vector3 faceAcross))
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceAcross, Vector3.up), 1f - Mathf.Exp(-7f * dt));
                _hum?.SetLocomotion(0f, true, 0f);
                if (!_wasWaitingAtRed && distSq <= 16f * 16f && Time.time >= _nextChatAt)
                {
                    _nextChatAt = Time.time + 26f;
                    bool en = LocalizationService.IsEnglish;
                    NpcSpeechBubbleManager.Say(transform, _displayName,
                        en ? "Red light — let's wait for green." : "Kırmızı ışık, yeşil yanmasını bekleyelim.",
                        2.8f, NpcBubbleMood.Friendly, 1.95f);
                }
                _wasWaitingAtRed = true;
                return;
            }

            // Green light! Announce occasionally when stepping off the curb after waiting
            if (_wasWaitingAtRed)
            {
                _wasWaitingAtRed = false;
                if (distSq <= 16f * 16f && Time.time >= _nextChatAt)
                {
                    _nextChatAt = Time.time + 28f;
                    bool en = LocalizationService.IsEnglish;
                    NpcSpeechBubbleManager.Say(transform, _displayName,
                        en ? "Green light, safe to cross!" : "Yeşil yandı, yaya geçidinden geçelim!",
                        2.4f, NpcBubbleMood.Friendly, 1.95f);
                }
            }

            // Detect entry into roadway so they finish crossing smoothly even if pedestrian green begins flashing/ends
            float absCross = Mathf.Abs(Vector3.Dot(transform.position - _zone.Center, _zone.CrossAxis));
            if (absCross < _zone.HalfRoadWidth - 0.10f) _inMidCrossing = true;

            float speed = (_inMidCrossing && !_zone.Signal.IsPedestrianGreen) ? _walkSpeed * 1.45f : _walkSpeed;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), 1f - Mathf.Exp(-8f * dt));

            Vector3 next = transform.position + moveDir * Mathf.Min(remaining, speed * dt);
            next.y = 0.06f;
            if (_rb != null && _rb.isKinematic) _rb.MovePosition(next);
            else transform.position = next;

            _hum?.SetLocomotion(speed, true, 0f, moveDir);
        }
    }
}
