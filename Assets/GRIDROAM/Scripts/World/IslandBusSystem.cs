using System.Collections;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.EventSystems;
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
    public sealed class IslandBusSystem : MonoBehaviour
    {
        public TransportShift DriverShift { get; } = new TransportShift();
        private float _stopDue, _nextHudRefresh;
        private int _lastHudSpeed = -1, _lastHudStop = -1, _lastHudPax = -1, _lastHudTime = int.MinValue;
        private bool _lastHudDoors;
        private BusPlayerMode _lastHudMode;
        private void ScheduleStop()
        {
            _stopDue = Time.time + Mathf.Max(12f, Vector3.Distance(_busRoot.position, ActiveDriverStopPosition) / 7f + 8f);
        }

        private int StopIncome(int tickets, float arrived)
        {
            float deviation = Mathf.Abs(arrived - _stopDue);
            int punctuality = deviation <= 12f ? 25 : deviation <= 30f ? 5 : -15;
            DriverShift.AdjustRating(deviation <= 12f ? 0.1f : -0.2f);
            int before = DriverShift.Net;
            DriverShift.SettleLeg(CareerSystem.Bus, 30 + tickets + punctuality, 22f);
            return DriverShift.Net - before;
        }

        public static IslandBusSystem Instance { get; private set; }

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
                NameTr = "Çamtepe Çiftlik Kavşağı",
                NameEn = "Çamtepe Farm Junction",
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
                NameTr = "Kuzey Plaza AVM Durağı",
                NameEn = "Kuzey Plaza Mall Stop",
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
        private Transform _steeringWheel;
        private Transform _validatorTransform;
        private Material _validatorScreenMat;
        private readonly List<Transform> _wheels = new List<Transform>(6);
        private readonly List<ProceduralHumanoid> _busPaxPool = new List<ProceduralHumanoid>(6);
        private bool _boardingInProgress;
        private Renderer _brakeLightsRenderer;
        private Material _brakeLightMat;
        private GameObject _driverStopBeacon;

        private int _routeIdx = 1;
        private float _busYaw = 90f;
        private float _busSpeed;
        private float _busPitchDeg;
        private float _busRollDeg;
        private float _steerSmooth;
        private float _dwellTimer;
        private float _doorOpen01;
        private bool _doorsCommandOpen;
        private int _currentAtStopIdx = 0;

        // Bus Simulator camera, touch controls & procedural diesel/pneumatic audio
        private bool _cockpitCamera;
        private Vector3 _camVel;
        private ThirdPersonCameraRig _camRig;
        private Renderer[] _hiddenPlayerRenderers;
        private GameObject _busDriveControls;
        private bool _touchGas, _touchBrake, _touchLeft, _touchRight;
        private AudioSource _engineAudio;
        private AudioSource _sfxAudio;
        private AudioClip _dieselLoopClip;
        private AudioClip _airHissClip;
        private AudioClip _busHornClip;
        private AudioClip _kartBipClip;
        private static readonly Collider[] BusBumpHits = new Collider[12];
        private static readonly RaycastHit[] BusForwardHits = new RaycastHit[12];
        private float _autoBlockedSeconds;
        private float _autoHornCooldown;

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
            go.AddComponent<IslandBusSystem>();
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
            DriverShift.EndTracking();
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

        private Material MakeGlassMat(Color col, float smooth = 0.94f)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // URP Transparent
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.12f);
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

                // Modern Istanbul Glass Rain Shelter (solid walls, bench & totem so player/cars never clip through!)
                AddPart(stopRoot.transform, "BasePad", PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(4.4f, 0.10f, 1.75f), darkSteel, removeCollider: false);
                AddPart(stopRoot.transform, "PostL", PrimitiveType.Cube, new Vector3(-1.9f, 1.25f, -0.55f), new Vector3(0.12f, 2.4f, 0.12f), darkSteel, removeCollider: false);
                AddPart(stopRoot.transform, "PostR", PrimitiveType.Cube, new Vector3( 1.9f, 1.25f, -0.55f), new Vector3(0.12f, 2.4f, 0.12f), darkSteel, removeCollider: false);
                AddPart(stopRoot.transform, "Roof", PrimitiveType.Cube, new Vector3(0f, 2.48f, -0.05f), new Vector3(4.3f, 0.14f, 1.85f), darkSteel);
                AddPart(stopRoot.transform, "RoofAccentStripe", PrimitiveType.Cube, new Vector3(0f, 2.52f, 0.82f), new Vector3(4.25f, 0.12f, 0.10f), iettYellow);
                AddPart(stopRoot.transform, "BackGlass", PrimitiveType.Cube, new Vector3(0f, 1.32f, -0.60f), new Vector3(3.65f, 1.95f, 0.06f), glass, removeCollider: false);
                AddPart(stopRoot.transform, "BenchSeat", PrimitiveType.Cube, new Vector3(0f, 0.52f, -0.25f), new Vector3(2.8f, 0.10f, 0.45f), wood, removeCollider: false);

                // Iconic Istanbul Blue-White "D" Totem Pole
                AddPart(stopRoot.transform, "TotemPole", PrimitiveType.Cylinder, new Vector3(2.55f, 1.45f, 0.25f), new Vector3(0.11f, 1.45f, 0.11f), darkSteel, removeCollider: false);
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

            // Modern Istanbul İETT Materials (glossy automotive yellow, brushed gunmetal, real semi-transparent glass!)
            Texture2D brushedNrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/metal_brushed_normal");
            Material iettYellow   = MakeMat(new Color(0.97f, 0.74f, 0.05f), 0.88f, 0.24f);
            Material iettYellowDk = MakeMat(new Color(0.84f, 0.62f, 0.04f), 0.76f, 0.20f);
            Material iettTurq     = MakeMat(new Color(0.06f, 0.62f, 0.72f), 0.84f, 0.22f);
            Material seatBlue     = MakeMat(new Color(0.11f, 0.34f, 0.58f), 0.25f, 0.02f);
            Material poleYellow   = MakeMat(new Color(0.98f, 0.80f, 0.08f), 0.72f, 0.45f);
            Material charcoal     = MakeMat(new Color(0.10f, 0.12f, 0.15f), 0.52f, 0.38f);
            Material floorMat     = MakeMat(new Color(0.16f, 0.18f, 0.21f), 0.18f, 0.04f);
            Material roofWhite    = MakeMat(new Color(0.92f, 0.94f, 0.96f), 0.58f, 0.12f);
            Material chromeMat    = MakeMat(new Color(0.84f, 0.87f, 0.90f), 0.92f, 0.92f);
            if (brushedNrm != null && charcoal.HasProperty("_BumpMap"))
            {
                charcoal.SetTexture("_BumpMap", brushedNrm);
                charcoal.EnableKeyword("_NORMALMAP");
            }

            Material sideGlass    = MakeGlassMat(new Color(0.08f, 0.18f, 0.24f, 0.40f), 0.95f);
            Material frontGlass   = MakeGlassMat(new Color(0.10f, 0.20f, 0.28f, 0.24f), 0.96f);
            Material doorGlass    = MakeGlassMat(new Color(0.12f, 0.24f, 0.32f, 0.44f), 0.94f);
            Material ledAmber     = MakeMat(new Color(1.0f, 0.68f, 0.08f), 0.30f, 0f, new Color(1.0f, 0.60f, 0.05f) * 2.5f);
            Material drlWhite     = MakeMat(new Color(0.95f, 0.98f, 1.0f), 0.90f, 0f, new Color(0.95f, 0.98f, 1.0f) * 2.2f);
            Material headlightMat = MakeMat(new Color(1.0f, 0.97f, 0.88f), 0.90f, 0f, new Color(1.0f, 0.94f, 0.80f) * 2.6f);
            Material dashGlow     = MakeMat(new Color(0.16f, 0.84f, 0.78f), 0.40f, 0f, new Color(0.14f, 0.76f, 0.72f) * 1.4f);
            Material cabinWarm    = MakeMat(new Color(1.0f, 0.94f, 0.80f), 0.40f, 0f, new Color(1.0f, 0.90f, 0.72f) * 1.1f);
            Material plateWhite   = MakeMat(new Color(0.96f, 0.97f, 0.99f), 0.42f, 0.05f);
            Material plateBlue    = MakeMat(new Color(0.08f, 0.24f, 0.68f), 0.42f, 0.05f);
            _brakeLightMat        = MakeMat(new Color(0.90f, 0.10f, 0.12f), 0.76f, 0f, new Color(0.96f, 0.10f, 0.10f) * 1.4f);
            Material tireMat      = MakeMat(new Color(0.08f, 0.09f, 0.10f), 0.20f, 0.02f);
            Material rimMat       = MakeMat(new Color(0.80f, 0.84f, 0.88f), 0.88f, 0.88f);

            // 1. LOW-FLOOR CHASSIS, LOWER SKIRTS & SMOOTH ROUNDED CORNER FILLETS
            AddPart(_busRoot, "ChassisFloor", PrimitiveType.Cube, new Vector3(0f, 0.56f, 0f), new Vector3(2.44f, 0.26f, 10.05f), floorMat);
            // Left & Right lower yellow body panels (hollow cabin interior so you see inside!)
            AddPart(_busRoot, "LowerSideL", PrimitiveType.Cube, new Vector3(-1.24f, 1.08f, -0.06f), new Vector3(0.12f, 0.92f, 9.92f), iettYellow);
            AddPart(_busRoot, "LowerSideR_Rear", PrimitiveType.Cube, new Vector3(1.24f, 1.08f, -2.95f), new Vector3(0.12f, 0.92f, 4.10f), iettYellow);
            AddPart(_busRoot, "LowerSideR_Mid", PrimitiveType.Cube, new Vector3(1.24f, 1.08f, 1.68f), new Vector3(0.12f, 0.92f, 2.75f), iettYellow);
            AddPart(_busRoot, "LowerSideR_Front", PrimitiveType.Cube, new Vector3(1.24f, 1.08f, 4.58f), new Vector3(0.12f, 0.92f, 0.70f), iettYellow);
            AddPart(_busRoot, "RearEngineWall", PrimitiveType.Cube, new Vector3(0f, 1.48f, -5.02f), new Vector3(2.44f, 1.78f, 0.18f), iettYellow);
            // Rear engine cooling louvers
            for (int lv = 0; lv < 4; lv++)
            {
                AddPart(_busRoot, $"RearLouver_{lv}", PrimitiveType.Cube, new Vector3(0f, 0.92f + lv * 0.14f, -5.12f), new Vector3(1.62f, 0.045f, 0.04f), charcoal);
            }

            // Rounded vertical corner fillets (eliminates boxy sharp corners!)
            Vector3[] cornerFillets =
            {
                new(-1.22f, 1.82f,  4.92f), new( 1.22f, 1.82f,  4.92f),
                new(-1.22f, 1.82f, -4.98f), new( 1.22f, 1.82f, -4.98f)
            };
            for (int c = 0; c < cornerFillets.Length; c++)
            {
                AddPart(_busRoot, $"CornerFillet_{c}", PrimitiveType.Cylinder, cornerFillets[c], new Vector3(0.22f, 1.18f, 0.22f), c < 2 ? charcoal : iettYellow);
            }

            // Side Skirt Rub Rails, Istanbul Turquoise Belt & Amber Side Marker LEDs
            AddPart(_busRoot, "SideRubRailL", PrimitiveType.Cube, new Vector3(-1.31f, 0.72f, -0.04f), new Vector3(0.04f, 0.10f, 9.85f), charcoal);
            AddPart(_busRoot, "SideRubRailR", PrimitiveType.Cube, new Vector3( 1.31f, 0.72f, -2.95f), new Vector3(0.04f, 0.10f, 4.05f), charcoal);
            AddPart(_busRoot, "TurqBeltL", PrimitiveType.Cube, new Vector3(-1.30f, 1.54f, -0.04f), new Vector3(0.05f, 0.13f, 9.92f), iettTurq);
            AddPart(_busRoot, "TurqBeltR_Rear", PrimitiveType.Cube, new Vector3(1.30f, 1.54f, -2.95f), new Vector3(0.05f, 0.13f, 4.10f), iettTurq);
            AddPart(_busRoot, "TurqBeltR_Mid", PrimitiveType.Cube, new Vector3(1.30f, 1.54f, 1.68f), new Vector3(0.05f, 0.13f, 2.75f), iettTurq);
            for (float mz = -3.8f; mz <= 3.8f; mz += 2.5f)
            {
                AddPart(_busRoot, "SideMarkerL", PrimitiveType.Cube, new Vector3(-1.31f, 0.62f, mz), new Vector3(0.03f, 0.05f, 0.14f), ledAmber);
                AddPart(_busRoot, "SideMarkerR", PrimitiveType.Cube, new Vector3( 1.31f, 0.62f, mz), new Vector3(0.03f, 0.05f, 0.14f), ledAmber);
            }

            // 2. AERODYNAMIC RAKED FRONT MASK, PANORAMIC GLASS & WIPERS
            AddPart(_busRoot, "FrontNoseMask", PrimitiveType.Cube, new Vector3(0f, 1.06f, 4.98f), new Vector3(2.48f, 0.86f, 0.34f), iettYellow, true, new Vector3(-8f, 0f, 0f));
            AddPart(_busRoot, "FrontBumper", PrimitiveType.Cube, new Vector3(0f, 0.56f, 5.14f), new Vector3(2.54f, 0.30f, 0.24f), charcoal);
            AddPart(_busRoot, "FrontGrilleRecess", PrimitiveType.Cube, new Vector3(0f, 0.98f, 5.16f), new Vector3(1.48f, 0.32f, 0.08f), charcoal);
            AddPart(_busRoot, "FrontGrilleChrome1", PrimitiveType.Cube, new Vector3(0f, 1.06f, 5.20f), new Vector3(1.36f, 0.032f, 0.04f), chromeMat);
            AddPart(_busRoot, "FrontGrilleChrome2", PrimitiveType.Cube, new Vector3(0f, 0.94f, 5.20f), new Vector3(1.36f, 0.032f, 0.04f), chromeMat);
            // Real TR "34 İETT 131" Plates front & back
            AddPart(_busRoot, "FrontPlateBg", PrimitiveType.Cube, new Vector3(0f, 0.60f, 5.26f), new Vector3(0.58f, 0.14f, 0.03f), plateWhite);
            AddPart(_busRoot, "FrontPlateTR", PrimitiveType.Cube, new Vector3(-0.26f, 0.60f, 5.27f), new Vector3(0.07f, 0.14f, 0.02f), plateBlue);
            AddBusSignText(_busRoot, "FrontPlateTxt", "34 ADA HATTI 131", new Vector3(0.03f, 0.60f, 5.282f), Quaternion.Euler(0f, 180f, 0f), Color.black, 0.018f);
            AddPart(_busRoot, "RearPlateBg", PrimitiveType.Cube, new Vector3(0f, 0.68f, -5.13f), new Vector3(0.58f, 0.14f, 0.03f), plateWhite);
            AddPart(_busRoot, "RearPlateTR", PrimitiveType.Cube, new Vector3(-0.26f, 0.68f, -5.14f), new Vector3(0.07f, 0.14f, 0.02f), plateBlue);
            AddBusSignText(_busRoot, "RearPlateTxt", "34 ADA HATTI 131", new Vector3(0.03f, 0.68f, -5.152f), Quaternion.identity, Color.black, 0.018f);

            // Panoramic Semi-Transparent Windshield + Twin Wiper Arms
            AddPart(_busRoot, "FrontWindshield", PrimitiveType.Cube, new Vector3(0f, 2.22f, 4.92f), new Vector3(2.38f, 1.32f, 0.04f), frontGlass, true, new Vector3(-9f, 0f, 0f));
            AddPart(_busRoot, "WiperArmL", PrimitiveType.Cube, new Vector3(-0.46f, 1.66f, 5.02f), new Vector3(0.76f, 0.032f, 0.03f), charcoal, true, new Vector3(0f, 0f, 8f));
            AddPart(_busRoot, "WiperArmR", PrimitiveType.Cube, new Vector3( 0.46f, 1.66f, 5.02f), new Vector3(0.76f, 0.032f, 0.03f), charcoal, true, new Vector3(0f, 0f, -8f));

            // Recessed LED Headlights + White DRL Eyebrows + Amber Fog Lamps + Articulated Side Mirrors
            AddPart(_busRoot, "HeadlightHousingL", PrimitiveType.Cube, new Vector3(-0.98f, 0.94f, 5.13f), new Vector3(0.46f, 0.22f, 0.08f), charcoal);
            AddPart(_busRoot, "HeadlightHousingR", PrimitiveType.Cube, new Vector3( 0.98f, 0.94f, 5.13f), new Vector3(0.46f, 0.22f, 0.08f), charcoal);
            AddPart(_busRoot, "HeadlightL", PrimitiveType.Cube, new Vector3(-0.98f, 0.93f, 5.17f), new Vector3(0.38f, 0.14f, 0.04f), headlightMat);
            AddPart(_busRoot, "HeadlightR", PrimitiveType.Cube, new Vector3( 0.98f, 0.93f, 5.17f), new Vector3(0.38f, 0.14f, 0.04f), headlightMat);
            AddPart(_busRoot, "DrlStripL", PrimitiveType.Cube, new Vector3(-0.98f, 1.03f, 5.18f), new Vector3(0.40f, 0.035f, 0.03f), drlWhite);
            AddPart(_busRoot, "DrlStripR", PrimitiveType.Cube, new Vector3( 0.98f, 1.03f, 5.18f), new Vector3(0.40f, 0.035f, 0.03f), drlWhite);
            AddPart(_busRoot, "FogLampL", PrimitiveType.Cube, new Vector3(-0.98f, 0.60f, 5.24f), new Vector3(0.22f, 0.10f, 0.04f), ledAmber);
            AddPart(_busRoot, "FogLampR", PrimitiveType.Cube, new Vector3( 0.98f, 0.60f, 5.24f), new Vector3(0.22f, 0.10f, 0.04f), ledAmber);

            AddPart(_busRoot, "MirrorArmL", PrimitiveType.Cube, new Vector3(-1.38f, 2.40f, 4.94f), new Vector3(0.30f, 0.045f, 0.045f), charcoal);
            AddPart(_busRoot, "MirrorArmR", PrimitiveType.Cube, new Vector3( 1.38f, 2.40f, 4.94f), new Vector3(0.30f, 0.045f, 0.045f), charcoal);
            AddPart(_busRoot, "MirrorL", PrimitiveType.Cube, new Vector3(-1.52f, 2.16f, 4.98f), new Vector3(0.14f, 0.48f, 0.12f), charcoal);
            AddPart(_busRoot, "MirrorR", PrimitiveType.Cube, new Vector3( 1.52f, 2.16f, 4.98f), new Vector3(0.14f, 0.48f, 0.12f), charcoal);

            // 3. PANORAMIC SEMI-TRANSPARENT SIDE & REAR WINDOWS + SLIM PILLARS
            AddPart(_busRoot, "SideWindowL", PrimitiveType.Cube, new Vector3(-1.26f, 2.22f, -0.08f), new Vector3(0.04f, 1.20f, 9.72f), sideGlass);
            AddPart(_busRoot, "SideWindowR_Rear", PrimitiveType.Cube, new Vector3(1.26f, 2.22f, -2.95f), new Vector3(0.04f, 1.20f, 4.00f), sideGlass);
            AddPart(_busRoot, "SideWindowR_Mid", PrimitiveType.Cube, new Vector3(1.26f, 2.22f, 1.68f), new Vector3(0.04f, 1.20f, 2.70f), sideGlass);
            AddPart(_busRoot, "RearWindow", PrimitiveType.Cube, new Vector3(0f, 2.46f, -5.06f), new Vector3(2.26f, 0.64f, 0.04f), sideGlass);
            for (float pz = -4.3f; pz <= 4.3f; pz += 1.72f)
            {
                AddPart(_busRoot, "PillarL", PrimitiveType.Cube, new Vector3(-1.27f, 2.22f, pz), new Vector3(0.07f, 1.24f, 0.10f), charcoal);
                AddPart(_busRoot, "PillarR", PrimitiveType.Cube, new Vector3( 1.27f, 2.22f, pz), new Vector3(0.07f, 1.24f, 0.10f), charcoal);
            }

            // 4. REAL VISIBLE INTERIOR CABIN (14 BLUE İETT SEATS, YELLOW GRAB POLES, LED CEILING, DRIVER COCKPIT!)
            AddPart(_busRoot, "CabinCeilingStrip", PrimitiveType.Cube, new Vector3(0f, 2.90f, -0.20f), new Vector3(0.55f, 0.06f, 8.60f), cabinWarm);
            // Yellow overhead grab rails running length of cabin
            AddPart(_busRoot, "GrabRailL", PrimitiveType.Cylinder, new Vector3(-0.48f, 2.66f, -0.2f), new Vector3(0.04f, 4.1f, 0.04f), poleYellow, true, new Vector3(90f, 0f, 0f));
            AddPart(_busRoot, "GrabRailR", PrimitiveType.Cylinder, new Vector3( 0.48f, 2.66f, -0.2f), new Vector3(0.04f, 4.1f, 0.04f), poleYellow, true, new Vector3(90f, 0f, 0f));
            for (float gz = -3.4f; gz <= 2.8f; gz += 2.05f)
            {
                AddPart(_busRoot, "StanchionL", PrimitiveType.Cylinder, new Vector3(-0.48f, 1.74f, gz), new Vector3(0.04f, 0.96f, 0.04f), poleYellow);
                AddPart(_busRoot, "StanchionR", PrimitiveType.Cylinder, new Vector3( 0.48f, 1.74f, gz), new Vector3(0.04f, 0.96f, 0.04f), poleYellow);
            }
            // 14 Iconic Blue İETT Passenger Seats (7 left, 7 right)
            float[] seatZs = { -4.1f, -3.1f, -2.1f, -1.1f, 0.7f, 1.7f, 2.7f };
            for (int s = 0; s < seatZs.Length; s++)
            {
                float sz = seatZs[s];
                // Left seat pair
                AddPart(_busRoot, $"SeatL_Base_{s}", PrimitiveType.Cube, new Vector3(-0.82f, 1.06f, sz), new Vector3(0.58f, 0.10f, 0.48f), seatBlue);
                AddPart(_busRoot, $"SeatL_Back_{s}", PrimitiveType.Cube, new Vector3(-0.82f, 1.42f, sz - 0.21f), new Vector3(0.58f, 0.66f, 0.09f), seatBlue);
                // Right seat pair (skip middle door cutout)
                if (sz < -1.2f || sz > 0.5f)
                {
                    AddPart(_busRoot, $"SeatR_Base_{s}", PrimitiveType.Cube, new Vector3(0.82f, 1.06f, sz), new Vector3(0.58f, 0.10f, 0.48f), seatBlue);
                    AddPart(_busRoot, $"SeatR_Back_{s}", PrimitiveType.Cube, new Vector3(0.82f, 1.42f, sz - 0.21f), new Vector3(0.58f, 0.66f, 0.09f), seatBlue);
                }
            }

            // Driver Cabin: Seat, Wrap-around Dashboard, Glowing Digital Cluster, İstanbulkart Validator & Rotating Wheel
            AddPart(_busRoot, "DriverSeatBase", PrimitiveType.Cube, new Vector3(-0.72f, 1.12f, 3.62f), new Vector3(0.54f, 0.12f, 0.50f), charcoal);
            AddPart(_busRoot, "DriverSeatBack", PrimitiveType.Cube, new Vector3(-0.72f, 1.56f, 3.38f), new Vector3(0.52f, 0.78f, 0.10f), charcoal);
            AddPart(_busRoot, "CockpitDashboard", PrimitiveType.Cube, new Vector3(-0.36f, 1.52f, 4.46f), new Vector3(1.56f, 0.34f, 0.58f), charcoal);
            AddPart(_busRoot, "GaugeClusterGlow", PrimitiveType.Cube, new Vector3(-0.72f, 1.66f, 4.42f), new Vector3(0.46f, 0.14f, 0.04f), dashGlow, true, new Vector3(-28f, 0f, 0f));
            // Iconic Blue/Yellow İstanbulkart Validator right by the front entry door!
            AddPart(_busRoot, "Kuzeyyaka IslandkartPole", PrimitiveType.Cylinder, new Vector3(0.66f, 1.22f, 3.68f), new Vector3(0.05f, 0.56f, 0.05f), poleYellow);
            GameObject readerObj = AddPart(_busRoot, "Kuzeyyaka IslandkartReader", PrimitiveType.Cube, new Vector3(0.66f, 1.62f, 3.68f), new Vector3(0.18f, 0.24f, 0.14f), iettTurq);
            _validatorTransform = readerObj.transform;
            _validatorScreenMat = MakeMat(new Color(0.16f, 0.84f, 0.78f), 0.40f, 0f, new Color(0.14f, 0.76f, 0.72f) * 1.4f);
            AddPart(_busRoot, "Kuzeyyaka IslandkartScreen", PrimitiveType.Cube, new Vector3(0.75f, 1.66f, 3.68f), new Vector3(0.02f, 0.10f, 0.10f), _validatorScreenMat);

            GameObject wheelPivot = new GameObject("BusSteeringWheel");
            wheelPivot.transform.SetParent(_busRoot, false);
            wheelPivot.transform.localPosition = new Vector3(-0.72f, 1.72f, 4.18f);
            wheelPivot.transform.localRotation = Quaternion.Euler(42f, 0f, 0f);
            AddPart(wheelPivot.transform, "WheelRim", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.46f, 0.035f, 0.46f), tireMat);
            AddPart(wheelPivot.transform, "WheelHub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.16f, 0.05f, 0.16f), charcoal);
            AddPart(wheelPivot.transform, "WheelSpoke", PrimitiveType.Cube, Vector3.zero, new Vector3(0.44f, 0.04f, 0.06f), chromeMat);
            _steeringWheel = wheelPivot.transform;

            // 5. STREAMLINED BEVELED ROOF CROWN, ROUNDED SHOULDERS & MODERN ROOFTOP AC PODS
            AddPart(_busRoot, "UpperCrownYellow", PrimitiveType.Cube, new Vector3(0f, 2.94f, -0.06f), new Vector3(2.48f, 0.28f, 9.96f), iettYellow);
            AddPart(_busRoot, "RoofShoulderL", PrimitiveType.Cylinder, new Vector3(-1.18f, 3.04f, -0.06f), new Vector3(0.22f, 4.95f, 0.22f), iettYellowDk, true, new Vector3(90f, 0f, 0f));
            AddPart(_busRoot, "RoofShoulderR", PrimitiveType.Cylinder, new Vector3( 1.18f, 3.04f, -0.06f), new Vector3(0.22f, 4.95f, 0.22f), iettYellowDk, true, new Vector3(90f, 0f, 0f));
            AddPart(_busRoot, "RoofDeck", PrimitiveType.Cube, new Vector3(0f, 3.12f, -0.08f), new Vector3(2.26f, 0.14f, 9.65f), roofWhite);
            AddPart(_busRoot, "RoofAC_Front", PrimitiveType.Cube, new Vector3(0f, 3.28f, 1.75f), new Vector3(1.56f, 0.22f, 2.35f), roofWhite);
            AddPart(_busRoot, "RoofAC_FrontVent", PrimitiveType.Cube, new Vector3(0f, 3.30f, 1.75f), new Vector3(1.62f, 0.10f, 1.72f), charcoal);
            AddPart(_busRoot, "RoofAC_Rear", PrimitiveType.Cube, new Vector3(0f, 3.28f, -2.15f), new Vector3(1.56f, 0.22f, 2.35f), roofWhite);
            AddPart(_busRoot, "RoofAC_RearVent", PrimitiveType.Cube, new Vector3(0f, 3.30f, -2.15f), new Vector3(1.62f, 0.10f, 1.72f), charcoal);

            // Glowing Amber LED Matrix Route Signs ("131S SULTANBEYLİ") + Crisp Side "İETT · 131S" Branding
            // Backing box sits directly behind the LED text so backwards text never bleeds into the 1st-person driver cockpit!
            AddPart(_busRoot, "FrontLedMatrixBg", PrimitiveType.Cube, new Vector3(0f, 2.90f, 4.972f), new Vector3(2.10f, 0.34f, 0.036f), charcoal);
            AddBusSignText(_busRoot, "FrontLedText", "K10  KUZEYYAKA", new Vector3(0f, 2.90f, 4.996f), Quaternion.Euler(0f, 180f, 0f), new Color(1.0f, 0.72f, 0.10f), 0.042f);
            AddPart(_busRoot, "RearLedMatrixBg", PrimitiveType.Cube, new Vector3(0f, 2.90f, -5.08f), new Vector3(0.96f, 0.26f, 0.06f), charcoal);
            AddBusSignText(_busRoot, "RearLedText", "K10", new Vector3(0f, 2.90f, -5.125f), Quaternion.identity, new Color(1.0f, 0.72f, 0.10f), 0.048f);
            AddBusSignText(_busRoot, "SideBrandL", "ADA HATTI  ·  K10", new Vector3(-1.31f, 1.12f, 0.35f), Quaternion.Euler(0f, 90f, 0f), new Color(0.08f, 0.10f, 0.14f), 0.065f);
            AddBusSignText(_busRoot, "SideBrandR", "ADA HATTI  ·  K10", new Vector3( 1.31f, 1.12f, 1.65f), Quaternion.Euler(0f, -90f, 0f), new Color(0.08f, 0.10f, 0.14f), 0.065f);

            // Split Vertical Modern LED Tail Light Clusters (Left + Right Brake, Amber Turn, White Reverse)
            GameObject tailL = AddPart(_busRoot, "TailLightL", PrimitiveType.Cube, new Vector3(-1.02f, 1.18f, -5.11f), new Vector3(0.24f, 0.52f, 0.07f), _brakeLightMat);
            AddPart(_busRoot, "TailLightR", PrimitiveType.Cube, new Vector3( 1.02f, 1.18f, -5.11f), new Vector3(0.24f, 0.52f, 0.07f), _brakeLightMat);
            AddPart(_busRoot, "RearTurnL", PrimitiveType.Cube, new Vector3(-1.02f, 1.50f, -5.11f), new Vector3(0.24f, 0.12f, 0.07f), ledAmber);
            AddPart(_busRoot, "RearTurnR", PrimitiveType.Cube, new Vector3( 1.02f, 1.50f, -5.11f), new Vector3(0.24f, 0.12f, 0.07f), ledAmber);
            AddPart(_busRoot, "RearBumper", PrimitiveType.Cube, new Vector3(0f, 0.56f, -5.12f), new Vector3(2.50f, 0.28f, 0.18f), charcoal);
            _brakeLightsRenderer = tailL.GetComponent<Renderer>();

            // Sliding Double Passenger Doors on the Curb (+X) Side with Black Rubber Frames
            _frontDoorLeaf = AddPart(_busRoot, "FrontDoorLeaf", PrimitiveType.Cube, new Vector3(1.27f, 1.66f, 3.62f), new Vector3(0.07f, 2.18f, 1.14f), doorGlass).transform;
            _midDoorLeaf   = AddPart(_busRoot, "MidDoorLeaf", PrimitiveType.Cube, new Vector3(1.27f, 1.66f, -0.35f), new Vector3(0.07f, 2.18f, 1.28f), doorGlass).transform;

            // Recessed Dark Wheel Wells & Fender Arches
            Vector3[] archPos = { new(-1.26f, 0.66f, 3.15f), new(1.26f, 0.66f, 3.15f), new(-1.26f, 0.66f, -2.75f), new(1.26f, 0.66f, -2.75f) };
            for (int a = 0; a < archPos.Length; a++)
            {
                AddPart(_busRoot, $"WheelArch_{a}", PrimitiveType.Cube, archPos[a], new Vector3(0.16f, 0.66f, 1.32f), charcoal);
            }

            SetupBusAudio(bus);

            // 6. DEEP-DISH HEAVY CITY BUS WHEELS (Tire + Chrome Rim + Center Axle Hub)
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
                AddPart(wPivot.transform, "Tire", PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.04f, 0.25f, 1.04f), tireMat, true, new Vector3(0f, 0f, 90f));
                AddPart(wPivot.transform, "Rim", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.60f, 0.27f, 0.60f), rimMat, true, new Vector3(0f, 0f, 90f));
                AddPart(wPivot.transform, "AxleHub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.24f, 0.30f, 0.24f), charcoal, true, new Vector3(0f, 0f, 90f));
                _wheels.Add(wPivot.transform);
            }

            // Solid BoxCollider + Kinematic Rigidbody (prevents cars/bikes from tunneling through the moving bus!)
            BoxCollider hullCol = bus.AddComponent<BoxCollider>();
            hullCol.center = new Vector3(0f, 1.6f, 0f);
            hullCol.size = new Vector3(2.55f, 2.9f, 10.1f);
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(bus);

            SphereCollider boardCol = bus.AddComponent<SphereCollider>();
            boardCol.isTrigger = true;
            boardCol.center = new Vector3(0f, 1.2f, 1.2f);
            boardCol.radius = 4.6f;

            InteractableTrigger trig = bus.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, "iett_bus_131s", "ADA HATTI K10 Otobüsü", 5.0f);
            trig.SetCustomPrompt("131S İETT Otobüsüne Bin / Sür", "Board / Drive 131S İETT City Bus");
        }

        private static void AddBusSignText(Transform parent, string name, string text, Vector3 localPos, Quaternion localRot, Color col, float charSize)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 36;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = col;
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
                : (en ? "K10 · Kuzeyyaka Ring" : "K10 · Kuzeyyaka Ring Hattı");

            _choiceTitleText.text = en ? $"ADA HATTI K10 · {stopName}" : $"ADA HATTI K10 · {stopName}";
            _choiceBodyText.text = en
                ? $"Choose how you want to experience the neighborhood bus:\n\n" +
                  $"• Ride as Passenger ({PassengerFareTl} ₺ İstanbulkart): Enjoy the scenic loop and hop off at any stop.\n" +
                  $"• Drive as ADA HATTI Driver (Free): Take the wheel, open doors at stops, and earn +55–85 ₺ per stop!"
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
            if (IsPlayerOnBus || _boardingInProgress) return;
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
                    pm.RaiseStatusMessage(enNo ? $"Kuzeyyaka Adasıkart fare is {PassengerFareTl} ₺!" : $"Kuzeyyaka Adasıkart ücreti {PassengerFareTl} ₺!");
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
            _touchGas = _touchBrake = _touchLeft = _touchRight = false;
            // Default to authentic 1st-Person İETT Driver Cockpit when driving so you see the wheel, road & boarding passengers!
            _cockpitCamera = (mode == BusPlayerMode.Driver);
            pm.FootController.SetMovementEnabled(false);

            // Immediately place player inside bus seat BEFORE first Update so safety check never ejects on frame 1!
            Vector3 initSeatLocal = mode == BusPlayerMode.Driver
                ? new Vector3(-0.72f, 1.05f, 3.85f)
                : new Vector3(0.45f, 1.05f, 0.8f);
            pm.FootController.TeleportTo(_busRoot.TransformPoint(initSeatLocal), Quaternion.Euler(0f, _busYaw, 0f));
            SetPlayerVisualsHidden(pm, true);
            SetBusCameraActive(true);

            if (_engineAudio != null && !_engineAudio.isPlaying)
            {
                _engineAudio.Play();
            }

            if (mode == BusPlayerMode.Driver)
            {
                _driverTargetStopIdx = (_currentAtStopIdx + 1) % Stops.Length;
                _driverStopsServed = 0;
                _driverPassengers = Random.Range(5, 11);
                _driverTotalEarned = 0;
                DriverShift.Begin(_busRoot.position);
                ScheduleStop();
                _busSpeed = 0f;
                SpawnDriverStopBeacon(Stops[_driverTargetStopIdx].RoadStopPos);
                GameFeelAudio.PlayMilestoneFanfare();
                PlayAirHiss();
                bool en = LocalizationService.IsEnglish;
                pm.RaiseStatusMessage(en
                    ? $"🚌 İETT 131S Driver Shift! Use Gas/Brake/Steer — Next stop: {Stops[_driverTargetStopIdx].NameEn}"
                    : $"🚌 131S İETT Şoförlüğü! Gaz/Fren/Direksiyon ile sür — Sıradaki: {Stops[_driverTargetStopIdx].NameTr}");
            }
            else
            {
                _dwellTimer = 1.2f;
                bool en = LocalizationService.IsEnglish;
                pm.RaiseStatusMessage(en
                    ? "🎫 Kuzeyyaka Adasıkart accepted (-10 ₺)! Relax and enjoy the K10 Kuzeyyaka Ring."
                    : "🎫 Kuzeyyaka Adasıkart okutuldu (-10 ₺)! K10 Kuzeyyaka Ring yolculuğu başladı.");
            }

            if (_busHud != null) _busHud.SetActive(true);
            if (_busDriveControls != null) _busDriveControls.SetActive(mode == BusPlayerMode.Driver);
            AnalyticsService.LogEvent("bus_board", ("mode", mode == BusPlayerMode.Driver ? "driver" : "passenger"));
            RefreshBusHud();
        }

        private void LeaveBusQuietly(PlayerModeController pm)
        {
            if (DriverShift.Active) pm?.RaiseStatusMessage(DriverShift.Finish(CareerSystem.Bus, 22f));
            CurrentMode = BusPlayerMode.None;
            _touchGas = _touchBrake = _touchLeft = _touchRight = false;
            _doorsCommandOpen = true;
            _dwellTimer = 2.4f;
            if (_driverStopBeacon != null) { Destroy(_driverStopBeacon); _driverStopBeacon = null; }
            if (_busHud != null) _busHud.SetActive(false);
            if (_busDriveControls != null) _busDriveControls.SetActive(false);
            if (_engineAudio != null && _engineAudio.isPlaying) _engineAudio.Stop();
            SetPlayerVisualsHidden(pm, false);
            SetBusCameraActive(false);
            if (pm != null && pm.FootController != null && pm.CurrentMode == ControlMode.OnFoot) pm.FootController.SetMovementEnabled(true);
        }

        public void ExitBus()
        {
            if (!IsPlayerOnBus) return;
            PlayerModeController pm = PlayerModeController.Instance;

            BusPlayerMode prevMode = CurrentMode;
            string summary = DriverShift.Active ? DriverShift.Finish(CareerSystem.Bus, 22f) : "";
            CurrentMode = BusPlayerMode.None;
            _touchGas = _touchBrake = _touchLeft = _touchRight = false;
            _doorsCommandOpen = true;
            _dwellTimer = 2.4f;
            PlayAirHiss();

            if (_driverStopBeacon != null)
            {
                Destroy(_driverStopBeacon);
                _driverStopBeacon = null;
            }
            if (_busHud != null) _busHud.SetActive(false);
            if (_busDriveControls != null) _busDriveControls.SetActive(false);
            if (_engineAudio != null && _engineAudio.isPlaying) _engineAudio.Stop();
            SetPlayerVisualsHidden(pm, false);
            SetBusCameraActive(false);

            if (pm != null && pm.FootController != null && _busRoot != null)
            {
                // Safely step off onto the right (+X curb) side of the bus
                Vector3 curbExit = _busRoot.position + _busRoot.right * 2.45f + Vector3.up * 0.25f;
                curbExit.x = Mathf.Clamp(curbExit.x, -360f, 360f);
                curbExit.z = Mathf.Clamp(curbExit.z, -360f, 360f);
                pm.FootController.TeleportTo(curbExit, Quaternion.Euler(0f, _busYaw + 90f, 0f));
                pm.FootController.SetMovementEnabled(true);

                bool en = LocalizationService.IsEnglish;
                if (prevMode == BusPlayerMode.Driver)
                {
                    pm.RaiseStatusMessage(summary);
                }
                else
                {
                    pm.RaiseStatusMessage(en ? "Stepped off the K10 ADA HATTI Bus." : "K10 ADA HATTI Otobüsünden indin.");
                }
            }

            // Re-sync autonomous route to nearest loop waypoint so the bus resumes cruising seamlessly
            _routeIdx = FindNextRouteWaypoint(_busRoot.position);
        }

        private void SetPlayerVisualsHidden(PlayerModeController pm, bool hide)
        {
            if (hide)
            {
                if (pm == null || pm.FootController == null) return;
                Renderer[] all = pm.FootController.GetComponentsInChildren<Renderer>(true);
                List<Renderer> activeOnly = new List<Renderer>(all.Length);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].enabled)
                    {
                        all[i].enabled = false;
                        activeOnly.Add(all[i]);
                    }
                }
                _hiddenPlayerRenderers = activeOnly.ToArray();
            }
            else
            {
                if (_hiddenPlayerRenderers != null)
                {
                    for (int i = 0; i < _hiddenPlayerRenderers.Length; i++)
                    {
                        if (_hiddenPlayerRenderers[i] != null) _hiddenPlayerRenderers[i].enabled = true;
                    }
                    _hiddenPlayerRenderers = null;
                }
            }
        }

        private void SetBusCameraActive(bool active)
        {
            if (_camRig == null) _camRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_camRig == null) return;
            _camRig.ExternalCameraControl = active;
            _camVel = Vector3.zero;
            if (!active)
            {
                _camRig.SnapBehindTargetImmediate();
            }
        }

        private void LateUpdate()
        {
            if (!IsPlayerOnBus || _busRoot == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            float dt = Time.deltaTime;
            if (_cockpitCamera)
            {
                // Authentic 1st-Person İETT Driver Cockpit POV right behind the steering wheel!
                // Slight right framing also lets you see the front door & İstanbulkart validator when passengers board!
                Vector3 eye = _busRoot.TransformPoint(new Vector3(-0.68f, 2.24f, 3.62f));
                Vector3 lookAt = _busRoot.TransformPoint(new Vector3(-0.32f, 1.96f, 15.5f));
                cam.transform.position = eye;
                cam.transform.rotation = Quaternion.LookRotation((lookAt - eye).normalized, Vector3.up);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 72f, dt * 8f);
            }
            else
            {
                // Cinematic Heavy Bus Chase Camera behind & above the 10.5m İETT bus
                Vector3 desiredPos = _busRoot.position - _busRoot.forward * 13.4f + Vector3.up * 5.2f;
                Vector3 lookTarget = _busRoot.position + _busRoot.forward * 4.8f + Vector3.up * 1.9f;
                if (_camVel.sqrMagnitude < 0.0001f && (cam.transform.position - desiredPos).sqrMagnitude > 400f)
                {
                    cam.transform.position = desiredPos;
                }
                else
                {
                    cam.transform.position = Vector3.SmoothDamp(cam.transform.position, desiredPos, ref _camVel, 0.14f, 65f, dt);
                }
                Quaternion wantRot = Quaternion.LookRotation((lookTarget - cam.transform.position).normalized, Vector3.up);
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, wantRot, 1f - Mathf.Exp(-10f * dt));
                float targetFov = Mathf.Lerp(60f, 67f, Mathf.Clamp01(Mathf.Abs(_busSpeed) / 15f));
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, dt * 6f);
            }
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
                DriverShift.Sample(_busRoot.position, Mathf.Abs(_busSpeed) * 3.6f, dt);
            }
            else
            {
                UpdateAutonomousCruise(dt);
            }

            // Skip wheel & door Transform/material updates when player is > 165m away on Android
            if (!IsPlayerOnBus && Application.platform == RuntimePlatform.Android && PlayerModeController.Instance != null)
            {
                Vector3 dBus = PlayerModeController.Instance.ActiveWorldPosition - _busRoot.position;
                if (dBus.x * dBus.x + dBus.z * dBus.z > 165f * 165f)
                {
                    return;
                }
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

            // Full physical forward obstacle radar: detect player car (parked or driven!), traffic cars, bikes, pedestrians & buildings!
            bool obstacleAhead = HasAutonomousForwardObstacle(out bool immediateBlock, out bool blockedByVehicle);
            if (_autoHornCooldown > 0f) _autoHornCooldown -= dt;

            if (immediateBlock)
            {
                _busSpeed = 0f;
                desiredSpeed = 0f;
            }
            else if (obstacleAhead)
            {
                desiredSpeed = 0f;
            }

            if ((obstacleAhead || immediateBlock) && blockedByVehicle)
            {
                _autoBlockedSeconds += dt;
                if (_autoBlockedSeconds >= 1.85f && _autoHornCooldown <= 0f)
                {
                    _autoHornCooldown = 5.5f;
                    _autoBlockedSeconds = 0.4f;
                    if (Camera.main != null && Vector3.Distance(_busRoot.position, Camera.main.transform.position) < 35f)
                    {
                        PlayBusHorn();
                    }
                }
            }
            else
            {
                _autoBlockedSeconds = Mathf.Max(0f, _autoBlockedSeconds - dt * 2f);
            }

            // Strong air-brakes when obstacle ahead so the 10.2m bus stops BEFORE touching any car!
            float speedRate = (obstacleAhead || immediateBlock) ? 22f : 4.2f;
            _busSpeed = Mathf.MoveTowards(_busSpeed, desiredSpeed, speedRate * dt);
            float targetYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            if (!immediateBlock)
            {
                _busYaw = Mathf.MoveTowardsAngle(_busYaw, targetYaw, 68f * dt);
            }

            _busRoot.rotation = Quaternion.Euler(0f, _busYaw, 0f);
            if (_busSpeed > 0.02f)
            {
                Vector3 nextPos = _busRoot.position + _busRoot.forward * (_busSpeed * dt);
                nextPos.y = 0.08f;
                if (IsBusPathBlocked(nextPos, movingForward: true))
                {
                    _busSpeed = 0f;
                }
                else
                {
                    _busRoot.position = nextPos;
                }
            }
        }

        private bool HasAutonomousForwardObstacle(out bool immediateBumperBlock, out bool blockedByVehicle)
        {
            immediateBumperBlock = false;
            blockedByVehicle = false;
            if (_busRoot == null) return false;

            Vector3 fwd = _busRoot.forward;
            Vector3 bumperCenter = _busRoot.position + fwd * 5.75f + Vector3.up * 1.25f;
            // 1. Immediate bumper overlap guard: NEVER move forward if anything is already right in front of the nose!
            int nearHits = Physics.OverlapBoxNonAlloc(
                bumperCenter,
                new Vector3(1.26f, 1.05f, 0.95f),
                BusBumpHits,
                _busRoot.rotation,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nearHits; i++)
            {
                Collider c = BusBumpHits[i];
                if (IsIgnoredBusObstacle(c)) continue;
                immediateBumperBlock = true;
                if (IsVehicleOrPlayerCollider(c)) blockedByVehicle = true;
                return true;
            }

            // 2. Dynamic forward BoxCast look-ahead (10..15m depending on current bus speed)
            float lookAhead = Mathf.Clamp(7.5f + _busSpeed * 0.72f, 7.5f, 15.0f);
            Vector3 castOrigin = _busRoot.position + fwd * 5.35f + Vector3.up * 1.25f;
            int castCount = Physics.BoxCastNonAlloc(
                castOrigin,
                new Vector3(1.22f, 0.95f, 0.45f),
                fwd,
                BusForwardHits,
                _busRoot.rotation,
                lookAhead,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < castCount; i++)
            {
                RaycastHit h = BusForwardHits[i];
                if (h.collider == null || h.normal.y > 0.76f) continue;
                if (IsIgnoredBusObstacle(h.collider)) continue;
                if (h.distance < 1.35f) immediateBumperBlock = true;
                if (IsVehicleOrPlayerCollider(h.collider)) blockedByVehicle = true;
                return true;
            }

            return false;
        }

        private bool IsIgnoredBusObstacle(Collider c)
        {
            if (c == null || _busRoot == null) return true;
            if (c.transform.IsChildOf(_busRoot)) return true;
            if (IsPlayerOnBus && c.GetComponentInParent<PlayerFootController>() != null) return true;
            string n = c.name;
            if (n.IndexOf("Road", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Asphalt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return false;
        }

        private static bool IsVehicleOrPlayerCollider(Collider c)
        {
            if (c == null) return false;
            return c.GetComponentInParent<OurWorld.Vehicle.SedanVehicleController>() != null
                || c.GetComponentInParent<BicycleController>() != null
                || c.GetComponentInParent<PlayerFootController>() != null
                || c.GetComponentInParent<AmbientTrafficManager>() != null
                || c.GetComponentInParent<IslandLivingDistrictsPopulator>() != null;
        }

        private void UpdatePlayerDriver(float dt)
        {
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.IsModalLocked) return;

            if (_boardingInProgress) return;
            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            if (_touchGas) move.y = 1f;
            else if (_touchBrake) move.y = -1f;
            if (_touchRight) move.x = 1f;
            else if (_touchLeft) move.x = -1f;

            bool airBrake = false;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) move.y = 1f;
                else if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) move.y = -1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) move.x = 1f;
                else if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) move.x = -1f;
                if (Keyboard.current.spaceKey.isPressed) airBrake = true;
                if (Keyboard.current.hKey.wasPressedThisFrame) PlayBusHorn();
                if (Keyboard.current.fKey.wasPressedThisFrame) ToggleBusDoors();
                if (Keyboard.current.cKey.wasPressedThisFrame) ToggleBusCamera();
            }

            // Heavy City Bus Diesel Torque, Braking & Suspension Pitch/Roll Physics!
            float maxFwd = _doorsCommandOpen ? 2.2f : 15.6f; // ~56 km/h max İETT bus speed
            float prevSpeed = _busSpeed;
            if (airBrake)
            {
                _busSpeed = Mathf.MoveTowards(_busSpeed, 0f, 14.0f * dt);
            }
            else if (move.y > 0.05f)
            {
                float accel = _busSpeed < 0f ? 11.5f : 4.8f;
                _busSpeed = Mathf.MoveTowards(_busSpeed, move.y * maxFwd, accel * dt);
            }
            else if (move.y < -0.05f)
            {
                float decel = _busSpeed > 0.2f ? 12.0f : 4.2f;
                _busSpeed = Mathf.MoveTowards(_busSpeed, move.y * 6.2f, decel * dt);
            }
            else
            {
                // Natural diesel engine-braking coast
                _busSpeed = Mathf.MoveTowards(_busSpeed, 0f, 2.4f * dt);
            }

            float accelRate = (_busSpeed - prevSpeed) / Mathf.Max(0.001f, dt);
            _steerSmooth = Mathf.Lerp(_steerSmooth, move.x, 1f - Mathf.Exp(-7.5f * dt));
            if (_steeringWheel != null)
            {
                _steeringWheel.localRotation = Quaternion.Euler(42f, 0f, -_steerSmooth * 185f);
            }

            float steerFactor = Mathf.Clamp01(Mathf.Abs(_busSpeed) / 3.0f) * (_busSpeed >= -0.1f ? 1f : -1f);
            _busYaw += _steerSmooth * 54f * dt * steerFactor;

            // Realistic bus body suspension pitch (nose dips under braking) & roll in turns
            float wantPitch = Mathf.Clamp(-accelRate * 0.22f, -2.4f, 1.8f);
            float wantRoll = -_steerSmooth * steerFactor * 2.8f;
            _busPitchDeg = Mathf.Lerp(_busPitchDeg, wantPitch, 1f - Mathf.Exp(-6.5f * dt));
            _busRollDeg = Mathf.Lerp(_busRollDeg, wantRoll, 1f - Mathf.Exp(-6.5f * dt));
            _busRoot.rotation = Quaternion.Euler(_busPitchDeg, _busYaw, _busRollDeg);

            Vector3 step = _busRoot.forward * (_busSpeed * dt);
            Vector3 next = _busRoot.position + step;
            next.x = Mathf.Clamp(next.x, -345f, 345f);
            next.z = Mathf.Clamp(next.z, -345f, 345f);
            next.y = 0.08f;

            // Solid obstacle check so the 10.5m bus stops cleanly instead of clipping through buildings!
            if (Mathf.Abs(_busSpeed) > 0.15f && IsBusPathBlocked(next, _busSpeed >= 0f))
            {
                if (Mathf.Abs(_busSpeed) > 3f) DriverShift.RecordCrash();
                _busSpeed *= -0.18f;
                GameFeelAudio.PlayImpactWrenchBurst();
            }
            else
            {
                _busRoot.position = next;
            }

            // Scale procedural diesel engine pitch & volume with speed and throttle
            if (_engineAudio != null)
            {
                float spd01 = Mathf.Clamp01(Mathf.Abs(_busSpeed) / 15.6f);
                float load = Mathf.Abs(move.y) * 0.18f;
                _engineAudio.pitch = Mathf.Lerp(_engineAudio.pitch, 0.72f + spd01 * 0.78f + load, dt * 5f);
                _engineAudio.volume = Mathf.Lerp(_engineAudio.volume, 0.14f + spd01 * 0.16f + load * 0.12f, dt * 5f);
            }

            // Serve bus stop when pulling into the active stop zone at slow speed
            _driverServeCooldown -= dt;
            if (_driverServeCooldown <= 0f && !_boardingInProgress)
            {
                Vector3 stopPos = Stops[_driverTargetStopIdx].RoadStopPos;
                Vector3 d = _busRoot.position - stopPos;
                d.y = 0f;
                if (d.sqrMagnitude <= 64f && Mathf.Abs(_busSpeed) < 3.2f)
                {
                    StartCoroutine(RunLiveBoardingSequence());
                }
            }
        }

        private bool IsBusPathBlocked(Vector3 nextPos, bool movingForward)
        {
            Vector3 probeCenter = nextPos + _busRoot.forward * (movingForward ? 5.15f : -5.15f) + Vector3.up * 1.35f;
            int hits = Physics.OverlapBoxNonAlloc(probeCenter, new Vector3(1.22f, 1.05f, 0.65f), BusBumpHits, _busRoot.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider c = BusBumpHits[i];
                if (IsIgnoredBusObstacle(c)) continue;
                return true;
            }
            return false;
        }

        private void ToggleBusDoors()
        {
            _doorsCommandOpen = !_doorsCommandOpen;
            PlayAirHiss();
        }

        private void ToggleBusCamera()
        {
            _cockpitCamera = !_cockpitCamera;
            GameFeelAudio.PlayUiClick();
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null)
            {
                bool en = LocalizationService.IsEnglish;
                pm.RaiseStatusMessage(_cockpitCamera
                    ? (en ? "📷 Cockpit Driver View" : "📷 Şoför Kokpit Kamerası")
                    : (en ? "📷 Exterior Chase View" : "📷 Dış Takip Kamerası"));
            }
        }

        private void PlayAirHiss()
        {
            if (_sfxAudio != null && _airHissClip != null) _sfxAudio.PlayOneShot(_airHissClip, 0.34f);
        }

        private void PlayBusHorn()
        {
            if (_sfxAudio != null && _busHornClip != null) _sfxAudio.PlayOneShot(_busHornClip, 0.42f);
        }

        private void SetupBusAudio(GameObject bus)
        {
            _engineAudio = bus.AddComponent<AudioSource>();
            _engineAudio.loop = true;
            _engineAudio.playOnAwake = false;
            _engineAudio.spatialBlend = 0f;
            _engineAudio.volume = 0.16f;
            _dieselLoopClip = BuildDieselLoopClip();
            _engineAudio.clip = _dieselLoopClip;

            _sfxAudio = bus.AddComponent<AudioSource>();
            _sfxAudio.playOnAwake = false;
            _sfxAudio.spatialBlend = 0f;
            _airHissClip = BuildAirHissClip();
            _busHornClip = BuildBusHornClip();
            _kartBipClip = BuildIstanbulkartBipClip();
        }

        private void PlayIstanbulkartBip()
        {
            if (_sfxAudio != null && _kartBipClip != null) _sfxAudio.PlayOneShot(_kartBipClip, 0.55f);
            else GameFeelAudio.PlayCoinChime();
        }

        private static AudioClip BuildIstanbulkartBipClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.16f); // Crisp 160ms Istanbulkart "BİP!" chime (1880 Hz)
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float env = Mathf.Clamp01(u * 28f) * Mathf.Clamp01((1f - u) * 14f);
                data[i] = Mathf.Sin(t * 1880f * Mathf.PI * 2f) * env * 0.72f;
            }
            AudioClip clip = AudioClip.Create("IETT_IstanbulkartBip", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void EnsureBusPassengerPool()
        {
            if (_busPaxPool.Count > 0 || _busRoot == null) return;
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            CharacterArchetype[] archs = { CharacterArchetype.CasualFemale, CharacterArchetype.CasualMale, CharacterArchetype.ElderMale, CharacterArchetype.SportyYouth };
            Color[] shirts =
            {
                new Color(0.76f, 0.24f, 0.28f),
                new Color(0.18f, 0.44f, 0.68f),
                new Color(0.24f, 0.56f, 0.36f),
                new Color(0.56f, 0.34f, 0.66f)
            };
            for (int i = 0; i < 4; i++)
            {
                ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, _busRoot);
                hum.name = $"IETT_SeatPassenger_{i + 1}";
                Collider[] cols = hum.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);
                MixamoNpcSkin.TryAttach(hum, archs[i % archs.Length], shirts[i % shirts.Length], leatherCoat: false, tintStrength: 0.78f);
                hum.gameObject.SetActive(false);
                _busPaxPool.Add(hum);
            }
        }

        private IEnumerator RunLiveBoardingSequence()
        {
            float arrived = Time.time;
            _boardingInProgress = true;
            _driverServeCooldown = 5.5f;
            _doorsCommandOpen = true;
            _busSpeed = 0f;
            PlayAirHiss();

            EnsureBusPassengerPool();
            bool en = LocalizationService.IsEnglish;
            string servedName = en ? Stops[_driverTargetStopIdx].NameEn : Stops[_driverTargetStopIdx].NameTr;
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(en
                    ? $"🚏 {servedName} — Doors open! Passengers boarding & tapping Kuzeyyaka Adasıkart..."
                    : $"🚏 {servedName} — Kapılar açıldı! Yolcular binip Kuzeyyaka Adasıkart basıyor...");
            }

            // Wait for sliding front door to open
            yield return new WaitForSeconds(0.45f);

            int alighted = Mathf.Min(_driverPassengers, Random.Range(1, 5));
            _driverPassengers -= alighted;
            for (int i = 0; i < _busPaxPool.Count; i++) _busPaxPool[i].gameObject.SetActive(false);
            int boardVisualCount = Mathf.Min(34 - _driverPassengers, Mathf.Min(_busPaxPool.Count, Random.Range(2, 4)));
            Vector3[] seatSpots =
            {
                new Vector3(-0.78f, 0.62f,  1.70f),
                new Vector3( 0.78f, 0.62f,  1.70f),
                new Vector3(-0.78f, 0.62f, -1.10f),
                new Vector3( 0.78f, 0.62f, -1.10f)
            };
            string[] greetTr = { "Kolay gelsin kaptan!", "İyi çalışmalar şoför bey!", "Hayırlı yolculuklar!", "Teşekkürler usta!" };
            string[] greetEn = { "Have a good shift driver!", "Thanks captain!", "Smooth ride!", "Hello driver!" };

            int totalFareCollected = 0;
            for (int p = 0; p < boardVisualCount; p++)
            {
                if (CurrentMode != BusPlayerMode.Driver) break;
                ProceduralHumanoid pax = _busPaxPool[p];
                if (pax == null) continue;

                pax.gameObject.SetActive(true);
                Vector3 curbStart = new Vector3(2.35f, 0.12f, 3.65f);
                Vector3 validatorSpot = new Vector3(0.42f, 0.68f, 3.45f);
                Vector3 aisleMid = new Vector3(0.0f, 0.68f, seatSpots[p].z);

                // 1. Walk from curb through open front door to the İstanbulkart validator
                yield return WalkBusPassenger(pax, curbStart, validatorSpot, 0.72f);
                if (CurrentMode != BusPlayerMode.Driver) break;

                // 2. Tap İstanbulkart on the turquoise validator! ("BİP!" + Green LED flash + Floating +18 ₺)
                if (_validatorTransform != null) pax.PlayDoorReach(_validatorTransform, 0.36f);
                PlayIstanbulkartBip();
                int fare = 18;
                totalFareCollected += fare;
                _driverPassengers = Mathf.Clamp(_driverPassengers + 1, 0, 34);

                if (_validatorScreenMat != null && _validatorScreenMat.HasProperty("_EmissionColor"))
                {
                    _validatorScreenMat.SetColor("_EmissionColor", new Color(0.18f, 1.0f, 0.42f) * 3.0f);
                }
                if (_validatorTransform != null)
                {
                    VisualEffectsManager.SpawnFloatingText(_validatorTransform.position + Vector3.up * 0.35f, $"BİP! +{fare} ₺", new Color(0.26f, 1.0f, 0.56f), scale: 0.92f, duration: 1.0f);
                }
                if (p == 0)
                {
                    NpcSpeechBubbleManager.Say(pax.transform, en ? "Passenger" : "Yolcu", en ? greetEn[Random.Range(0, greetEn.Length)] : greetTr[Random.Range(0, greetTr.Length)], 2.2f, NpcBubbleMood.Friendly, 1.95f);
                }
                yield return new WaitForSeconds(0.28f);
                if (_validatorScreenMat != null && _validatorScreenMat.HasProperty("_EmissionColor"))
                {
                    _validatorScreenMat.SetColor("_EmissionColor", new Color(0.14f, 0.76f, 0.72f) * 1.4f);
                }

                // 3. Walk down aisle & take a blue İETT seat inside the bus!
                yield return WalkBusPassenger(pax, validatorSpot, aisleMid, 0.55f);
                pax.transform.localPosition = seatSpots[p];
                pax.transform.localRotation = Quaternion.identity;
                pax.SetLocomotion(0f, true, 0f);
            }

            if (CurrentMode != BusPlayerMode.Driver)
            {
                _boardingInProgress = false;
                yield break;
            }
            // Finish stop payout & advance to next stop
            _driverStopsServed++;
            int bonusPay = StopIncome(totalFareCollected, arrived);
            _driverTotalEarned += bonusPay;
            NeighborhoodReputation.AddReputation(10);
            GameFeelAudio.PlayCoinChime();

            _driverTargetStopIdx = (_driverTargetStopIdx + 1) % Stops.Length;
            ScheduleStop();
            string nextName = en ? Stops[_driverTargetStopIdx].NameEn : Stops[_driverTargetStopIdx].NameTr;
            SpawnDriverStopBeacon(Stops[_driverTargetStopIdx].RoadStopPos);

            _doorsCommandOpen = false;
            PlayAirHiss();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(en
                    ? $"🚏 {servedName} done · {alighted} off / {totalFareCollected / 18} on · net +{bonusPay} ₺! Doors closed — Next: {nextName}"
                    : $"🚏 {servedName} tamam · {alighted} indi / {totalFareCollected / 18} bindi · net +{bonusPay} ₺! Kapılar kapandı — Sıradaki: {nextName}");
            }
            _boardingInProgress = false;
        }

        private static IEnumerator WalkBusPassenger(ProceduralHumanoid pax, Vector3 fromLocal, Vector3 toLocal, float dur)
        {
            float t = 0f;
            Vector3 dir = toLocal - fromLocal;
            dir.y = 0f;
            Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;
            while (t < dur && pax != null)
            {
                float dt = Time.deltaTime;
                t += dt;
                float u = Mathf.Clamp01(t / dur);
                pax.transform.localPosition = Vector3.Lerp(fromLocal, toLocal, u);
                pax.transform.localRotation = Quaternion.Slerp(pax.transform.localRotation, rot, dt * 12f);
                pax.SetLocomotion(1.9f, true, 0f);
                pax.TickPose(dt);
                yield return null;
            }
            if (pax != null) pax.transform.localPosition = toLocal;
        }

        private static AudioClip BuildDieselLoopClip()
        {
            const int sr = 22050;
            const int len = sr; // 1.0s seamless loop
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Low-frequency diesel cylinder firing rumble (46 Hz + 92 Hz + 138 Hz harmonics)
                float s = Mathf.Sin(t * 46f * Mathf.PI * 2f) * 0.45f
                        + Mathf.Sin(t * 92f * Mathf.PI * 2f) * 0.30f
                        + Mathf.Sin(t * 138f * Mathf.PI * 2f) * 0.14f;
                float chug = 0.80f + 0.20f * Mathf.Sin(t * 15f * Mathf.PI * 2f);
                data[i] = Mathf.Clamp(s * chug, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create("IETT_DieselLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildAirHissClip()
        {
            const int sr = 22050;
            int len = sr / 2; // 0.5s pneumatic air-brake / door hiss
            float[] data = new float[len];
            System.Random rng = new System.Random(131);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float env = Mathf.Sin(Mathf.Min(1f, u * 6f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.5f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.55f + n * 0.45f;
                data[i] = lp * env * 0.65f;
            }
            AudioClip clip = AudioClip.Create("IETT_AirHiss", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildBusHornClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.42f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float env = Mathf.Clamp01(u * 16f) * Mathf.Clamp01((1f - u) * 10f);
                // Dual-tone deep municipal air-horn (185 Hz + 233 Hz)
                float s = Mathf.Sin(t * 185f * Mathf.PI * 2f) * 0.50f
                        + Mathf.Sin(t * 233f * Mathf.PI * 2f) * 0.45f
                        + Mathf.Sin(t * 370f * Mathf.PI * 2f) * 0.18f;
                data[i] = Mathf.Clamp(s * env * 0.72f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create("IETT_BusHorn", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void ServeDriverBusStop()
        {
            _driverServeCooldown = 3.0f;
            _doorsCommandOpen = true;
            _driverStopsServed++;
            int boarded = Random.Range(3, 8);
            int alighted = Mathf.Min(_driverPassengers, Random.Range(2, 6));
            _driverPassengers = Mathf.Clamp(_driverPassengers - alighted + boarded, 2, 34);

            int pay = StopIncome(boarded * 18, Time.time);
            _driverTotalEarned += pay;


            NeighborhoodReputation.AddReputation(10);
            PlayAirHiss();
            GameFeelAudio.PlayCoinChime();
            if (_busRoot != null)
            {
                VisualEffectsManager.SpawnFloatingText(_busRoot.position + Vector3.up * 3.8f, $"+{pay} ₺  (+{boarded} yolcu)", new Color(1.0f, 0.86f, 0.24f), scale: 1.25f, duration: 1.5f);
            }

            string servedName = LocalizationService.IsEnglish
                ? Stops[_driverTargetStopIdx].NameEn
                : Stops[_driverTargetStopIdx].NameTr;
            _driverTargetStopIdx = (_driverTargetStopIdx + 1) % Stops.Length;
            ScheduleStop();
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

            _choiceTitleText = OurWorldUiKit.CreateText("Title", card.transform, "ADA HATTI K10", 30, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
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
                        ToggleBusDoors();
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

            // 3. Dedicated Mobile + Desktop Bus Driver Controls (Steer Left/Right, Gas, Brake/Reverse, Horn, Camera)
            _busDriveControls = new GameObject("IETT_DriverControls", typeof(RectTransform));
            _busDriveControls.transform.SetParent(busSafe, false);
            RectTransform drt = (RectTransform)_busDriveControls.transform;
            drt.anchorMin = Vector2.zero;
            drt.anchorMax = Vector2.one;
            drt.offsetMin = Vector2.zero;
            drt.offsetMax = Vector2.zero;

            // Bottom-Left: Tactile Steering Buttons (SOL / SAĞ)
            CreateHoldPad(_busDriveControls.transform, "Btn_BusSteerL", "◀",
                new Vector2(0f, 0f), new Vector2(28f, 34f), new Vector2(138f, 118f),
                new Color(0.10f, 0.14f, 0.22f, 0.90f), OurWorldUiKit.TextPrimary, v => _touchLeft = v);
            CreateHoldPad(_busDriveControls.transform, "Btn_BusSteerR", "▶",
                new Vector2(0f, 0f), new Vector2(182f, 34f), new Vector2(138f, 118f),
                new Color(0.10f, 0.14f, 0.22f, 0.90f), OurWorldUiKit.TextPrimary, v => _touchRight = v);

            // Bottom-Right: Brake/Reverse + Tall Gas Pedal + Horn + Camera View Toggle
            CreateHoldPad(_busDriveControls.transform, "Btn_BusBrake", "FREN\n▼",
                new Vector2(1f, 0f), new Vector2(-334f, 34f), new Vector2(138f, 118f),
                new Color(0.76f, 0.22f, 0.18f, 0.92f), OurWorldUiKit.TextPrimary, v => _touchBrake = v);
            CreateHoldPad(_busDriveControls.transform, "Btn_BusGas", "GAZ\n▲",
                new Vector2(1f, 0f), new Vector2(-176f, 34f), new Vector2(146f, 152f),
                new Color(0.14f, 0.72f, 0.44f, 0.94f), OurWorldUiKit.InkDark, v => _touchGas = v);

            Button hornBtn = OurWorldUiKit.CreatePillButton("Btn_BusHorn", _busDriveControls.transform, "📣 Korna", 17,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, PlayBusHorn);
            RectTransform hr = (RectTransform)hornBtn.transform;
            hr.anchorMin = hr.anchorMax = new Vector2(1f, 0f);
            hr.pivot = new Vector2(0f, 0f);
            hr.anchoredPosition = new Vector2(-334f, 168f);
            hr.sizeDelta = new Vector2(138f, 56f);

            Button camBtn = OurWorldUiKit.CreatePillButton("Btn_BusCam", _busDriveControls.transform, "📷 Kamera", 17,
                new Color(0.16f, 0.22f, 0.34f, 0.92f), OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, ToggleBusCamera);
            RectTransform cr = (RectTransform)camBtn.transform;
            cr.anchorMin = cr.anchorMax = new Vector2(1f, 0f);
            cr.pivot = new Vector2(0f, 0f);
            cr.anchoredPosition = new Vector2(-176f, 200f);
            cr.sizeDelta = new Vector2(146f, 56f);

            _busDriveControls.SetActive(false);
        }

        private static void CreateHoldPad(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, Color fg, System.Action<bool> onState)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            OurWorldUiKit.ApplyRounded(go.GetComponent<Image>(), OurWorldUiKit.CardSprite, bg);
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.CardOutlineSprite, new Color(1f, 1f, 1f, 0.28f));
            Text t = OurWorldUiKit.CreateText("Lbl", go.transform, label, 24, FontStyle.Bold, fg, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            t.raycastTarget = false;
            BusHoldButton pad = go.AddComponent<BusHoldButton>();
            pad.OnHoldChanged = onState;
        }

        private void RefreshBusHud()
        {
            if (_busHudText == null || Time.unscaledTime < _nextHudRefresh) return;
            _nextHudRefresh = Time.unscaledTime + 0.25f;
            bool en = LocalizationService.IsEnglish;
            int kmh = Mathf.RoundToInt(Mathf.Abs(_busSpeed) * 3.6f);

            int remaining = Mathf.RoundToInt(_stopDue - Time.time);
            int stop = CurrentMode == BusPlayerMode.Driver ? _driverTargetStopIdx : _currentAtStopIdx;
            int distance = Mathf.RoundToInt(Vector3.Distance(_busRoot.position, Stops[stop].RoadStopPos));
            if (_lastHudMode == CurrentMode && _lastHudSpeed == kmh && _lastHudStop == stop &&
                _lastHudPax == _driverPassengers && _lastHudTime == (CurrentMode == BusPlayerMode.Driver ? remaining : distance) &&
                _lastHudDoors == _doorsCommandOpen) return;
            _lastHudMode = CurrentMode;
            _lastHudSpeed = kmh;
            _lastHudStop = stop;
            _lastHudPax = _driverPassengers;
            _lastHudTime = CurrentMode == BusPlayerMode.Driver ? remaining : distance;
            _lastHudDoors = _doorsCommandOpen;
            if (CurrentMode == BusPlayerMode.Driver)
            {
                string nextStop = en ? Stops[_driverTargetStopIdx].NameEn : Stops[_driverTargetStopIdx].NameTr;
                float stopDist = Vector3.Distance(_busRoot.position, Stops[_driverTargetStopIdx].RoadStopPos);
                string gear = _doorsCommandOpen ? "P" : (_busSpeed < -0.2f ? "R" : "D");
                _busHudText.text = en
                    ? $"🚌 [{gear}] {kmh} km/h · {_driverPassengers} pax · {nextStop} ({Mathf.RoundToInt(stopDist)}m) · {remaining}s · ★{DriverShift.Rating:0.0}"
                    : $"🚌 [{gear}] {kmh} km/s · {_driverPassengers} yolcu · {nextStop} ({Mathf.RoundToInt(stopDist)}m) · {remaining}s · ★{DriverShift.Rating:0.0}";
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

    internal sealed class BusHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action<bool> OnHoldChanged;
        public void OnPointerDown(PointerEventData eventData) => OnHoldChanged?.Invoke(true);
        public void OnPointerUp(PointerEventData eventData) => OnHoldChanged?.Invoke(false);
        public void OnPointerExit(PointerEventData eventData) => OnHoldChanged?.Invoke(false);
    }
}
