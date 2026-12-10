using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Istanbul İETT Municipal Bus System ("131S · Sultanbeyli Ring") — community request by Ali Buğra:
    /// - Iconic yellow &amp; anthracite 10.2m Istanbul İETT city bus continuously cruising Sultanbeyli's main avenues.
    /// - 6 glass-shelter İETT bus stops with blue-white "D" totem signs along Fatih Blv., Abdülkadir Udeh Cd., Kadife Sk. &amp; Seyyid Kutup Cd.
    /// - Two playable modes:
    ///   1) Ride as a Passenger (İstanbulkart 10 ₺): autonomous scenic loop with stop announcements &amp; "İnecek Var" exit.
    ///   2) Drive the Bus (İETT Şoför Vardiyası): manual driving with opening double doors, passenger boarding &amp; +55–85 ₺ per stop!
    /// - Live moving bus position exposed for Minimap &amp; Full-Screen Map tracking.
    /// </summary>
    public sealed class IstanbulBusSystem : MonoBehaviour
    {
        public static IstanbulBusSystem Instance { get; private set; }

        public enum BusPlayerMode
        {
            None = 0,
            Passenger = 1,
            Driver = 2
        }

        public struct BusStopDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public Vector3 RoadStopPos;
            public Vector3 ShelterPos;
            public float ShelterYaw;
        }

        public static readonly BusStopDef[] Stops =
        {
            new BusStopDef
            {
                Id = "iett_stop_saatkulesi",
                NameTr = "Fatih Saat Kulesi Durağı",
                NameEn = "Clock Tower Bus Stop",
                RoadStopPos = new Vector3(12f, 0.1f, 136f),
                ShelterPos  = new Vector3(12f, 0.05f, 128.8f),
                ShelterYaw  = 0f
            },
            new BusStopDef
            {
                Id = "iett_stop_ciftlik",
                NameTr = "Aydos Çiftlik Kavşağı",
                NameEn = "Aydos Farm Junction",
                RoadStopPos = new Vector3(97.5f, 0.1f, 4f),
                ShelterPos  = new Vector3(105.0f, 0.05f, 4f),
                ShelterYaw  = -90f
            },
            new BusStopDef
            {
                Id = "iett_stop_arena",
                NameTr = "4v4 Arena & Kadife Durağı",
                NameEn = "4v4 Arena & Kadife Stop",
                RoadStopPos = new Vector3(52f, 0.1f, -186.5f),
                ShelterPos  = new Vector3(52f, 0.05f, -193.5f),
                ShelterYaw  = 0f
            },
            new BusStopDef
            {
                Id = "iett_stop_atlas",
                NameTr = "Hamidiye Atlas AVM Durağı",
                NameEn = "Hamidiye Atlas Mall Stop",
                RoadStopPos = new Vector3(-86.5f, 0.1f, -54f),
                ShelterPos  = new Vector3(-94.0f, 0.05f, -54f),
                ShelterYaw  = 90f
            },
            new BusStopDef
            {
                Id = "iett_stop_selman",
                NameTr = "Selman Sk. · Evim No:48",
                NameEn = "Selman St. · Home No:48",
                RoadStopPos = new Vector3(-86.5f, 0.1f, 8f),
                ShelterPos  = new Vector3(-79.0f, 0.05f, 8f),
                ShelterYaw  = -90f
            },
            new BusStopDef
            {
                Id = "iett_stop_galeri",
                NameTr = "Oto Galeri & Mürşit Cd.",
                NameEn = "Auto Gallery & Mürşit Ave",
                RoadStopPos = new Vector3(-86.5f, 0.1f, 56f),
                ShelterPos  = new Vector3(-94.0f, 0.05f, 56f),
                ShelterYaw  = 90f
            }
        };

        // Road-aligned clockwise ring waypoints along wide Sultanbeyli boulevards
        // (Fatih Blvd Z=136 -> Abdülkadir Udeh X=97.5 -> Kadife Sk Z=-186.5 -> Seyyid Kutup X=-86.5)
        public static readonly Vector3[] RouteLoop =
        {
            new Vector3( 12.0f, 0.1f,  136.0f), // 0: Stop 0 (Fatih Saat Kulesi)
            new Vector3( 97.5f, 0.1f,  136.0f), // 1: NE corner
            new Vector3( 97.5f, 0.1f,    4.0f), // 2: Stop 1 (Aydos Çiftlik)
            new Vector3( 97.5f, 0.1f, -186.5f), // 3: SE corner
            new Vector3( 52.0f, 0.1f, -186.5f), // 4: Stop 2 (4v4 Arena & Kadife)
            new Vector3(-86.5f, 0.1f, -186.5f), // 5: SW corner
            new Vector3(-86.5f, 0.1f,  -54.0f), // 6: Stop 3 (Atlas AVM)
            new Vector3(-86.5f, 0.1f,    8.0f), // 7: Stop 4 (Selman Sk. / Home)
            new Vector3(-86.5f, 0.1f,   56.0f), // 8: Stop 5 (Oto Galeri)
            new Vector3(-86.5f, 0.1f,  136.0f)  // 9: NW corner -> back to 0
        };

        private static readonly int[] WaypointToStopIndex = { 0, -1, 1, -1, 2, -1, 3, 4, 5, -1 };

        private const int PassengerFareTl = 10;
        private const float AutoCruiseSpeed = 9.5f;   // ~34 km/h realistic neighborhood cruise
        private const float StopDwellSeconds = 4.6f;

        public BusPlayerMode CurrentMode { get; private set; } = BusPlayerMode.None;
        public bool IsPlayerOnBus => CurrentMode != BusPlayerMode.None;
        public bool IsPlayerDrivingBus => CurrentMode == BusPlayerMode.Driver;
        public Vector3 BusWorldPosition => _busRoot != null ? _busRoot.position : RouteLoop[0];
        public float BusHeadingYaw => _busYaw;
        public bool HasDriverWaypoint => CurrentMode == BusPlayerMode.Driver;
        public Vector3 ActiveDriverStopPosition => Stops[_driverTargetStopIdx].RoadStopPos;

        private Transform _busRoot;
        private Transform _frontDoorLeaf;
        private Transform _midDoorLeaf;
        private readonly List<Transform> _wheels = new List<Transform>(6);
        private Renderer _brakeLightsRenderer;
        private Material _brakeLightMat;
        private GameObject _driverStopBeacon;

        private int _routeIdx = 1;
        private float _busYaw = 90f;
        private float _busSpeed;
        private float _dwellTimer;
        private float _doorOpen01;
        private bool _doorsCommandOpen;
        private int _currentAtStopIdx = 0;

        // Driver shift state
        private int _driverTargetStopIdx;
        private int _driverStopsServed;
        private int _driverPassengers;
        private int _driverTotalEarned;
        private float _driverServeCooldown;

        // UI (Choice modal + Active Bus HUD)
        private Canvas _canvas;
        private GameObject _choiceModal;
        private Text _choiceTitleText;
        private Text _choiceBodyText;
        private GameObject _busHud;
        private Text _busHudText;
        private Button _busActionBtn;
        private Text _busActionBtnLabel;
        private Button _busExitBtn;
        private Text _busExitBtnLabel;
        private int _pendingStopIdx = -1;

        private bool _subscribed;
        private readonly List<Material> _mats = new List<Material>(16);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_IstanbulBusSystem");
            go.AddComponent<IstanbulBusSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildBusStops();
            BuildIstanbulBus();
            BuildBusUi();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        private Material MakeMat(Color col, float smooth = 0.35f, float metal = 0.05f, Color? emit = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (emit.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit.Value);
            }
            _mats.Add(m);
            return m;
        }

        private static GameObject AddPart(
            Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 localScale, Material mat,
            bool removeCollider = true, Vector3? localEuler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (localEuler.HasValue) go.transform.localEulerAngles = localEuler.Value;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            if (removeCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            return go;
        }

        private void BuildBusStops()
        {
            Material darkSteel = MakeMat(new Color(0.15f, 0.18f, 0.23f), 0.55f, 0.5f);
            Material iettBlue  = MakeMat(new Color(0.08f, 0.42f, 0.78f), 0.4f, 0.1f, new Color(0.06f, 0.32f, 0.65f) * 0.45f);
            Material iettYellow = MakeMat(new Color(0.96f, 0.76f, 0.10f), 0.45f, 0.08f, new Color(0.96f, 0.76f, 0.10f) * 0.4f);
            Material glass     = MakeMat(new Color(0.36f, 0.62f, 0.78f, 0.85f), 0.85f, 0.2f);
            Material wood      = MakeMat(new Color(0.56f, 0.38f, 0.22f), 0.25f, 0f);
            Material whiteMat  = MakeMat(new Color(0.94f, 0.96f, 0.99f), 0.3f, 0f);

            for (int i = 0; i < Stops.Length; i++)
            {
                BusStopDef s = Stops[i];
                GameObject stopRoot = new GameObject($"IETT_Stop_{s.Id}");
                stopRoot.transform.SetParent(transform, false);
                stopRoot.transform.position = s.ShelterPos;
                stopRoot.transform.rotation = Quaternion.Euler(0f, s.ShelterYaw, 0f);

                // Modern Istanbul Glass Rain Shelter
                AddPart(stopRoot.transform, "BasePad", PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(4.4f, 0.10f, 1.75f), darkSteel, removeCollider: false);
                AddPart(stopRoot.transform, "PostL", PrimitiveType.Cube, new Vector3(-1.9f, 1.25f, -0.55f), new Vector3(0.12f, 2.4f, 0.12f), darkSteel);
                AddPart(stopRoot.transform, "PostR", PrimitiveType.Cube, new Vector3( 1.9f, 1.25f, -0.55f), new Vector3(0.12f, 2.4f, 0.12f), darkSteel);
                AddPart(stopRoot.transform, "Roof", PrimitiveType.Cube, new Vector3(0f, 2.48f, -0.05f), new Vector3(4.3f, 0.14f, 1.85f), darkSteel);
                AddPart(stopRoot.transform, "RoofAccentStripe", PrimitiveType.Cube, new Vector3(0f, 2.52f, 0.82f), new Vector3(4.25f, 0.12f, 0.10f), iettYellow);
                AddPart(stopRoot.transform, "BackGlass", PrimitiveType.Cube, new Vector3(0f, 1.32f, -0.60f), new Vector3(3.65f, 1.95f, 0.06f), glass);
                AddPart(stopRoot.transform, "BenchSeat", PrimitiveType.Cube, new Vector3(0f, 0.52f, -0.25f), new Vector3(2.8f, 0.10f, 0.45f), wood);

                // Iconic Istanbul Blue-White "D" Totem Pole
                AddPart(stopRoot.transform, "TotemPole", PrimitiveType.Cylinder, new Vector3(2.55f, 1.45f, 0.25f), new Vector3(0.11f, 1.45f, 0.11f), darkSteel);
                AddPart(stopRoot.transform, "TotemSignBlue", PrimitiveType.Cube, new Vector3(2.55f, 2.65f, 0.25f), new Vector3(0.75f, 0.88f, 0.14f), iettBlue);
                AddPart(stopRoot.transform, "TotemSignWhite", PrimitiveType.Cube, new Vector3(2.55f, 2.75f, 0.25f), new Vector3(0.45f, 0.45f, 0.16f), whiteMat);
                AddPart(stopRoot.transform, "TotemRouteYellow", PrimitiveType.Cube, new Vector3(2.55f, 2.08f, 0.25f), new Vector3(0.70f, 0.28f, 0.15f), iettYellow);

                // Interactable trigger at every İETT stop
                SphereCollider trigCol = stopRoot.AddComponent<SphereCollider>();
                trigCol.isTrigger = true;
                trigCol.radius = 3.2f;
                InteractableTrigger trig = stopRoot.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, s.Id, s.NameTr, 3.5f);
                trig.SetCustomPrompt(
                    $"İETT 131S Otobüsü · {s.NameTr} (Bin / Sür)",
                    $"İETT 131S City Bus · {s.NameEn} (Ride / Drive)");
            }
        }

        private void BuildIstanbulBus()
        {
            GameObject bus = new GameObject("Istanbul_IETT_Bus_131S");
            bus.transform.SetParent(transform, false);
            bus.transform.position = RouteLoop[0];
            bus.transform.rotation = Quaternion.Euler(0f, _busYaw, 0f);
            _busRoot = bus.transform;

            // Iconic Istanbul İETT Materials
            Material iettYellow   = MakeMat(new Color(0.96f, 0.76f, 0.08f), 0.58f, 0.12f);
            Material iettTurq     = MakeMat(new Color(0.10f, 0.66f, 0.72f), 0.52f, 0.10f);
            Material charcoal     = MakeMat(new Color(0.13f, 0.16f, 0.20f), 0.45f, 0.22f);
            Material roofWhite    = MakeMat(new Color(0.90f, 0.92f, 0.94f), 0.35f, 0.05f);
            Material tintedGlass  = MakeMat(new Color(0.12f, 0.22f, 0.30f), 0.92f, 0.28f);
            Material ledAmber     = MakeMat(new Color(1.0f, 0.68f, 0.10f), 0.2f, 0f, new Color(1.0f, 0.64f, 0.08f) * 2.2f);
            Material headlightMat = MakeMat(new Color(1.0f, 0.97f, 0.88f), 0.8f, 0f, new Color(1.0f, 0.95f, 0.82f) * 2.0f);
            _brakeLightMat        = MakeMat(new Color(0.86f, 0.10f, 0.12f), 0.6f, 0f, new Color(0.92f, 0.10f, 0.10f) * 0.9f);
            Material tireMat      = MakeMat(new Color(0.10f, 0.11f, 0.12f), 0.22f, 0.02f);
            Material rimMat       = MakeMat(new Color(0.76f, 0.79f, 0.84f), 0.75f, 0.75f);
            Material doorGlass    = MakeMat(new Color(0.18f, 0.34f, 0.44f), 0.88f, 0.22f);

            // Chassis & Main Iconic Yellow Body (10.2m long x 2.55m wide x 3.1m tall)
            AddPart(_busRoot, "ChassisUndercarriage", PrimitiveType.Cube, new Vector3(0f, 0.58f, 0f), new Vector3(2.44f, 0.36f, 9.8f), charcoal);
            AddPart(_busRoot, "LowerBodyYellow", PrimitiveType.Cube, new Vector3(0f, 1.12f, 0f), new Vector3(2.55f, 0.96f, 10.15f), iettYellow);
            AddPart(_busRoot, "IstanbulTurquoiseBelt", PrimitiveType.Cube, new Vector3(0f, 1.56f, 0f), new Vector3(2.58f, 0.14f, 10.18f), iettTurq);

            // Panoramic Tinted Window Band + Pillars
            AddPart(_busRoot, "WindowCabinBand", PrimitiveType.Cube, new Vector3(0f, 2.22f, 0f), new Vector3(2.52f, 1.18f, 10.02f), tintedGlass);
            for (float pz = -4.2f; pz <= 4.2f; pz += 1.68f)
            {
                AddPart(_busRoot, "WindowPillar", PrimitiveType.Cube, new Vector3(0f, 2.22f, pz), new Vector3(2.56f, 1.20f, 0.16f), charcoal);
            }

            // Upper Yellow Crown + Roof + Dual AC Condenser Pods
            AddPart(_busRoot, "UpperCrownYellow", PrimitiveType.Cube, new Vector3(0f, 2.94f, 0f), new Vector3(2.54f, 0.32f, 10.12f), iettYellow);
            AddPart(_busRoot, "RoofCap", PrimitiveType.Cube, new Vector3(0f, 3.12f, 0f), new Vector3(2.38f, 0.12f, 9.75f), roofWhite);
            AddPart(_busRoot, "RoofAC_Front", PrimitiveType.Cube, new Vector3(0f, 3.28f, 1.8f), new Vector3(1.55f, 0.24f, 2.15f), roofWhite);
            AddPart(_busRoot, "RoofAC_Rear", PrimitiveType.Cube, new Vector3(0f, 3.28f, -2.1f), new Vector3(1.55f, 0.24f, 2.15f), roofWhite);

            // Glowing Amber LED Matrix Route Signs ("131S SULTANBEYLİ")
            AddPart(_busRoot, "FrontLedMatrixBg", PrimitiveType.Cube, new Vector3(0f, 2.86f, 5.08f), new Vector3(1.88f, 0.30f, 0.06f), charcoal);
            AddPart(_busRoot, "FrontLedMatrixGlow", PrimitiveType.Cube, new Vector3(0f, 2.86f, 5.11f), new Vector3(1.62f, 0.16f, 0.04f), ledAmber);
            AddPart(_busRoot, "RearLedMatrixGlow", PrimitiveType.Cube, new Vector3(0f, 2.84f, -5.10f), new Vector3(0.75f, 0.18f, 0.04f), ledAmber);

            // Front Bumper, Grille, Headlights, Mirrors & Rear Brake Lights
            AddPart(_busRoot, "FrontBumper", PrimitiveType.Cube, new Vector3(0f, 0.62f, 5.12f), new Vector3(2.54f, 0.38f, 0.22f), charcoal);
            AddPart(_busRoot, "HeadlightL", PrimitiveType.Cube, new Vector3(-0.92f, 0.92f, 5.10f), new Vector3(0.42f, 0.20f, 0.08f), headlightMat);
            AddPart(_busRoot, "HeadlightR", PrimitiveType.Cube, new Vector3( 0.92f, 0.92f, 5.10f), new Vector3(0.42f, 0.20f, 0.08f), headlightMat);
            AddPart(_busRoot, "MirrorL", PrimitiveType.Cube, new Vector3(-1.42f, 2.15f, 4.88f), new Vector3(0.24f, 0.42f, 0.14f), charcoal);
            AddPart(_busRoot, "MirrorR", PrimitiveType.Cube, new Vector3( 1.42f, 2.15f, 4.88f), new Vector3(0.24f, 0.42f, 0.14f), charcoal);

            GameObject tailStrip = AddPart(_busRoot, "TailLights", PrimitiveType.Cube, new Vector3(0f, 1.05f, -5.10f), new Vector3(2.26f, 0.22f, 0.08f), _brakeLightMat);
            _brakeLightsRenderer = tailStrip.GetComponent<Renderer>();

            // Sliding Double Passenger Doors on the Curb (+X) Side
            _frontDoorLeaf = AddPart(_busRoot, "FrontDoorLeaf", PrimitiveType.Cube, new Vector3(1.29f, 1.62f, 3.65f), new Vector3(0.08f, 2.15f, 1.12f), doorGlass).transform;
            _midDoorLeaf   = AddPart(_busRoot, "MidDoorLeaf", PrimitiveType.Cube, new Vector3(1.29f, 1.62f, -0.35f), new Vector3(0.08f, 2.15f, 1.24f), doorGlass).transform;

            // 4 Heavy City Bus Wheels
            Vector3[] wheelOffsets =
            {
                new Vector3(-1.24f, 0.52f,  3.15f),
                new Vector3( 1.24f, 0.52f,  3.15f),
                new Vector3(-1.24f, 0.52f, -2.75f),
                new Vector3( 1.24f, 0.52f, -2.75f)
            };
            _wheels.Clear();
            for (int i = 0; i < wheelOffsets.Length; i++)
            {
                GameObject wPivot = new GameObject($"BusWheel_{i}");
                wPivot.transform.SetParent(_busRoot, false);
                wPivot.transform.localPosition = wheelOffsets[i];
                AddPart(wPivot.transform, "Tire", PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.02f, 0.24f, 1.02f), tireMat, true, new Vector3(0f, 0f, 90f));
                AddPart(wPivot.transform, "Rim", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.56f, 0.27f, 0.56f), rimMat, true, new Vector3(0f, 0f, 90f));
                _wheels.Add(wPivot.transform);
            }

            // Solid BoxCollider + Walk-up Boarding Trigger on the Bus itself
            BoxCollider hullCol = bus.AddComponent<BoxCollider>();
            hullCol.center = new Vector3(0f, 1.6f, 0f);
            hullCol.size = new Vector3(2.55f, 2.9f, 10.1f);

            SphereCollider boardCol = bus.AddComponent<SphereCollider>();
            boardCol.isTrigger = true;
            boardCol.center = new Vector3(0f, 1.2f, 1.2f);
            boardCol.radius = 4.6f;

            InteractableTrigger trig = bus.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, "iett_bus_131s", "İETT 131S Otobüsü", 5.0f);
            trig.SetCustomPrompt("131S İETT Otobüsüne Bin / Sür", "Board / Drive 131S İETT City Bus");
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;

            if (trig.InteractableId == "iett_bus_131s")
            {
                OpenChoiceModal(-1);
                return;
            }

            for (int i = 0; i < Stops.Length; i++)
            {
                if (trig.InteractableId == Stops[i].Id)
                {
                    OpenChoiceModal(i);
                    return;
                }
            }
        }

        private void OpenChoiceModal(int fromStopIdx)
        {
            if (IsPlayerOnBus || _choiceModal == null) return;
            _pendingStopIdx = fromStopIdx;

            bool en = LocalizationService.IsEnglish;
            string stopName = fromStopIdx >= 0
                ? (en ? Stops[fromStopIdx].NameEn : Stops[fromStopIdx].NameTr)
                : (en ? "131S · Sultanbeyli Ring" : "131S · Sultanbeyli Ring Hattı");

            _choiceTitleText.text = en ? $"İETT 131S · {stopName}" : $"İETT 131S · {stopName}";
            _choiceBodyText.text = en
                ? $"Choose how you want to experience the neighborhood bus:\n\n" +
                  $"• Ride as Passenger ({PassengerFareTl} ₺ İstanbulkart): Enjoy the scenic loop and hop off at any stop.\n" +
                  $"• Drive as İETT Driver (Free): Take the wheel, open doors at stops, and earn +55–85 ₺ per stop!"
                : $"Mahalle otobüsünü nasıl kullanmak istersin?\n\n" +
                  $"• Yolcu Olarak Bin ({PassengerFareTl} ₺ İstanbulkart): Otobüs kendi gider, istediğin durakta inersin.\n" +
                  $"• Otobüsü Kendin Sür (Ücretsiz): Direksiyona geç, duraklardan yolcu topla ve durak başı +55–85 ₺ kazan!";

            _choiceModal.SetActive(true);
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, true);
            }
        }

        private void CloseChoiceModal()
        {
            if (_choiceModal != null) _choiceModal.SetActive(false);
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
        }

        public void BoardBus(BusPlayerMode mode)
        {
            CloseChoiceModal();
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null || _busRoot == null) return;
            if (pm.IsDriving)
            {
                bool enErr = LocalizationService.IsEnglish;
                pm.RaiseStatusMessage(enErr ? "Exit your car first before boarding the bus!" : "Otobüse binmek için önce arabandan in!");
                return;
            }

            if (mode == BusPlayerMode.Passenger)
            {
                SaveManager sm = SaveManager.Instance;
                if (sm != null && !sm.TrySpend(PassengerFareTl))
                {
                    bool enNo = LocalizationService.IsEnglish;
                    pm.RaiseStatusMessage(enNo ? $"İstanbulkart fare is {PassengerFareTl} ₺!" : $"İstanbulkart ücreti {PassengerFareTl} ₺!");
                    return;
                }
                GameFeelAudio.PlayCoinChime(); // İstanbulkart bip!
            }

            // If boarded from a bus stop and the bus is far away, pull the bus smoothly up to that stop!
            if (_pendingStopIdx >= 0 && Vector3.Distance(_busRoot.position, Stops[_pendingStopIdx].RoadStopPos) > 16f)
            {
                SnapBusToStop(_pendingStopIdx);
            }

            CurrentMode = mode;
            _doorsCommandOpen = false;
            pm.FootController.SetMovementEnabled(false);

            if (mode == BusPlayerMode.Driver)
            {
                _driverTargetStopIdx = (_currentAtStopIdx + 1) % Stops.Length;
                _driverStopsServed = 0;
                _driverPassengers = Random.Range(5, 11);
                _driverTotalEarned = 0;
                _busSpeed = 0f;
                SpawnDriverStopBeacon(Stops[_driverTargetStopIdx].RoadStopPos);
                GameFeelAudio.PlayMilestoneFanfare();
                bool en = LocalizationService.IsEnglish;
                pm.RaiseStatusMessage(en
                    ? $"🚌 İETT 131S Driver Shift started! Next stop: {Stops[_driverTargetStopIdx].NameEn}"
                    : $"🚌 131S İETT Şoförlüğü başladı! Sıradaki durak: {Stops[_driverTargetStopIdx].NameTr}");
            }
            else
            {
                _dwellTimer = 1.2f;
                bool en = LocalizationService.IsEnglish;
                pm.RaiseStatusMessage(en
                    ? "🎫 İstanbulkart accepted (-10 ₺)! Relax and enjoy the 131S Sultanbeyli Ring."
                    : "🎫 İstanbulkart okutuldu (-10 ₺)! 131S Sultanbeyli Ring yolculuğu başladı.");
            }

            if (_busHud != null) _busHud.SetActive(true);
            AnalyticsService.LogEvent("bus_board", ("mode", mode == BusPlayerMode.Driver ? "driver" : "passenger"));
            RefreshBusHud();
        }

        private void LeaveBusQuietly(PlayerModeController pm)
        {
            CurrentMode = BusPlayerMode.None;
            _doorsCommandOpen = true;
            _dwellTimer = 2.4f;
            if (_driverStopBeacon != null) { Destroy(_driverStopBeacon); _driverStopBeacon = null; }
            if (_busHud != null) _busHud.SetActive(false);
            if (pm != null && pm.FootController != null && pm.CurrentMode == ControlMode.OnFoot) pm.FootController.SetMovementEnabled(true);
        }

        public void ExitBus()
        {
            if (!IsPlayerOnBus) return;
            PlayerModeController pm = PlayerModeController.Instance;

            BusPlayerMode prevMode = CurrentMode;
            CurrentMode = BusPlayerMode.None;
            _doorsCommandOpen = true;
            _dwellTimer = 2.4f;

            if (_driverStopBeacon != null)
            {
                Destroy(_driverStopBeacon);
                _driverStopBeacon = null;
            }
            if (_busHud != null) _busHud.SetActive(false);

            if (pm != null && pm.FootController != null && _busRoot != null)
            {
                // Safely step off onto the right (+X curb) side of the bus
                Vector3 curbExit = _busRoot.position + _busRoot.right * 2.45f + Vector3.up * 0.25f;
                curbExit.x = Mathf.Clamp(curbExit.x, -360f, 360f);
                curbExit.z = Mathf.Clamp(curbExit.z, -360f, 360f);
                pm.FootController.TeleportTo(curbExit, Quaternion.Euler(0f, _busYaw + 90f, 0f));
                pm.FootController.SetMovementEnabled(true);

                bool en = LocalizationService.IsEnglish;
                if (prevMode == BusPlayerMode.Driver && _driverTotalEarned > 0)
                {
                    pm.RaiseStatusMessage(en
                        ? $"🚌 İETT shift ended — {_driverStopsServed} stops served, total +{_driverTotalEarned} ₺ earned!"
                        : $"🚌 İETT şoförlüğü bitti — {_driverStopsServed} durak tamamlandı, toplam +{_driverTotalEarned} ₺ kazandın!");
                }
                else
                {
                    pm.RaiseStatusMessage(en ? "Stepped off the 131S İETT Bus." : "131S İETT Otobüsünden indin.");
                }
            }

            // Re-sync autonomous route to nearest loop waypoint so the bus resumes cruising seamlessly
            _routeIdx = FindNextRouteWaypoint(_busRoot.position);
        }

        private void SnapBusToStop(int stopIdx)
        {
            int wp = 0;
            for (int i = 0; i < WaypointToStopIndex.Length; i++)
            {
                if (WaypointToStopIndex[i] == stopIdx) { wp = i; break; }
            }
            Vector3 pos = RouteLoop[wp];
            Vector3 nextPos = RouteLoop[(wp + 1) % RouteLoop.Length];
            Vector3 dir = nextPos - pos;
            dir.y = 0f;
            _busYaw = dir.sqrMagnitude > 0.1f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : 0f;
            _busRoot.position = pos;
            _busRoot.rotation = Quaternion.Euler(0f, _busYaw, 0f);
            _routeIdx = (wp + 1) % RouteLoop.Length;
            _currentAtStopIdx = stopIdx;
            _dwellTimer = 1.5f;
        }

        private static int FindNextRouteWaypoint(Vector3 pos)
        {
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < RouteLoop.Length; i++)
            {
                float sq = (RouteLoop[i] - pos).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = i; }
            }
            return (best + 1) % RouteLoop.Length;
        }

        private void SpawnDriverStopBeacon(Vector3 pos)
        {
            if (_driverStopBeacon != null) Destroy(_driverStopBeacon);
            Material beaconMat = MakeMat(new Color(0.98f, 0.78f, 0.14f), 0.3f, 0f, new Color(0.98f, 0.76f, 0.10f) * 1.9f);
            _driverStopBeacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _driverStopBeacon.name = "IETT_DriverStopBeacon";
            _driverStopBeacon.transform.SetParent(transform, false);
            _driverStopBeacon.transform.position = pos + Vector3.up * 0.12f;
            _driverStopBeacon.transform.localScale = new Vector3(6.2f, 0.16f, 6.2f);
            Destroy(_driverStopBeacon.GetComponent<Collider>());
            _driverStopBeacon.GetComponent<Renderer>().sharedMaterial = beaconMat;
        }

        private void Update()
        {
            if (_busRoot == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (CurrentMode == BusPlayerMode.Driver)
            {
                UpdatePlayerDriver(dt);
            }
            else
            {
                UpdateAutonomousCruise(dt);
            }

            // Animate sliding doors & wheel spin
            float doorTarget = _doorsCommandOpen ? 1f : 0f;
            _doorOpen01 = Mathf.MoveTowards(_doorOpen01, doorTarget, dt * 2.4f);
            if (_frontDoorLeaf != null) _frontDoorLeaf.localPosition = new Vector3(1.29f + _doorOpen01 * 0.10f, 1.62f, 3.65f + _doorOpen01 * 0.85f);
            if (_midDoorLeaf != null) _midDoorLeaf.localPosition = new Vector3(1.29f + _doorOpen01 * 0.10f, 1.62f, -0.35f + _doorOpen01 * 0.90f);

            float wheelSpinDeg = (_busSpeed * dt / 0.51f) * Mathf.Rad2Deg;
            for (int i = 0; i < _wheels.Count; i++)
            {
                if (_wheels[i] != null) _wheels[i].Rotate(wheelSpinDeg, 0f, 0f, Space.Self);
            }

            // Update brake light glow
            if (_brakeLightMat != null)
            {
                bool braking = Mathf.Abs(_busSpeed) < 1.2f || _doorsCommandOpen;
                _brakeLightMat.SetColor("_EmissionColor", new Color(0.95f, 0.10f, 0.10f) * (braking ? 2.4f : 0.65f));
            }

            // Keep player riding cleanly inside bus cabin when Passenger or Driver
            if (IsPlayerOnBus)
            {
                PlayerModeController pm = PlayerModeController.Instance;
                if (pm != null && pm.FootController != null)
                {
                    Vector3 seatLocal = CurrentMode == BusPlayerMode.Driver
                        ? new Vector3(-0.72f, 1.15f, 3.85f)
                        : new Vector3(0.45f, 1.15f, 0.8f);
                    Vector3 worldSeat = _busRoot.TransformPoint(seatLocal);
                    // Another system moved the player away (fast travel, parkour, race start, respawn...): the ride is
                    // over. Without this the bus yanked the player back every frame with movement still disabled.
                    if ((pm.FootController.transform.position - worldSeat).sqrMagnitude > 12f * 12f || pm.CurrentMode != ControlMode.OnFoot)
                    {
                        LeaveBusQuietly(pm);
                        return;
                    }
                    pm.FootController.TeleportTo(worldSeat, Quaternion.Euler(0f, _busYaw, 0f));

                    if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !pm.IsModalLocked)
                    {
                        ExitBus();
                        return;
                    }
                }
                RefreshBusHud();
            }
        }

        private void UpdateAutonomousCruise(float dt)
        {
            if (_dwellTimer > 0f)
            {
                _dwellTimer -= dt;
                _busSpeed = Mathf.Lerp(_busSpeed, 0f, 1f - Mathf.Exp(-6f * dt));
                _doorsCommandOpen = _dwellTimer > 0.7f;
                return;
            }

            _doorsCommandOpen = false;
            Vector3 target = RouteLoop[_routeIdx];
            Vector3 toTarget = target - _busRoot.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist < 2.2f)
            {
                int stopIdx = WaypointToStopIndex[_routeIdx];
                if (stopIdx >= 0)
                {
                    _currentAtStopIdx = stopIdx;
                    _dwellTimer = StopDwellSeconds;
                    _doorsCommandOpen = true;

                    if (CurrentMode == BusPlayerMode.Passenger && PlayerModeController.Instance != null)
                    {
                        bool en = LocalizationService.IsEnglish;
                        int nextStop = (stopIdx + 1) % Stops.Length;
                        PlayerModeController.Instance.RaiseStatusMessage(en
                            ? $"🚏 Stop: {Stops[stopIdx].NameEn} · Next: {Stops[nextStop].NameEn}"
                            : $"🚏 Durak: {Stops[stopIdx].NameTr} · Sonraki: {Stops[nextStop].NameTr}");
                    }
                }

                _routeIdx = (_routeIdx + 1) % RouteLoop.Length;
                return;
            }

            // Slow smoothly when approaching a stop or corner
            float desiredSpeed = dist < 14f ? Mathf.Lerp(3.2f, AutoCruiseSpeed, dist / 14f) : AutoCruiseSpeed;

            // Politely yield if the player is standing right in front of the bus on foot!
            PlayerModeController pm = PlayerModeController.Instance;
            if (!IsPlayerOnBus && pm != null)
            {
                Vector3 toPlayer = pm.ActiveWorldPosition - _busRoot.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 64f && Vector3.Dot(toPlayer.normalized, _busRoot.forward) > 0.72f)
                {
                    desiredSpeed = 0f;
                }
            }

            _busSpeed = Mathf.Lerp(_busSpeed, desiredSpeed, 1f - Mathf.Exp(-3.5f * dt));
            float targetYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            _busYaw = Mathf.MoveTowardsAngle(_busYaw, targetYaw, 68f * dt);

            _busRoot.rotation = Quaternion.Euler(0f, _busYaw, 0f);
            Vector3 nextPos = _busRoot.position + _busRoot.forward * (_busSpeed * dt);
            nextPos.y = 0.08f;
            _busRoot.position = nextPos;
        }

        private void UpdatePlayerDriver(float dt)
        {
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.IsModalLocked) return;

            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) move.y = 1f;
                else if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) move.y = -1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) move.x = 1f;
                else if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) move.x = -1f;
                if (Keyboard.current.hKey.wasPressedThisFrame) GameFeelAudio.PlayUiClick();
                if (Keyboard.current.fKey.wasPressedThisFrame) _doorsCommandOpen = !_doorsCommandOpen;
            }

            float maxFwd = _doorsCommandOpen ? 2.5f : 14.8f; // ~53 km/h max city bus speed
            float targetSpd = move.y >= 0f ? move.y * maxFwd : move.y * 6.0f;
            _busSpeed = Mathf.Lerp(_busSpeed, targetSpd, 1f - Mathf.Exp(-2.8f * dt));

            float steerFactor = Mathf.Clamp01(Mathf.Abs(_busSpeed) / 3.5f) * (_busSpeed >= -0.1f ? 1f : -1f);
            _busYaw += move.x * 58f * dt * steerFactor;

            _busRoot.rotation = Quaternion.Euler(0f, _busYaw, -move.x * steerFactor * 2.2f);
            Vector3 step = _busRoot.forward * (_busSpeed * dt);
            Vector3 next = _busRoot.position + step;
            next.x = Mathf.Clamp(next.x, -345f, 345f);
            next.z = Mathf.Clamp(next.z, -345f, 345f);
            next.y = 0.08f;
            _busRoot.position = next;

            // Auto-serve bus stop when pulling into the active stop zone at slow speed
            _driverServeCooldown -= dt;
            if (_driverServeCooldown <= 0f)
            {
                Vector3 stopPos = Stops[_driverTargetStopIdx].RoadStopPos;
                Vector3 d = next - stopPos;
                d.y = 0f;
                if (d.sqrMagnitude <= 42f && Mathf.Abs(_busSpeed) < 3.5f)
                {
                    ServeDriverBusStop();
                }
            }
        }

        private void ServeDriverBusStop()
        {
            _driverServeCooldown = 3.0f;
            _doorsCommandOpen = true;
            _driverStopsServed++;
            int boarded = Random.Range(3, 8);
            int alighted = Mathf.Min(_driverPassengers, Random.Range(2, 6));
            _driverPassengers = Mathf.Clamp(_driverPassengers - alighted + boarded, 2, 34);

            int pay = 55 + boarded * 5;
            _driverTotalEarned += pay;

            SaveManager sm = SaveManager.Instance;
            if (sm != null)
            {
                sm.AddMoney(pay);
                sm.Save();
            }
            NeighborhoodReputation.AddReputation(10);
            GameFeelAudio.PlayCoinChime();

            string servedName = LocalizationService.IsEnglish
                ? Stops[_driverTargetStopIdx].NameEn
                : Stops[_driverTargetStopIdx].NameTr;
            _driverTargetStopIdx = (_driverTargetStopIdx + 1) % Stops.Length;
            string nextName = LocalizationService.IsEnglish
                ? Stops[_driverTargetStopIdx].NameEn
                : Stops[_driverTargetStopIdx].NameTr;

            SpawnDriverStopBeacon(Stops[_driverTargetStopIdx].RoadStopPos);

            if (PlayerModeController.Instance != null)
            {
                bool en = LocalizationService.IsEnglish;
                PlayerModeController.Instance.RaiseStatusMessage(en
                    ? $"🚏 {servedName}: +{boarded} boarded (+{pay} ₺)! Next: {nextName}"
                    : $"🚏 {servedName}: +{boarded} yolcu bindi (+{pay} ₺)! Sıradaki: {nextName}");
            }
        }

        private void BuildBusUi()
        {
            OurWorldUiKit.EnsureInitialized();

            GameObject cGo = new GameObject("OurWorld_IstanbulBusCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 166;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            RectTransform busSafe = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            // 1. Boarding Choice Modal (Ride as Passenger vs Drive as İETT Driver)
            _choiceModal = new GameObject("IETT_ChoiceModal", typeof(RectTransform), typeof(Image));
            _choiceModal.transform.SetParent(cGo.transform, false);
            RectTransform mrt = (RectTransform)_choiceModal.transform;
            mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one;
            mrt.offsetMin = mrt.offsetMax = Vector2.zero;
            _choiceModal.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform modalSafe = OurWorldUiKit.EnsureSafeAreaContainer(_choiceModal.transform);
            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(modalSafe, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(780f, 470f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.AccentGold);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentGold, 150f, 0.16f);

            _choiceTitleText = OurWorldUiKit.CreateText("Title", card.transform, "İETT 131S", 30, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            RectTransform trt = _choiceTitleText.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -26f);
            trt.sizeDelta = new Vector2(720f, 48f);

            _choiceBodyText = OurWorldUiKit.CreateText("Body", card.transform, "", 20, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            RectTransform brt = _choiceBodyText.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -88f);
            brt.sizeDelta = new Vector2(680f, 210f);
            _choiceBodyText.lineSpacing = 1.32f;

            // Action Buttons Row
            GameObject row = new GameObject("BtnRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(card.transform, false);
            RectTransform rrt = (RectTransform)row.transform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0f);
            rrt.pivot = new Vector2(0.5f, 0f);
            rrt.anchoredPosition = new Vector2(0f, 92f);
            rrt.sizeDelta = new Vector2(680f, 58f);
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("Btn_RidePassenger", row.transform, "🎫 Yolcu Bin (10 ₺)", 20,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    BoardBus(BusPlayerMode.Passenger);
                });

            OurWorldUiKit.CreatePillButton("Btn_DriveBus", row.transform, "🚌 Otobüsü Sür (+55 ₺/Durak)", 20,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    BoardBus(BusPlayerMode.Driver);
                });

            Button cancelBtn = OurWorldUiKit.CreatePillButton("Btn_CancelBus", card.transform, "Vazgeç", 18,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    CloseChoiceModal();
                });
            RectTransform xrt = (RectTransform)cancelBtn.transform;
            xrt.anchorMin = xrt.anchorMax = new Vector2(0.5f, 0f);
            xrt.pivot = new Vector2(0.5f, 0f);
            xrt.anchoredPosition = new Vector2(0f, 22f);
            xrt.sizeDelta = new Vector2(240f, 48f);

            _choiceModal.SetActive(false);

            // 2. Active On-Bus Top-Center HUD Bar (positioned cleanly below WaypointIndicator inside SafeArea!)
            _busHud = new GameObject("IETT_ActiveHud", typeof(RectTransform), typeof(Image));
            _busHud.transform.SetParent(busSafe, false);
            RectTransform hrt = (RectTransform)_busHud.transform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -78f);
            hrt.sizeDelta = new Vector2(680f, 70f);
            OurWorldUiKit.ApplyRounded(_busHud.GetComponent<Image>(), OurWorldUiKit.PillSprite, new Color(0.06f, 0.09f, 0.14f, 0.94f));
            OurWorldUiKit.AddHairlineBorder(_busHud.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.AccentGold);

            _busHudText = OurWorldUiKit.CreateText("HudText", _busHud.transform, "", 18, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            _busHudText.rectTransform.anchorMin = Vector2.zero;
            _busHudText.rectTransform.anchorMax = Vector2.one;
            _busHudText.rectTransform.offsetMin = new Vector2(24f, 6f);
            _busHudText.rectTransform.offsetMax = new Vector2(-330f, -6f);

            _busActionBtn = OurWorldUiKit.CreatePillButton("Btn_BusAction", _busHud.transform, "Kapı (F)", 16,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _busActionBtnLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    if (CurrentMode == BusPlayerMode.Driver)
                    {
                        _doorsCommandOpen = !_doorsCommandOpen;
                    }
                    else
                    {
                        ExitBus();
                    }
                });
            RectTransform art = (RectTransform)_busActionBtn.transform;
            art.anchorMin = art.anchorMax = new Vector2(1f, 0.5f);
            art.pivot = new Vector2(1f, 0.5f);
            art.anchoredPosition = new Vector2(-170f, 0f);
            art.sizeDelta = new Vector2(142f, 52f);

            _busExitBtn = OurWorldUiKit.CreatePillButton("Btn_BusExit", _busHud.transform, "Otobüsten İn", 17,
                OurWorldUiKit.AccentCoral, OurWorldUiKit.InkDark, Color.clear, out _busExitBtnLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    ExitBus();
                });
            RectTransform ert = (RectTransform)_busExitBtn.transform;
            ert.anchorMin = ert.anchorMax = new Vector2(1f, 0.5f);
            ert.pivot = new Vector2(1f, 0.5f);
            ert.anchoredPosition = new Vector2(-14f, 0f);
            ert.sizeDelta = new Vector2(146f, 52f);

            _busHud.SetActive(false);
        }

        private void RefreshBusHud()
        {
            if (_busHudText == null) return;
            bool en = LocalizationService.IsEnglish;
            int kmh = Mathf.RoundToInt(Mathf.Abs(_busSpeed) * 3.6f);

            if (CurrentMode == BusPlayerMode.Driver)
            {
                string nextStop = en ? Stops[_driverTargetStopIdx].NameEn : Stops[_driverTargetStopIdx].NameTr;
                _busHudText.text = en
                    ? $"🚌 131S DRIVER · {kmh} km/h · {_driverPassengers} pax · Next: {nextStop}"
                    : $"🚌 131S ŞOFÖR · {kmh} km/s · {_driverPassengers} yolcu · Durak: {nextStop}";
                if (_busActionBtn != null) _busActionBtn.gameObject.SetActive(true);
                if (_busActionBtnLabel != null) _busActionBtnLabel.text = en ? (_doorsCommandOpen ? "Close Door" : "Open Door") : (_doorsCommandOpen ? "Kapı Kapat" : "Kapı Aç");
                if (_busExitBtnLabel != null) _busExitBtnLabel.text = en ? "End Shift" : "İn / Bitir";
            }
            else
            {
                int nextIdx = (_currentAtStopIdx + 1) % Stops.Length;
                string nextStop = en ? Stops[nextIdx].NameEn : Stops[nextIdx].NameTr;
                _busHudText.text = en
                    ? $"🎫 131S İETT BUS · {kmh} km/h · Next Stop: {nextStop}"
                    : $"🎫 131S İETT OTOBÜSÜ · {kmh} km/s · Sonraki: {nextStop}";
                if (_busActionBtn != null) _busActionBtn.gameObject.SetActive(false);
                if (_busExitBtnLabel != null) _busExitBtnLabel.text = en ? "Hop Off" : "İnecek Var!";
            }
        }
    }
}
