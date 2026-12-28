using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Jobs
{
    /// <summary>
    /// Manages open-world Side Jobs (Pizza Delivery, Taxi, Street Cleanup, House Painting):
    /// - Only one active job at a time
    /// - Dedicated teal ObjectiveBeacon and separate "İŞ: ..." HUD line that never overwrites MissionManager
    /// - Supports cancellation via HUD Cancel button or Retry shortcut
    /// </summary>
    public class JobManager : MonoBehaviour
    {
        public static JobManager Instance { get; private set; }

        [Header("Scene Visuals")]
        [SerializeField] private ObjectiveBeacon jobBeacon;
        [SerializeField] private GameObject taxiPassengerObject;
        [SerializeField] private ProceduralHumanoid taxiPassengerHumanoid;
        [SerializeField] private Material litterBoxMaterial;
        [SerializeField] private Material litterCanMaterial;

        private static readonly string[] SwatchColorKeys =
        {
            "paint.color.0",
            "paint.color.1",
            "paint.color.2",
            "paint.color.3",
            "paint.color.4",
            "paint.color.5",
            "paint.color.6",
            "paint.color.7"
        };

        private static readonly string[] SwatchColorFallbacksTr =
        {
            "Beyaz",
            "Krem",
            "Kiremit",
            "Gök Mavisi",
            "Adaçayı Yeşili",
            "Açık Sarı",
            "Lila",
            "Antrasit"
        };

        // Validated Hamidiye Mahallesi district-wide sidewalk pickup points across all 10 avenues/streets, Lake & Farm!
        private static readonly Vector3[] TaxiPickupSpots =
        {
            new Vector3(  6.0f, 0.08f,    4.7f), // Selman Bakkal No:58
            new Vector3( 82.0f, 0.08f,  -23.5f), // Hz. Osman Camii Avlusu
            new Vector3( -8.0f, 0.08f,  132.2f), // Fatih Bulvarı · Saat Kulesi Meydanı
            new Vector3( 42.0f, 0.08f,  132.2f), // Fatih Bulvarı Doğu Ticaret
            new Vector3( 26.0f, 0.08f,   89.8f), // Atatürk Caddesi
            new Vector3( 14.0f, 0.08f,   51.2f), // Mürşit Caddesi · Çay Köşesi
            new Vector3(-153.2f,0.08f,  -18.0f), // 53 Eyyubi Mahalle Büfesi
            new Vector3(-90.2f, 0.08f,   66.0f), // Seyyid Kutup Caddesi
            new Vector3(-18.0f, 0.08f,  -71.8f), // Petrol Yolu Caddesi · Ticaret
            new Vector3(-16.0f, 0.08f, -119.5f), // Aziziye Cd. · İTO İlkokulu
            new Vector3( 14.0f, 0.08f, -151.2f), // Zübeyde Hanım Caddesi
            new Vector3(-20.0f, 0.08f,  180.8f), // Havadis Sokağı · Taş Fırın
            new Vector3( 48.0f, 0.08f,  191.2f), // Havadis Sokağı · Doğu
            new Vector3(-16.0f, 0.08f, -180.8f), // Kadife Sokağı · Kıraathane
            new Vector3( 44.0f, 0.08f, -191.2f), // Kadife Sokağı · Doğu
            new Vector3(-164.0f,0.08f,    4.5f), // Sultanbeyli Göleti İskelesi
            new Vector3( 146.0f,0.08f,    4.2f), // Aydos Yeşil Vadi · Çiftlik Girişi
            new Vector3(-116.0f,0.08f,  -66.5f), // Hamidiye Atlas AVM · Giriş Meydanı
            new Vector3( 172.0f,0.12f,  178.0f), // Abdurrahmangazi · Kent Meydanı
            new Vector3(  -6.0f,0.12f,  268.0f), // Mehmet Akif · M5 Sultanbeyli Metro
            new Vector3(-174.0f,0.12f,  188.0f), // Hasanpaşa · Millet Parkı & Metro
            new Vector3(-176.0f,0.12f, -175.0f), // Battalgazi · Semt Pazarı
            new Vector3( -52.0f,0.12f, -267.0f), // Mimar Sinan · Kültür Parkı
            new Vector3( 232.0f,0.12f, -142.0f), // Turgut Reis · Aydos Kalesi
            // Istanbul Side Delivery Dropoffs (Anadolu & Avrupa Yakası!)
            new Vector3(-524.0f,0.12f,  206.0f), // Kadıköy · Boğa Meydanı
            new Vector3(-534.0f,0.12f,  276.0f), // Moda Sahili & İskelesi
            new Vector3(-534.0f,0.12f, -170.0f), // Üsküdar Sahili · Kız Kulesi
            new Vector3(-792.0f,0.12f,  100.0f), // Beşiktaş · Kartal Meydanı
            new Vector3(-824.0f,0.12f,  195.0f), // Galata Kulesi · İstiklal
            new Vector3(-824.0f,0.12f, -195.0f), // Sultanahmet Meydanı
            new Vector3(-906.0f,0.12f, -195.0f)  // Kapalıçarşı · Nuruosmaniye
        };

        private struct TaxiDestination
        {
            public string NameKey;
            public string FallbackTr;
            public Vector3 WorldPos;
        }

        // Validated drivable Hamidiye Mahallesi district-wide dropoff points across all 10 avenues/streets, Lake & Farm!
        private static readonly TaxiDestination[] TaxiDestinations =
        {
            new TaxiDestination { NameKey = "job.taxi.dest.fatih",          FallbackTr = "Ada Bulvarı · Saat Kulesi",       WorldPos = new Vector3(  0.0f, 0.08f,  135.5f) },
            new TaxiDestination { NameKey = "job.taxi.dest.ataturk",        FallbackTr = "Merkez Caddesi",                  WorldPos = new Vector3( 30.0f, 0.08f,   96.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.mursit",         FallbackTr = "Mürşit Caddesi",                  WorldPos = new Vector3( 10.0f, 0.08f,   46.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.eyyubi",         FallbackTr = "Batı Mahalle Büfesi",             WorldPos = new Vector3(-148.0f,0.08f,  -18.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.seyyidkutup",    FallbackTr = "Kordon Yolu Kavşağı",             WorldPos = new Vector3(-85.0f, 0.08f,    0.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.bakkal58",       FallbackTr = "No:58 Çınarlı Bakkal",            WorldPos = new Vector3(  8.0f, 0.08f,    0.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.camii",          FallbackTr = "Çınarlı Merkez Camii",            WorldPos = new Vector3( 98.5f, 0.08f,  -31.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.petrolyolu",     FallbackTr = "Petrol Yolu Cd. · Akaryakıt",     WorldPos = new Vector3(-18.0f, 0.08f,  -78.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.aziziye",        FallbackTr = "Çınarlı İlkokulu",                WorldPos = new Vector3(-16.0f, 0.08f, -114.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.zubeyde",        FallbackTr = "Güney Çevre Caddesi",             WorldPos = new Vector3( 14.0f, 0.08f, -146.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.havadis",        FallbackTr = "Havadis Sokağı · Taş Fırın",      WorldPos = new Vector3(-16.0f, 0.08f,  186.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.kadife",         FallbackTr = "Kadife Sokağı · Kıraathane",      WorldPos = new Vector3(-12.0f, 0.08f, -186.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.golet",          FallbackTr = "Zümrüt Göleti İskelesi",          WorldPos = new Vector3(-160.0f,0.08f,    0.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.ciftlik",        FallbackTr = "Çamtepe Vadisi · Çiftlik",        WorldPos = new Vector3( 146.0f,0.08f,    0.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.avm",            FallbackTr = "Kuzey Plaza AVM",                 WorldPos = new Vector3(-116.0f,0.08f,  -64.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.abdurrahmangazi",FallbackTr = "Kuzeyyaka · Kent Meydanı",        WorldPos = new Vector3( 172.0f,0.12f,  174.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.mehmetakif",     FallbackTr = "Kuzey Raylı · Merkez İstasyonu",  WorldPos = new Vector3(  -6.0f,0.12f,  274.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.hasanpasa",      FallbackTr = "Zeytinlik · Millet Parkı",        WorldPos = new Vector3(-174.0f,0.12f,  184.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.battalgazi",     FallbackTr = "Taşköprü · Semt Pazarı",          WorldPos = new Vector3(-176.0f,0.12f, -170.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.mimarsinan",     FallbackTr = "Defne · Kültür Parkı",            WorldPos = new Vector3( -52.0f,0.12f, -262.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.turgutreis",     FallbackTr = "Çamtepe · Tarihi Fener Kalesi",   WorldPos = new Vector3( 232.0f,0.12f, -148.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.kadikoy",        FallbackTr = "Yelkenli · Tunç Meydanı",         WorldPos = new Vector3(-526.0f,0.12f,  206.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.moda",           FallbackTr = "Kumsal Sahili & İskelesi",        WorldPos = new Vector3(-534.0f,0.12f,  276.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.uskudar",        FallbackTr = "Sazlık Sahili · Fener Adacığı",   WorldPos = new Vector3(-534.0f,0.12f, -170.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.besiktas",       FallbackTr = "Martı Limanı & Çarşı",            WorldPos = new Vector3(-792.0f,0.12f,  100.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.galata",         FallbackTr = "Gözcü Kulesi & Batı Çarşı",       WorldPos = new Vector3(-824.0f,0.12f,  195.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.sultanahmet",    FallbackTr = "Batı Yaka · Eski Meydan",         WorldPos = new Vector3(-824.0f,0.12f, -195.0f) },
            new TaxiDestination { NameKey = "job.taxi.dest.kapalicarsi",    FallbackTr = "Tarihi Kemerli Çarşı",            WorldPos = new Vector3(-906.0f,0.12f, -195.0f) }
        };

        // 4 rotating district-wide sidewalk cleanup zones (10 items each) so every cleanup shift explores a different part of the map!
        private static readonly Vector3[][] LitterDistrictZones =
        {
            // Zone 0: Petrol Yolu Cd. & Aziziye Cd. (South-Central)
            new[]
            {
                new Vector3(-54.0f, 0.08f,  -71.8f),
                new Vector3(-28.0f, 0.08f,  -71.8f),
                new Vector3( -6.0f, 0.08f,  -84.2f),
                new Vector3( 20.0f, 0.08f,  -71.8f),
                new Vector3( 52.0f, 0.08f,  -84.2f),
                new Vector3( 93.2f, 0.08f,  -62.0f),
                new Vector3( 93.2f, 0.08f,  -96.0f),
                new Vector3( 24.0f, 0.08f, -119.5f),
                new Vector3(-16.0f, 0.08f, -119.5f),
                new Vector3(-52.0f, 0.08f, -119.5f)
            },
            // Zone 1: Fatih Bulvarı & Havadis Sokağı (North District)
            new[]
            {
                new Vector3(-42.0f, 0.08f,  132.4f),
                new Vector3(-12.0f, 0.08f,  132.4f),
                new Vector3( 22.0f, 0.08f,  132.4f),
                new Vector3( 54.0f, 0.08f,  132.4f),
                new Vector3( 46.0f, 0.08f,  180.8f),
                new Vector3( 14.0f, 0.08f,  180.8f),
                new Vector3(-18.0f, 0.08f,  180.8f),
                new Vector3(-52.0f, 0.08f,  180.8f),
                new Vector3(-34.0f, 0.08f,  191.2f),
                new Vector3( 28.0f, 0.08f,  191.2f)
            },
            // Zone 2: Zübeyde Hanım Cd. & Kadife Sokağı (South District)
            new[]
            {
                new Vector3(-42.0f, 0.08f, -151.2f),
                new Vector3( -6.0f, 0.08f, -151.2f),
                new Vector3( 30.0f, 0.08f, -151.2f),
                new Vector3( 62.0f, 0.08f, -151.2f),
                new Vector3( 48.0f, 0.08f, -180.8f),
                new Vector3( 12.0f, 0.08f, -180.8f),
                new Vector3(-20.0f, 0.08f, -180.8f),
                new Vector3(-56.0f, 0.08f, -180.8f),
                new Vector3(-36.0f, 0.08f, -191.2f),
                new Vector3( 26.0f, 0.08f, -191.2f)
            },
            // Zone 3: Hamidiye Parkı, Mürşit Cd. & Atatürk Cd. (Park & North-Central)
            new[]
            {
                new Vector3(-36.0f, 0.08f,   51.2f),
                new Vector3( -4.0f, 0.08f,   51.2f),
                new Vector3( 28.0f, 0.08f,   51.2f),
                new Vector3(-24.0f, 0.08f,   68.5f),
                new Vector3( -8.0f, 0.08f,   72.0f),
                new Vector3(-46.0f, 0.08f,   90.2f),
                new Vector3(-14.0f, 0.08f,   90.2f),
                new Vector3( 20.0f, 0.08f,   90.2f),
                new Vector3( 52.0f, 0.08f,   90.2f),
                new Vector3( 76.0f, 0.08f,   90.2f)
            }
        };
        private int _lastLitterZoneIndex = -1;

        private JobType _activeJob = JobType.None;
        private string _currentJobHudText = string.Empty;
        private bool _hasJobTimer;
        private float _jobRemainingTime;
        private bool _hasJobWaypoint;
        private Vector3 _jobWaypointPos;

        // Cached town references
        private PaintableHouse[] _allHouses;
        private SedanVehicleController[] _allVehicles;
        private JobBoardPoint[] _jobBoards;
        private AudioSource _sfxSource;
        private AudioClip _pickupBlipClip;

        // Pizza state
        private const int MaxPizzaChain = 5;
        private int _pizzaChainIndex;
        private PaintableHouse _pizzaTargetHouse;
        private float _lastPizzaRewardTime = -99f;
        private float _pizzaTempCelsius = 92f;
        private int _pizzaIntegrityPct = 100;
        private bool _pizzaHandoffBusy;
        private GameObject _pizzaCustomerObj;
        private ProceduralHumanoid _pizzaCustomerHumanoid;
        private GameObject _carriedPizzaBoxVisual;
        private SedanVehicleController _cargoTaggedVehicle;
        private float _pizzaWaveTimer;
        private float _pizzaSteamTimer;

        // Taxi state
        private bool _taxiPassengerAboard;
        private bool _taxiBoardingBusy;
        private Coroutine _taxiBoardRoutine;
        private SedanVehicleController _taxiSeatedVehicle;
        private Color _taxiPassengerShirtColor = new Color(0.20f, 0.46f, 0.68f);
        private string _taxiPassengerName = "Yolcu";
        private int _taxiComfortPct = 100;
        private bool _taxiMidRideComplimentDone;
        private float _taxiRideElapsed;
        private Vector3 _taxiPickupPos;
        private TaxiDestination _taxiCurrentDest;
        private int _taxiHardCollisions;
        private float _taxiWaveTimer;
        private float _lastTaxiWarningTime = -99f;

        // Street Cleanup state
        private readonly List<LitterPickup> _spawnedLitter = new List<LitterPickup>();
        private readonly HashSet<LitterPickup> _awardedLitter = new HashSet<LitterPickup>();
        private Material _litterGroundRingMat;
        private Material _litterTrashSackMat;
        private int _litterCollected;
        private int _litterTotal;

        // House Painting state
        private PaintableHouse _targetPaintHouse;
        private int _targetPaintSwatchIndex = -1;

        // Anti-Infinite-Farming Quota Constants (persisted across sessions via SaveData)
        public const float SideJobQuotaWindowPlaySec = 480f; // 8 min active play window
        public const int MaxShiftsPerJobInWindow = 4;
        public const int MaxSideJobCashInWindowTl = 1500;
        private bool _currentShiftCountedInQuota;

        public JobType ActiveJob => _activeJob;
        public bool HasActiveJob => _activeJob != JobType.None;
        public string CurrentJobHudText => _currentJobHudText;
        public bool HasJobTimer => _hasJobTimer;
        public float JobRemainingTime => _jobRemainingTime;
        public bool HasActiveWaypoint => _hasJobWaypoint;
        public Vector3 ActiveWaypointPosition => _jobWaypointPos;
        public PaintableHouse TargetPaintHouse => _activeJob == JobType.HousePainting ? _targetPaintHouse : null;
        public int TargetPaintSwatchIndex => _activeJob == JobType.HousePainting ? _targetPaintSwatchIndex : -1;
        public bool IsCarryingPizzaOnFoot =>
            _activeJob == JobType.PizzaDelivery &&
            !_pizzaHandoffBusy &&
            PlayerModeController.Instance != null &&
            PlayerModeController.Instance.CurrentMode == ControlMode.OnFoot &&
            !CarryableProp.IsHoldingProp;

        public event Action OnJobStateChanged;

        public void Configure(
            ObjectiveBeacon beacon,
            GameObject taxiPassenger,
            ProceduralHumanoid passengerHum,
            Material boxMat,
            Material canMat)
        {
            jobBeacon = beacon;
            taxiPassengerObject = taxiPassenger;
            taxiPassengerHumanoid = passengerHum;
            litterBoxMaterial = boxMat;
            litterCanMaterial = canMat;
        }

        public static string GetLocalizedColorName(int swatchIndex)
        {
            int idx = Mathf.Clamp(swatchIndex, 0, SwatchColorKeys.Length - 1);
            return LocalizationService.Tr(SwatchColorKeys[idx], SwatchColorFallbacksTr[idx]);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureBlipAudio();
        }

        private readonly HashSet<SedanVehicleController> _subscribedVehicles = new HashSet<SedanVehicleController>();

        private void SubscribeVehicle(SedanVehicleController veh)
        {
            if (veh == null || !_subscribedVehicles.Add(veh)) return;
            veh.OnCollisionImpulse += HandleVehicleCollisionImpulse;
        }

        private void Start()
        {
            _allHouses = FindObjectsByType<PaintableHouse>(FindObjectsInactive.Include);
            _allVehicles = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Include);
            _jobBoards = FindObjectsByType<JobBoardPoint>(FindObjectsInactive.Include);

            for (int i = 0; i < _allVehicles.Length; i++)
            {
                SubscribeVehicle(_allVehicles[i]);
            }

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnEnteredVehicle += SubscribeVehicle;
            }

            PaintableHouse.OnAnyHousePainted += HandleAnyHousePainted;

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnRetryPressed += HandleRetryOrCancelShortcut;
            }

            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.OnMissionFailed += HandleStoryMissionFailed;
            }

            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            }

            if (jobBeacon != null)
            {
                jobBeacon.SetVisible(false);
            }
            if (taxiPassengerObject != null)
            {
                taxiPassengerObject.SetActive(false);
            }
        }

        private Material _taxiPassengerMat;
        private Material _pizzaCustomerMat;
        private Material _pizzaBoxMat;
        private Material _pizzaStripeMat;

        private void OnDestroy()
        {
            if (_taxiPassengerMat != null) Destroy(_taxiPassengerMat);
            if (_pizzaCustomerMat != null) Destroy(_pizzaCustomerMat);
            if (_pizzaBoxMat != null) Destroy(_pizzaBoxMat);
            if (_pizzaStripeMat != null) Destroy(_pizzaStripeMat);
            if (_litterGroundRingMat != null) Destroy(_litterGroundRingMat);
            if (_litterTrashSackMat != null) Destroy(_litterTrashSackMat);
            if (_carriedPizzaBoxVisual != null) Destroy(_carriedPizzaBoxVisual);
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnEnteredVehicle -= SubscribeVehicle;
            }
            foreach (SedanVehicleController v in _subscribedVehicles)
            {
                if (v != null)
                {
                    v.OnCollisionImpulse -= HandleVehicleCollisionImpulse;
                }
            }
            _subscribedVehicles.Clear();

            PaintableHouse.OnAnyHousePainted -= HandleAnyHousePainted;

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnRetryPressed -= HandleRetryOrCancelShortcut;
            }

            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.OnMissionFailed -= HandleStoryMissionFailed;
            }

            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }

            if (_pickupBlipClip != null)
            {
                Destroy(_pickupBlipClip);
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void EnsureBlipAudio()
        {
            _sfxSource = GetComponent<AudioSource>();
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
            }
            _sfxSource.playOnAwake = false;
            _sfxSource.loop = false;
            _sfxSource.spatialBlend = 0f;

            int sr = 44100;
            int samples = Mathf.RoundToInt(sr * 0.09f);
            float[] buf = new float[samples];
            double ph = 0.0;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = t < 0.5f ? 580f : 780f;
                ph += (2.0 * Math.PI * freq) / sr;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.12f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 5.5f);
                buf[i] = (float)Math.Sin(ph) * env * 0.25f;
            }
            _pickupBlipClip = AudioClip.Create("JobPickupBlip", samples, 1, sr, false);
            _pickupBlipClip.SetData(buf, 0);
        }

        private void PlayBlip()
        {
            if (_sfxSource != null && _pickupBlipClip != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.96f, 1.06f);
                _sfxSource.PlayOneShot(_pickupBlipClip, 0.5f);
            }
        }

        public Vector3 GetJobBoardPosition(JobType type)
        {
            if (_jobBoards == null || _jobBoards.Length == 0)
            {
                _jobBoards = FindObjectsByType<JobBoardPoint>(FindObjectsInactive.Include);
            }
            for (int i = 0; i < _jobBoards.Length; i++)
            {
                if (_jobBoards[i] != null && _jobBoards[i].Type == type)
                {
                    return _jobBoards[i].transform.position;
                }
            }
            return Vector3.zero;
        }

        private void HandleStoryMissionFailed(string _)
        {
            if (HasActiveJob)
            {
                CancelActiveJob(silent: true);
            }
        }

        private void HandleRetryOrCancelShortcut()
        {
            if (MissionManager.Instance != null && MissionManager.Instance.IsFailed)
            {
                return;
            }
            if (HasActiveJob)
            {
                CancelActiveJob(silent: false);
            }
        }

        private void HandleLanguageChanged(string _)
        {
            if (HasActiveJob)
            {
                RefreshJobHudText();
                OnJobStateChanged?.Invoke();
            }
        }

        public void InteractWithJobBoard(JobBoardPoint board)
        {
            if (board == null) return;
            TryStartJob(board.Type);
        }

        public bool TryStartJob(JobType type)
        {
            if (type == JobType.None) return false;

            if (_activeJob != type && !OurWorld.World.OpenWorldDispatchJobs.IsBusy &&
                !OurWorld.World.OpenWorldMissionGate.AllowJobStart("jobboard_" + type))
            {
                return false;
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return false;

            if (_activeJob != type && OurWorld.World.OpenWorldMissionGate.OtherShiftActive(OurWorld.World.OpenWorldMissionGate.Shift.SideJob)) return false;

            // If clicking same active job board, cancel it cleanly
            if (_activeJob == type)
            {
                CancelActiveJob(silent: false);
                return false;
            }

            if (type == JobType.StreetCleanup && mode.IsDriving)
            {
                NotifyToast(LocalizationService.Tr("job.cleanup.need_onfoot", "Sokak temizliği yaya yapılır — önce araçtan in."));
                return false;
            }

            // Anti-Infinite-Farming Quota Check
            if (!CanStartSideJobWithinQuota(type, out int waitSeconds, out bool totalCapHit))
            {
                bool enQ = LocalizationService.IsEnglish;
                int mins = Mathf.Max(1, Mathf.CeilToInt(waitSeconds / 60f));
                NotifyToast(totalCapHit
                    ? (enQ
                        ? $"Side-job shift cap reached ({MaxSideJobCashInWindowTl} ₺ limit)! Try story missions or come back in ~{mins} min."
                        : $"Yan iş kazanç kotası doldu ({MaxSideJobCashInWindowTl} ₺ sınırı)! Mahalle görevlerine katıl veya ~{mins} dk sonra tekrar gel.")
                    : (enQ
                        ? $"All {MaxShiftsPerJobInWindow} shifts for this job are done for now! New shift opens in ~{mins} min."
                        : $"Bu iş için {MaxShiftsPerJobInWindow}/{MaxShiftsPerJobInWindow} vardiya hakkın doldu! Yeni vardiya ~{mins} dk sonra açılır."));
                return false;
            }

            if (HasActiveJob)
            {
                CancelActiveJob(silent: true);
            }

            _currentShiftCountedInQuota = false;

            switch (type)
            {
                case JobType.PizzaDelivery:
                    return BeginPizzaDeliveryJob();
                case JobType.Taxi:
                    return BeginTaxiJob();
                case JobType.StreetCleanup:
                    return BeginStreetCleanupJob();
                case JobType.HousePainting:
                    return BeginHousePaintingJob();
                default:
                    return false;
            }
        }

        public void CancelActiveJob(bool silent = false)
        {
            if (!HasActiveJob) return;

            if (_taxiBoardRoutine != null)
            {
                StopCoroutine(_taxiBoardRoutine);
                _taxiBoardRoutine = null;
            }
            CleanupJobVisuals();
            _activeJob = JobType.None;
            _currentJobHudText = string.Empty;
            _hasJobTimer = false;
            _jobRemainingTime = 0f;
            _hasJobWaypoint = false;
            _pizzaTargetHouse = null;
            _pizzaHandoffBusy = false;
            _targetPaintHouse = null;
            _targetPaintSwatchIndex = -1;
            _taxiPassengerAboard = false;
            _taxiBoardingBusy = false;

            if (!silent)
            {
                NotifyToast(LocalizationService.Tr("job.cancelled", "İş iptal edildi."));
            }

            OnJobStateChanged?.Invoke();
        }

        private void CleanupJobVisuals()
        {
            if (jobBeacon != null)
            {
                jobBeacon.SetVisible(false);
            }
            if (taxiPassengerObject != null)
            {
                taxiPassengerObject.SetActive(false);
            }
            if (_pizzaCustomerObj != null)
            {
                _pizzaCustomerObj.SetActive(false);
            }
            if (_carriedPizzaBoxVisual != null)
            {
                _carriedPizzaBoxVisual.SetActive(false);
            }
            if (_cargoTaggedVehicle != null)
            {
                _cargoTaggedVehicle.SetTrunkCargoLoaded(false);
                _cargoTaggedVehicle = null;
            }
            if (_taxiSeatedVehicle != null)
            {
                _taxiSeatedVehicle.SetPassengerSeated(false);
                _taxiSeatedVehicle = null;
            }
            OurWorld.World.IslandTaxiSystem.Instance?.OnPlayerEndedTaxiJob();
            for (int i = 0; i < _spawnedLitter.Count; i++)
            {
                if (_spawnedLitter[i] != null)
                {
                    Destroy(_spawnedLitter[i].gameObject);
                }
            }
            _spawnedLitter.Clear();
            _awardedLitter.Clear();
        }

        // =====================================================================
        // A) PIZZA DELIVERY (WITH TEMPERATURE, INTEGRITY, PORCH CUSTOMER & DOORBELL HANDOFF)
        // =====================================================================

        private bool BeginPizzaDeliveryJob()
        {
            if (_allHouses == null || _allHouses.Length == 0)
            {
                _allHouses = FindObjectsByType<PaintableHouse>(FindObjectsInactive.Include);
            }
            if (_allHouses == null || _allHouses.Length == 0) return false;

            _activeJob = JobType.PizzaDelivery;
            _pizzaChainIndex = 1;
            _pizzaHandoffBusy = false;
            PickNextPizzaHouse(null);
            PlayBlip();
            GameFeelAudio.PlayHeavyCrateThud();
            bool en = LocalizationService.IsEnglish;
            NotifyToast(en
                ? "Hot Pizza Shift started (92°C)! Deliver by car, or step out and ring the doorbell on foot for a +15 ₺ tip!"
                : "Sıcak Pizza Vardiyası başladı (92°C)! Araçla götür; kapıya yaya teslim edip zili çalarsan +15 ₺ bahşiş alırsın!");
            OnJobStateChanged?.Invoke();
            return true;
        }

        private void PickNextPizzaHouse(PaintableHouse previous)
        {
            Vector3 refPos = previous != null
                ? previous.FrontDoorWorldPosition
                : (PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero);

            PaintableHouse chosen = _allHouses[UnityEngine.Random.Range(0, _allHouses.Length)];
            if (_allHouses.Length > 1)
            {
                PaintableHouse bestFallback = chosen;
                float bestDistSq = -1f;
                for (int attempt = 0; attempt < 18; attempt++)
                {
                    PaintableHouse candidate = _allHouses[UnityEngine.Random.Range(0, _allHouses.Length)];
                    if (candidate == null || candidate == previous) continue;
                    float dSq = (candidate.FrontDoorWorldPosition - refPos).sqrMagnitude;
                    if (dSq > bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestFallback = candidate;
                    }
                    if (dSq >= 4225f)
                    {
                        chosen = candidate;
                        bestFallback = null;
                        break;
                    }
                }
                if (bestFallback != null) chosen = bestFallback;
            }

            _pizzaTargetHouse = chosen;
            _pizzaTempCelsius = 92f;
            _pizzaIntegrityPct = 100;
            _hasJobTimer = true;
            _jobRemainingTime = 115f;

            SpawnOrMovePizzaCustomer(_pizzaTargetHouse.FrontDoorWorldPosition);
            SetJobWaypoint(_pizzaTargetHouse.FrontDoorWorldPosition, 5.5f);
            RefreshJobHudText();
        }

        private void SpawnOrMovePizzaCustomer(Vector3 doorWorldPos)
        {
            if (_pizzaCustomerObj == null)
            {
                _pizzaCustomerObj = new GameObject("PizzaPorchCustomer_Runtime");
                _pizzaCustomerObj.transform.SetParent(transform, false);
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                _pizzaCustomerMat = new Material(lit);
                if (_pizzaCustomerMat.HasProperty("_BaseColor"))
                {
                    _pizzaCustomerMat.SetColor("_BaseColor", new Color(0.76f, 0.36f, 0.22f));
                }
                ProceduralHumanoid tpl = PlayerModeController.Instance?.FootController?.Humanoid;
                if (tpl != null)
                {
                    _pizzaCustomerHumanoid = RealisticCharacterFactory.BuildCharacter(
                        _pizzaCustomerObj.transform,
                        CharacterArchetype.CasualMale,
                        tpl,
                        new Color(0.74f, 0.34f, 0.20f),
                        new Color(0.18f, 0.22f, 0.28f),
                        RealisticCharacterFactory.DiverseHairPalette[1],
                        RealisticCharacterFactory.DiverseSkinPalette[0],
                        height: 1.74f);
                }
                if (_pizzaCustomerHumanoid == null)
                {
                    _pizzaCustomerHumanoid = ProceduralHumanoid.Build(
                        _pizzaCustomerObj.transform, _pizzaCustomerMat, _pizzaCustomerMat, _pizzaCustomerMat, _pizzaCustomerMat, _pizzaCustomerMat, 1.74f);
                }
            }

            Vector3 porchStand = doorWorldPos;
            if (Physics.Raycast(porchStand + Vector3.up * 1.4f, Vector3.down, out RaycastHit hit, 3.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                porchStand.y = hit.point.y + 0.03f;
            }
            _pizzaCustomerObj.transform.SetPositionAndRotation(porchStand, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            _pizzaCustomerObj.SetActive(true);
            _pizzaCustomerHumanoid?.SetLocomotion(0f, true, 0f);
            _pizzaWaveTimer = 1.6f;
        }

        private void SyncPizzaCarryAndVehicleCargo(PlayerModeController mode, float dt)
        {
            bool showOnFootBox = IsCarryingPizzaOnFoot && !PlayerActionAnimator.IsBusyOn(mode);
            if (showOnFootBox && mode.FootController != null && mode.FootController.Humanoid != null && mode.FootController.Humanoid.LeftForearm != null)
            {
                if (_carriedPizzaBoxVisual == null)
                {
                    _carriedPizzaBoxVisual = BuildCarriedPizzaBoxVisual();
                }
                if (!_carriedPizzaBoxVisual.activeSelf) _carriedPizzaBoxVisual.SetActive(true);
                Transform lArm = mode.FootController.Humanoid.LeftForearm;
                Transform fTr = mode.FootController.transform;
                _carriedPizzaBoxVisual.transform.position = fTr.position + fTr.forward * 0.34f - fTr.right * 0.14f + Vector3.up * 1.04f;
                _carriedPizzaBoxVisual.transform.rotation = fTr.rotation;

                if (_pizzaTempCelsius >= 68f)
                {
                    _pizzaSteamTimer -= dt;
                    if (_pizzaSteamTimer <= 0f)
                    {
                        _pizzaSteamTimer = 1.25f;
                        VisualEffectsManager.SpawnFootDust(_carriedPizzaBoxVisual.transform.position + Vector3.up * 0.08f, heavyLanding: false, tintOverride: new Color(0.98f, 0.96f, 0.92f, 1f));
                    }
                }
            }
            else if (_carriedPizzaBoxVisual != null && _carriedPizzaBoxVisual.activeSelf)
            {
                _carriedPizzaBoxVisual.SetActive(false);
            }

            SedanVehicleController activeCar = mode.IsDriving ? mode.CurrentVehicle : null;
            if (_cargoTaggedVehicle != activeCar)
            {
                if (_cargoTaggedVehicle != null) _cargoTaggedVehicle.SetTrunkCargoLoaded(false);
                _cargoTaggedVehicle = activeCar;
                if (_cargoTaggedVehicle != null) _cargoTaggedVehicle.SetTrunkCargoLoaded(true);
            }
        }

        private GameObject BuildCarriedPizzaBoxVisual()
        {
            GameObject root = new GameObject("PlayerCarriedPizzaBox");
            if (OurWorld.World.WorldKit.Place("Item_PizzaBox", root.transform, new Vector3(0f, -0.026f, 0f), Quaternion.identity, shadows: false) != null)
            {
                return root;
            }
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            _pizzaBoxMat = new Material(lit);
            _pizzaStripeMat = new Material(lit);
            if (_pizzaBoxMat.HasProperty("_BaseColor")) _pizzaBoxMat.SetColor("_BaseColor", new Color(0.93f, 0.83f, 0.67f));
            if (_pizzaStripeMat.HasProperty("_BaseColor")) _pizzaStripeMat.SetColor("_BaseColor", new Color(0.84f, 0.18f, 0.15f));

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(root.transform, false);
            box.transform.localScale = new Vector3(0.36f, 0.055f, 0.36f);
            Destroy(box.GetComponent<Collider>());
            Renderer br = box.GetComponent<Renderer>();
            if (br != null) { br.sharedMaterial = _pizzaBoxMat; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.transform.SetParent(root.transform, false);
            stripe.transform.localPosition = new Vector3(0f, 0.030f, 0f);
            stripe.transform.localScale = new Vector3(0.28f, 0.008f, 0.12f);
            Destroy(stripe.GetComponent<Collider>());
            Renderer sr = stripe.GetComponent<Renderer>();
            if (sr != null) { sr.sharedMaterial = _pizzaStripeMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            return root;
        }

        private void UpdatePizzaJob()
        {
            if (_pizzaTargetHouse == null)
            {
                CancelActiveJob(silent: true);
                return;
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            float dt = Time.deltaTime;
            _pizzaTempCelsius = Mathf.Max(42f, _pizzaTempCelsius - dt * 0.25f);
            SyncPizzaCarryAndVehicleCargo(mode, dt);

            if (_pizzaCustomerObj != null && _pizzaCustomerObj.activeSelf)
            {
                Vector3 toPlayer = mode.ActiveWorldPosition - _pizzaCustomerObj.transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.2f)
                {
                    _pizzaCustomerObj.transform.rotation = Quaternion.Slerp(
                        _pizzaCustomerObj.transform.rotation,
                        Quaternion.LookRotation(toPlayer.normalized, Vector3.up),
                        dt * 5f);
                }
                _pizzaWaveTimer -= dt;
                if (_pizzaWaveTimer <= 0f && toPlayer.sqrMagnitude <= 400f)
                {
                    _pizzaWaveTimer = 2.8f;
                    _pizzaCustomerHumanoid?.PlayWave();
                }
            }

            RefreshJobHudText();

            if (_pizzaHandoffBusy || Time.time - _lastPizzaRewardTime < 0.8f) return;

            bool deliveredByCar = false;
            bool deliveredOnFoot = false;
            if (mode.IsDriving && mode.CurrentVehicle != null)
            {
                Vector3 diff = mode.CurrentVehicle.transform.position - _pizzaTargetHouse.FrontDoorWorldPosition;
                diff.y = 0f;
                deliveredByCar = diff.magnitude <= 6.5f && mode.CurrentVehicle.SpeedKmh < 5.5f;
            }
            else if (mode.CurrentMode == ControlMode.OnFoot)
            {
                Vector3 diff = mode.ActiveWorldPosition - _pizzaTargetHouse.FrontDoorWorldPosition;
                diff.y = 0f;
                deliveredOnFoot = diff.magnitude <= 3.8f;
            }

            if (deliveredOnFoot)
            {
                _pizzaHandoffBusy = true;
                if (_carriedPizzaBoxVisual != null) _carriedPizzaBoxVisual.SetActive(false);
                Transform targetTf = _pizzaCustomerObj != null ? _pizzaCustomerObj.transform : _pizzaTargetHouse.transform;
                PlayerActionAnimator.Play(
                    mode,
                    targetTf,
                    PlayerActionKind.DeliverDoorstep,
                    onClimax: () => CompleteSinglePizzaDelivery(doorstepHandoff: true),
                    onFinished: () => { _pizzaHandoffBusy = false; });
            }
            else if (deliveredByCar)
            {
                CompleteSinglePizzaDelivery(doorstepHandoff: false);
            }
        }

        private void CompleteSinglePizzaDelivery(bool doorstepHandoff)
        {
            if (_activeJob != JobType.PizzaDelivery || _pizzaTargetHouse == null) return;

            _lastPizzaRewardTime = Time.time;
            bool isHot = _pizzaTempCelsius >= 68f;
            int tempBonus = isHot ? 12 : (_pizzaTempCelsius >= 56f ? 5 : 0);
            int doorstepTip = doorstepHandoff ? 15 : 0;
            int timeBonus = Mathf.Clamp(Mathf.RoundToInt(_jobRemainingTime * 0.25f), 0, 22);
            float integrityMult = Mathf.Lerp(0.55f, 1.0f, _pizzaIntegrityPct / 100f);
            int rawReward = Mathf.RoundToInt(((38 + timeBonus + tempBonus + doorstepTip) * integrityMult) * NeighborhoodReputation.GetJobRewardMultiplier());
            int reward = AwardSideJobCashCapped(JobType.PizzaDelivery, rawReward);

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.Data.deliveriesDone++;
            }
            NeighborhoodReputation.AddReputation(doorstepHandoff ? 16 : 12);

            PlayBlip();
            GameFeelAudio.PlayCoinChime();

            Vector3 popPos = _pizzaTargetHouse.FrontDoorWorldPosition + Vector3.up * 1.95f;
            VisualEffectsManager.SpawnFloatingText(popPos, $"+{reward} ₺", new Color(1.0f, 0.86f, 0.26f), scale: 1.15f, duration: 1.25f);

            if (_pizzaCustomerObj != null)
            {
                bool en = LocalizationService.IsEnglish;
                string custLine = doorstepHandoff
                    ? (isHot
                        ? (en ? "Piping hot right to the door! Here's a tip for you!" : "Ooo dumanı üstünde, kapıya kadar zahmet ettin! Al bu da bahşişin!")
                        : (en ? "Thanks for bringing it right to the door!" : "Ayağına sağlık kardeşim, kapıya kadar getirdin!"))
                    : (_pizzaIntegrityPct < 75
                        ? (en ? "Box looks a bit shaken, drive easy next time!" : "Kutu biraz sarsılmış ama yine de sağ olasın!")
                        : (en ? "Smells amazing, thank you!" : "Mis gibi kokuyor, ellerine sağlık!"));
                NpcSpeechBubbleManager.Say(_pizzaCustomerObj.transform, en ? "Neighbor" : "Komşu", custLine, 3.4f, NpcBubbleMood.Friendly, 2.05f);
            }

            if (_pizzaChainIndex < MaxPizzaChain)
            {
                string deliveredFmt = LocalizationService.Tr("job.pizza.delivered", "Pizza teslim edildi! +{0} ₺ ({1}/{2})");
                string tipSuffix = doorstepHandoff
                    ? (LocalizationService.IsEnglish ? " [Doorstep Tip!]" : " [Kapı Bahşişli!]")
                    : string.Empty;
                NotifyToast(string.Format(deliveredFmt, reward, _pizzaChainIndex, MaxPizzaChain) + tipSuffix);
                _pizzaChainIndex++;
                PickNextPizzaHouse(_pizzaTargetHouse);
                OnJobStateChanged?.Invoke();
            }
            else
            {
                string allFmt = LocalizationService.Tr("job.pizza.all_done", "5/5 Pizza vardiyası tamamlandı! +{0} ₺");
                NotifyToast(string.Format(allFmt, reward));
                GameFeelAudio.PlayMilestoneFanfare();
                FinishActiveJobCleanly();
            }
        }

        // =====================================================================
        // B) TAXI (WITH PHYSICAL BOARDING, SEATED CABIN PASSENGER & COMFORT)
        // =====================================================================

        private static readonly string[] TaxiPassengerNamesTr =
        {
            "Emine Teyze", "Kadir Abi", "Merve Hanım", "Tarık Bey", "Sinan Usta", "Zehra Abla"
        };
        private static readonly Color[] TaxiPassengerShirts =
        {
            new Color(0.62f, 0.24f, 0.38f),
            new Color(0.18f, 0.44f, 0.68f),
            new Color(0.16f, 0.54f, 0.46f),
            new Color(0.78f, 0.54f, 0.18f),
            new Color(0.32f, 0.36f, 0.44f),
            new Color(0.54f, 0.22f, 0.20f)
        };

        private bool BeginTaxiJob()
        {
            _activeJob = JobType.Taxi;
            _taxiPassengerAboard = false;
            _taxiBoardingBusy = false;
            _taxiHardCollisions = 0;
            _taxiComfortPct = 100;
            _taxiMidRideComplimentDone = false;
            _taxiRideElapsed = 0f;
            _hasJobTimer = false;

            int personaIdx = UnityEngine.Random.Range(0, TaxiPassengerNamesTr.Length);
            _taxiPassengerName = TaxiPassengerNamesTr[personaIdx];
            _taxiPassengerShirtColor = TaxiPassengerShirts[personaIdx];

            Vector3 playerPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : Vector3.zero;

            Vector3 pickup = TaxiPickupSpots[UnityEngine.Random.Range(0, TaxiPickupSpots.Length)];
            for (int i = 0; i < TaxiPickupSpots.Length; i++)
            {
                Vector3 cand = TaxiPickupSpots[(i + UnityEngine.Random.Range(0, TaxiPickupSpots.Length)) % TaxiPickupSpots.Length];
                if ((cand - playerPos).sqrMagnitude > 900f)
                {
                    pickup = cand;
                    break;
                }
            }

            _taxiPickupPos = pickup;
            EnsureTaxiPassengerInstance();
            if (_taxiPassengerMat != null && _taxiPassengerMat.HasProperty("_BaseColor"))
            {
                _taxiPassengerMat.SetColor("_BaseColor", _taxiPassengerShirtColor);
            }
            if (taxiPassengerObject != null)
            {
                taxiPassengerObject.transform.SetPositionAndRotation(pickup, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                taxiPassengerObject.SetActive(true);
            }
            if (taxiPassengerHumanoid != null)
            {
                taxiPassengerHumanoid.SetLocomotion(0f, true, 0f);
                taxiPassengerHumanoid.PlayWave();
            }
            _taxiWaveTimer = 2.0f;

            SetJobWaypoint(pickup, 5.5f);
            OurWorld.World.IslandTaxiSystem.EnsureInstance().OnPlayerStartedTaxiJob();
            RefreshJobHudText();
            PlayBlip();
            NotifyToast(LocalizationService.Tr("job.taxi.started", "Taksi çağrısı alındı! Bekleyen yolcuya sür."));
            OnJobStateChanged?.Invoke();
            return true;
        }

        private void EnsureTaxiPassengerInstance()
        {
            if (taxiPassengerObject != null) return;

            taxiPassengerObject = new GameObject("TaxiPassenger_Runtime");
            taxiPassengerObject.transform.SetParent(transform, false);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(lit);
            _taxiPassengerMat = mat;
            taxiPassengerHumanoid = ProceduralHumanoid.Build(taxiPassengerObject.transform, mat, mat, mat, mat, mat, 1.75f);
        }

        private void HandleVehicleCollisionImpulse(SedanVehicleController veh, float impulse)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || !mode.IsDriving || mode.CurrentVehicle != veh) return;

            if (_activeJob == JobType.PizzaDelivery && impulse > 5800f)
            {
                _pizzaIntegrityPct = Mathf.Max(40, _pizzaIntegrityPct - 15);
                GameFeelAudio.PlayHeavyCrateThud();
                bool enP = LocalizationService.IsEnglish;
                NotifyToast(enP
                    ? $"Pizza box jostled in crash! (Condition: {_pizzaIntegrityPct}%)"
                    : $"Sert darbe! Bagajdaki pizza kutusu sarsıldı (Sağlamlık: %{_pizzaIntegrityPct})");
                RefreshJobHudText();
                OnJobStateChanged?.Invoke();
                return;
            }

            if (_activeJob != JobType.Taxi || !_taxiPassengerAboard) return;

            if (impulse > 6000f)
            {
                _taxiHardCollisions++;
                _taxiComfortPct = Mathf.Max(25, _taxiComfortPct - 15);
                bool en = LocalizationService.IsEnglish;
                string panicLine = _taxiHardCollisions == 1
                    ? (en ? "Whoa easy driver, watch the traffic!" : "Aman usta yavaş, yüreğim ağzıma geldi!")
                    : (en ? "Careful!! My bags just flew off the seat!" : "Dikkat et kaptan, koltuktaki poşetler devrildi!");
                NpcSpeechBubbleManager.Say(veh.transform, _taxiPassengerName, panicLine, 3.2f, NpcBubbleMood.Alert, 1.85f);
                NotifyToast(LocalizationService.Tr("job.taxi.collision", "Sert çarpışma! Yolcu sarsıldı (-%10 ücret)"));
                RefreshJobHudText();
                OnJobStateChanged?.Invoke();
            }
        }

        private void UpdateTaxiJob(float dt)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (!_taxiPassengerAboard)
            {
                if (_taxiBoardingBusy) return;

                if (taxiPassengerObject != null && taxiPassengerObject.activeSelf)
                {
                    Vector3 toCar = mode.ActiveWorldPosition - taxiPassengerObject.transform.position;
                    toCar.y = 0f;
                    if (toCar.sqrMagnitude > 0.2f)
                    {
                        taxiPassengerObject.transform.rotation = Quaternion.Slerp(
                            taxiPassengerObject.transform.rotation,
                            Quaternion.LookRotation(toCar.normalized, Vector3.up),
                            dt * 5f);
                    }

                    _taxiWaveTimer -= dt;
                    if (_taxiWaveTimer <= 0f)
                    {
                        _taxiWaveTimer = 2.6f;
                        if (taxiPassengerHumanoid != null)
                        {
                            taxiPassengerHumanoid.PlayWave();
                        }
                    }
                }

                RefreshJobHudText();

                if (mode.IsDriving && mode.CurrentVehicle != null)
                {
                    SedanVehicleController car = mode.CurrentVehicle;
                    VehicleDamageSystem dmg = car.GetComponent<VehicleDamageSystem>();
                    bool carUnusable = (dmg != null && dmg.IsStalled) || car.Fuel <= 0.01f || Vector3.Dot(car.transform.up, Vector3.up) < 0.5f;
                    if (carUnusable && Time.time - _lastTaxiWarningTime > 6f)
                    {
                        _lastTaxiWarningTime = Time.time;
                        bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
                        if (dmg != null && dmg.IsStalled)
                            NotifyToast(isEn ? "Vehicle stalled — repair at the Auto Service or ATM, or switch cars!" : "Araç ağır hasarlı — Oto Servis'te veya ATM'den onar ya da başka bir araca bin!");
                        else if (car.Fuel <= 0.01f)
                            NotifyToast(isEn ? "Out of fuel — refuel at a gas pump or switch cars!" : "Yakıt bitti — Seyyid Kutup benzin pompasından yakıt al ya da başka bir araca bin!");
                        else
                            NotifyToast(isEn ? "Vehicle flipped — step out and switch cars." : "Araç devrilmiş — inip başka bir araca geçebilirsin.");
                    }

                    Vector3 diff = car.transform.position - _taxiPickupPos;
                    diff.y = 0f;
                    if (!carUnusable && diff.magnitude <= 6.5f && car.SpeedKmh < 5.5f)
                    {
                        _taxiBoardRoutine = StartCoroutine(BoardTaxiPassengerRoutine(car));
                    }
                }
            }
            else
            {
                // Keep seated passenger synced if player switched vehicles mid-trip
                SedanVehicleController currentCar = mode.IsDriving ? mode.CurrentVehicle : null;
                if (currentCar != null && _taxiSeatedVehicle != currentCar)
                {
                    if (_taxiSeatedVehicle != null) _taxiSeatedVehicle.SetPassengerSeated(false);
                    _taxiSeatedVehicle = currentCar;
                    _taxiSeatedVehicle.SetPassengerSeated(true, _taxiPassengerShirtColor);
                }

                _taxiRideElapsed += dt;
                if (!_taxiMidRideComplimentDone && _taxiRideElapsed >= 9.0f && _taxiHardCollisions == 0 && currentCar != null && currentCar.SpeedKmh >= 38f)
                {
                    _taxiMidRideComplimentDone = true;
                    bool en = LocalizationService.IsEnglish;
                    NpcSpeechBubbleManager.Say(
                        currentCar.transform,
                        _taxiPassengerName,
                        en ? "Smooth driving! You really know Kuzeyyaka's streets." : "Maşallah usta, araba yağ gibi akıyor, şoförlüğün on numaraymış!",
                        3.5f,
                        NpcBubbleMood.Friendly,
                        1.85f);
                }

                RefreshJobHudText();

                if (mode.IsDriving && mode.CurrentVehicle != null)
                {
                    Vector3 diff = mode.CurrentVehicle.transform.position - _taxiCurrentDest.WorldPos;
                    diff.y = 0f;
                    if (diff.magnitude <= 6.5f && mode.CurrentVehicle.SpeedKmh < 5.0f)
                    {
                        SedanVehicleController dropCar = mode.CurrentVehicle;
                        float tripDist = Vector3.Distance(_taxiPickupPos, _taxiCurrentDest.WorldPos) * 1.25f;
                        int baseFare = Mathf.Max(14, Mathf.RoundToInt(tripDist / 9.5f));
                        int finalFare;
                        if (_taxiHardCollisions == 0)
                        {
                            finalFare = baseFare + 16; // Smooth comfort tip!
                        }
                        else
                        {
                            float mult = Mathf.Max(0.25f, 1f - 0.10f * _taxiHardCollisions);
                            finalFare = Mathf.Max(6, Mathf.RoundToInt(baseFare * mult));
                        }

                        var taxiSystem = OurWorld.World.IslandTaxiSystem.Instance;
                        if (taxiSystem != null && taxiSystem.Meter.Active)
                            finalFare = taxiSystem.QuoteCompletedFare();
                        finalFare = Mathf.RoundToInt(finalFare * NeighborhoodReputation.GetJobRewardMultiplier());
                        finalFare = AwardSideJobCashCapped(JobType.Taxi, finalFare);
                        string taxiShiftSummary = taxiSystem != null && taxiSystem.Meter.Active ? taxiSystem.CompleteMeter(finalFare) : string.Empty;

                        if (SaveManager.Instance != null)
                        {
                            SaveManager.Instance.Data.taxiFaresDone++;
                        }
                        NeighborhoodReputation.AddReputation(18);

                        GameFeelAudio.PlayCarDoorOpenAndClose();
                        GameFeelAudio.PlayCoinChime();
                        dropCar.SetPassengerSeated(false);
                        _taxiSeatedVehicle = null;

                        Vector3 exitSidewalk = dropCar.transform.position + dropCar.transform.right * 1.85f;
                        if (Physics.Raycast(exitSidewalk + Vector3.up * 1.5f, Vector3.down, out RaycastHit gHit, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            exitSidewalk.y = gHit.point.y + 0.04f;
                        }
                        else
                        {
                            exitSidewalk = dropCar.GetSafeExitPosition();
                        }

                        VisualEffectsManager.SpawnFloatingText(
                            dropCar.transform.position + Vector3.up * 1.95f,
                            $"+{finalFare} ₺",
                            new Color(1.0f, 0.86f, 0.26f),
                            scale: 1.18f,
                            duration: 1.35f);

                        StartCoroutine(ShowDropoffPassengerBriefRoutine(exitSidewalk, dropCar.transform.right, _taxiHardCollisions == 0));

                        string fareFmt = _taxiHardCollisions == 0
                            ? LocalizationService.Tr("job.taxi.done_bonus", "Yolcu indirildi! Temiz sürüş bonusu ile +{0} ₺")
                            : LocalizationService.Tr("job.taxi.done", "Yolcu indirildi! +{0} ₺");
                        NotifyToast(string.IsNullOrEmpty(taxiShiftSummary) ? string.Format(fareFmt, finalFare) : taxiShiftSummary);
                        FinishActiveJobCleanly(keepPassengerBrief: true);
                    }
                }
            }
        }

        private IEnumerator BoardTaxiPassengerRoutine(SedanVehicleController car)
        {
            _taxiBoardingBusy = true;

            // Pick destination sufficiently far from pickup
            TaxiDestination bestDest = TaxiDestinations[0];
            int startIdx = UnityEngine.Random.Range(0, TaxiDestinations.Length);
            for (int i = 0; i < TaxiDestinations.Length; i++)
            {
                TaxiDestination cand = TaxiDestinations[(startIdx + i) % TaxiDestinations.Length];
                if ((cand.WorldPos - _taxiPickupPos).sqrMagnitude > 1225f)
                {
                    bestDest = cand;
                    break;
                }
            }
            _taxiCurrentDest = bestDest;
            string destName = LocalizationService.Tr(_taxiCurrentDest.NameKey, _taxiCurrentDest.FallbackTr);

            // Physical walk toward the passenger door (~0.75 s max so it feels crisp & alive!)
            if (taxiPassengerObject != null && taxiPassengerObject.activeSelf && car != null)
            {
                float walkTimer = 0f;
                while (walkTimer < 0.78f && _activeJob == JobType.Taxi && car != null)
                {
                    walkTimer += Time.deltaTime;
                    Vector3 doorWorld = car.transform.position + car.transform.right * 1.38f;
                    doorWorld.y = taxiPassengerObject.transform.position.y;
                    Vector3 delta = doorWorld - taxiPassengerObject.transform.position;
                    delta.y = 0f;
                    float rem = delta.magnitude;
                    if (rem <= 0.35f) break;

                    Vector3 dir = delta / rem;
                    taxiPassengerObject.transform.rotation = Quaternion.Slerp(
                        taxiPassengerObject.transform.rotation,
                        Quaternion.LookRotation(dir, Vector3.up),
                        Time.deltaTime * 12f);
                    float stepSpd = Mathf.Min(3.4f, rem * 4.6f);
                    taxiPassengerObject.transform.position += dir * (stepSpd * Time.deltaTime);
                    taxiPassengerHumanoid?.SetLocomotion(stepSpd, true, 0f, dir);
                    yield return null;
                }
                taxiPassengerHumanoid?.SetLocomotion(0f, true, 0f);
            }

            if (_activeJob != JobType.Taxi)
            {
                _taxiBoardingBusy = false;
                _taxiBoardRoutine = null;
                yield break;
            }

            if (taxiPassengerObject != null)
            {
                taxiPassengerObject.SetActive(false);
            }

            GameFeelAudio.PlayCarDoorOpenAndClose();
            if (car != null)
            {
                _taxiSeatedVehicle = car;
                car.SetPassengerSeated(true, _taxiPassengerShirtColor);
                bool en = LocalizationService.IsEnglish;
                string greet = en
                    ? $"Hello driver! To {destName}, please."
                    : $"Selam usta! {destName} tarafına geçelim lütfen.";
                NpcSpeechBubbleManager.Say(car.transform, _taxiPassengerName, greet, 3.6f, NpcBubbleMood.Friendly, 1.85f);
            }

            _taxiPassengerAboard = true;
            if (car != null) OurWorld.World.IslandTaxiSystem.Instance?.BeginMeter(car, _taxiCurrentDest.WorldPos);
            _taxiBoardingBusy = false;
            _taxiBoardRoutine = null;
            _taxiHardCollisions = 0;
            _taxiComfortPct = 100;
            _taxiRideElapsed = 0f;
            _taxiMidRideComplimentDone = false;

            SetJobWaypoint(_taxiCurrentDest.WorldPos, 6.0f);
            RefreshJobHudText();
            PlayBlip();
            string aboardFmt = LocalizationService.Tr("job.taxi.picked_up", "Yolcu bindi! Hedef: {0}");
            NotifyToast(string.Format(aboardFmt, destName));
            OnJobStateChanged?.Invoke();
        }

        private IEnumerator ShowDropoffPassengerBriefRoutine(Vector3 sidewalkPos, Vector3 walkAwayDir, bool cleanRide)
        {
            if (taxiPassengerObject == null) yield break;
            Vector3 flatAway = new Vector3(walkAwayDir.x, 0f, walkAwayDir.z);
            if (flatAway.sqrMagnitude < 0.01f) flatAway = Vector3.right;
            flatAway.Normalize();

            taxiPassengerObject.transform.SetPositionAndRotation(sidewalkPos, Quaternion.LookRotation(flatAway, Vector3.up));
            taxiPassengerObject.SetActive(true);

            bool en = LocalizationService.IsEnglish;
            string thanks = cleanRide
                ? (en ? "Have a blessed shift driver, thank you!" : "Hayırlı işler usta, eline koluna sağlık!")
                : (en ? "Made it in one piece, thanks!" : "Neyse sağ salim vardık, kolay gelsin!");
            NpcSpeechBubbleManager.Say(taxiPassengerObject.transform, _taxiPassengerName, thanks, 3.2f, NpcBubbleMood.Friendly, 2.05f);

            // Walk 2 natural steps onto the sidewalk, then turn & wave goodbye!
            float t = 0f;
            while (t < 0.65f && _activeJob != JobType.Taxi && taxiPassengerObject != null)
            {
                t += Time.deltaTime;
                taxiPassengerObject.transform.position += flatAway * (1.55f * Time.deltaTime);
                taxiPassengerHumanoid?.SetLocomotion(1.55f, true, 0f, flatAway);
                yield return null;
            }
            if (_activeJob != JobType.Taxi && taxiPassengerObject != null)
            {
                taxiPassengerObject.transform.rotation = Quaternion.LookRotation(-flatAway, Vector3.up);
                taxiPassengerHumanoid?.SetLocomotion(0f, true, 0f);
                taxiPassengerHumanoid?.PlayWave();
            }

            yield return new WaitForSeconds(2.1f);
            if (_activeJob != JobType.Taxi && taxiPassengerObject != null)
            {
                taxiPassengerObject.SetActive(false);
            }
        }

        // =====================================================================
        // C) STREET CLEANUP (GROUNDED REALISTIC SIDEWALK LITTER + TONGS & SACK)
        // =====================================================================

        private bool BeginStreetCleanupJob()
        {
            _activeJob = JobType.StreetCleanup;
            _litterCollected = 0;

            int zoneIdx = UnityEngine.Random.Range(0, LitterDistrictZones.Length);
            if (LitterDistrictZones.Length > 1 && zoneIdx == _lastLitterZoneIndex)
            {
                zoneIdx = (zoneIdx + 1) % LitterDistrictZones.Length;
            }
            _lastLitterZoneIndex = zoneIdx;
            Vector3[] activePoints = LitterDistrictZones[zoneIdx];

            _litterTotal = activePoints.Length;
            _hasJobTimer = true;
            _jobRemainingTime = 240f;

            for (int i = 0; i < activePoints.Length; i++)
            {
                Vector3 pos = activePoints[i] + new Vector3(UnityEngine.Random.Range(-0.8f, 0.8f), 0f, UnityEngine.Random.Range(-0.8f, 0.8f));
                if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out RaycastHit gHit, 3.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    pos.y = gHit.point.y + 0.01f;
                }
                LitterPickup item = CreateLitterItem(pos, i);
                _spawnedLitter.Add(item);
            }

            UpdateNearestLitterWaypoint();
            RefreshJobHudText();
            PlayBlip();
            NotifyToast(LocalizationService.Tr("job.cleanup.started", "Sokak Temizliği başladı! Meydan ve caddedeki 10 çöpü topla."));
            OnJobStateChanged?.Invoke();
            return true;
        }

        private LitterPickup CreateLitterItem(Vector3 worldPos, int index)
        {
            GameObject root = new GameObject($"LitterItem_{index + 1:00}");
            root.transform.SetParent(transform, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            if (_litterGroundRingMat == null && lit != null)
            {
                _litterGroundRingMat = new Material(lit);
                Color ringCol = new Color(0.18f, 0.86f, 0.72f, 1f);
                if (_litterGroundRingMat.HasProperty("_BaseColor")) _litterGroundRingMat.SetColor("_BaseColor", ringCol);
                if (_litterGroundRingMat.HasProperty("_EmissionColor"))
                {
                    _litterGroundRingMat.EnableKeyword("_EMISSION");
                    _litterGroundRingMat.SetColor("_EmissionColor", ringCol * 1.25f);
                }
            }
            if (_litterTrashSackMat == null && lit != null)
            {
                _litterTrashSackMat = new Material(lit);
                if (_litterTrashSackMat.HasProperty("_BaseColor")) _litterTrashSackMat.SetColor("_BaseColor", new Color(0.12f, 0.14f, 0.17f));
                if (_litterTrashSackMat.HasProperty("_Smoothness")) _litterTrashSackMat.SetFloat("_Smoothness", 0.58f);
            }

            int variant = index % 3;
            string litterKit = variant == 0 ? "Prop_TrashLitterBag" : variant == 1 ? "Prop_CrushedCan" : "Prop_CardboardCarton";
            GameObject modelTrash = OurWorld.World.WorldKit.Place(litterKit, root.transform, Vector3.zero, (index * 47f) % 360f)
                ?? (variant == 0
                    ? OurWorldModelLibrary.InstantiateModel("OW_TrashBag", root.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.68f, removeColliders: true)
                    : null);

            if (modelTrash == null)
            {
                if (variant == 0)
                {
                    // Realistic knotted black sidewalk trash pouch resting flush on pavement
                    GameObject pouch = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    pouch.name = "TrashPouch";
                    pouch.transform.SetParent(root.transform, false);
                    pouch.transform.localPosition = new Vector3(0f, 0.11f, 0f);
                    pouch.transform.localScale = new Vector3(0.28f, 0.22f, 0.26f);
                    Destroy(pouch.GetComponent<Collider>());
                    Renderer pr = pouch.GetComponent<Renderer>();
                    if (pr != null && _litterTrashSackMat != null) pr.sharedMaterial = _litterTrashSackMat;
                }
                else if (variant == 1)
                {
                    // Crushed beverage can lying naturally on its side on pavement
                    GameObject can = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    can.name = "CrushedCan";
                    can.transform.SetParent(root.transform, false);
                    can.transform.localPosition = new Vector3(0f, 0.055f, 0f);
                    can.transform.localRotation = Quaternion.Euler(88f, 18f, 12f);
                    can.transform.localScale = new Vector3(0.11f, 0.11f, 0.085f);
                    Destroy(can.GetComponent<Collider>());
                    Renderer cr = can.GetComponent<Renderer>();
                    if (cr != null && litterCanMaterial != null) cr.sharedMaterial = litterCanMaterial;
                }
                else
                {
                    // Flattened cardboard takeout carton resting flat on pavement
                    GameObject carton = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    carton.name = "FlattenedCarton";
                    carton.transform.SetParent(root.transform, false);
                    carton.transform.localPosition = new Vector3(0f, 0.045f, 0f);
                    carton.transform.localRotation = Quaternion.Euler(3f, 24f, -4f);
                    carton.transform.localScale = new Vector3(0.30f, 0.075f, 0.24f);
                    Destroy(carton.GetComponent<Collider>());
                    Renderer bxr = carton.GetComponent<Renderer>();
                    if (bxr != null && litterBoxMaterial != null) bxr.sharedMaterial = litterBoxMaterial;
                }
            }

            // Subtle flat pavement ring so grounded realistic trash stays readable from down the street
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "GroundMarkerDisc";
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            ring.transform.localScale = new Vector3(0.62f, 0.012f, 0.62f);
            Destroy(ring.GetComponent<Collider>());
            Renderer rr = ring.GetComponent<Renderer>();
            if (rr != null)
            {
                if (_litterGroundRingMat != null) rr.sharedMaterial = _litterGroundRingMat;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            SphereCollider sc = root.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 1.20f;

            LitterPickup pickup = root.AddComponent<LitterPickup>();
            pickup.Initialize(this, ring.transform);
            return pickup;
        }

        public void NotifyLitterCollected(LitterPickup pickup)
        {
            if (_activeJob != JobType.StreetCleanup || pickup == null) return;
            if (!_awardedLitter.Add(pickup)) return;

            _litterCollected++;
            PlayBlip();
            GameFeelAudio.PlayCoinChime();

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.Data.litterCollectedCount++;
            }
            int granted = AwardSideJobCashCapped(JobType.StreetCleanup, 5);
            if (granted > 0)
            {
                VisualEffectsManager.SpawnFloatingText(
                    pickup.transform.position + Vector3.up * 0.85f,
                    $"+{granted} ₺",
                    new Color(0.24f, 0.94f, 0.76f),
                    scale: 0.95f,
                    duration: 0.95f);
            }

            if (_litterCollected >= _litterTotal)
            {
                NeighborhoodReputation.AddReputation(15);
                NotifyToast(LocalizationService.Tr("job.cleanup.done", "Sokaklar tertemiz! 10/10 çöp toplandı."));
                GameFeelAudio.PlayMilestoneFanfare();
                FinishActiveJobCleanly();
            }
            else
            {
                UpdateNearestLitterWaypoint();
                RefreshJobHudText();
                OnJobStateChanged?.Invoke();
            }
        }

        private void UpdateNearestLitterWaypoint()
        {
            Vector3 playerPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : Vector3.zero;

            LitterPickup nearest = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _spawnedLitter.Count; i++)
            {
                LitterPickup item = _spawnedLitter[i];
                if (item == null || item.IsCollected) continue;
                float dSq = (item.transform.position - playerPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = item;
                }
            }

            if (nearest != null)
            {
                SetJobWaypoint(nearest.transform.position, 2.2f);
            }
        }

        // =====================================================================
        // D) HOUSE PAINTING JOB
        // =====================================================================

        private bool BeginHousePaintingJob()
        {
            if (_allHouses == null || _allHouses.Length == 0)
            {
                _allHouses = FindObjectsByType<PaintableHouse>(FindObjectsInactive.Include);
            }
            if (_allHouses == null || _allHouses.Length == 0) return false;

            _activeJob = JobType.HousePainting;
            _hasJobTimer = false;
            Vector3 playerPos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            PaintableHouse chosenHouse = _allHouses[UnityEngine.Random.Range(0, _allHouses.Length)];
            for (int attempt = 0; attempt < 16; attempt++)
            {
                PaintableHouse cand = _allHouses[UnityEngine.Random.Range(0, _allHouses.Length)];
                if (cand != null && (cand.FrontDoorWorldPosition - playerPos).sqrMagnitude >= 2500f)
                {
                    chosenHouse = cand;
                    break;
                }
            }
            _targetPaintHouse = chosenHouse;

            Color[] swatches = PaintPalettePanel.DefaultSwatchColors;
            int chosenSwatch = UnityEngine.Random.Range(0, swatches.Length);
            for (int i = 0; i < swatches.Length; i++)
            {
                int idx = (chosenSwatch + i) % swatches.Length;
                if (!ColorsApproxEqual(_targetPaintHouse.CurrentColor, swatches[idx]))
                {
                    chosenSwatch = idx;
                    break;
                }
            }

            _targetPaintSwatchIndex = chosenSwatch;
            SetJobWaypoint(_targetPaintHouse.FrontDoorWorldPosition, 3.2f);
            RefreshJobHudText();
            PlayBlip();

            string colorName = GetLocalizedColorName(_targetPaintSwatchIndex);
            string startFmt = LocalizationService.Tr("job.paint.started", "Ev Boyama İşi: {0} evini {1} rengine boya.");
            NotifyToast(string.Format(startFmt, _targetPaintHouse.DisplayName, colorName));
            OnJobStateChanged?.Invoke();
            return true;
        }

        private void HandleAnyHousePainted(PaintableHouse house, Color appliedColor)
        {
            if (_activeJob != JobType.HousePainting || house == null || house != _targetPaintHouse)
            {
                return;
            }

            Color[] swatches = PaintPalettePanel.DefaultSwatchColors;
            if (_targetPaintSwatchIndex >= 0 && _targetPaintSwatchIndex < swatches.Length)
            {
                Color expected = swatches[_targetPaintSwatchIndex];
                if (ColorsApproxEqual(appliedColor, expected))
                {
                    int granted = AwardSideJobCashCapped(JobType.HousePainting, 60);
                    NeighborhoodReputation.AddReputation(15);
                    PlayBlip();
                    GameFeelAudio.PlayCoinChime();
                    VisualEffectsManager.SpawnFloatingText(
                        house.FrontDoorWorldPosition + Vector3.up * 2.1f,
                        $"+{granted} ₺",
                        new Color(1.0f, 0.86f, 0.26f),
                        scale: 1.18f,
                        duration: 1.35f);
                    bool en = LocalizationService.IsEnglish;
                    NpcSpeechBubbleManager.Say(
                        house.transform,
                        en ? "Homeowner" : "Ev Sahibi",
                        en ? "Gorgeous brushwork! The whole facade shines now!" : "Ellerine kollarına sağlık usta, evin cephesi resmen yenilendi!",
                        3.8f,
                        NpcBubbleMood.Friendly,
                        2.6f);
                    string paintFmt = en
                        ? "Great paintwork! House painted in requested color (+{0} ₺)"
                        : "Harika işçilik! Ev istenen renge boyandı (+{0} ₺)";
                    NotifyToast(string.Format(paintFmt, granted));
                    FinishActiveJobCleanly();
                }
                else
                {
                    string colorName = GetLocalizedColorName(_targetPaintSwatchIndex);
                    string wrongFmt = LocalizationService.Tr("job.paint.wrong_color", "Ev sahibi {0} rengini istemişti! Tekrar boyayabilirsin.");
                    NotifyToast(string.Format(wrongFmt, colorName));
                }
            }
        }

        private static bool ColorsApproxEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.09f;
        }

        // =====================================================================
        // UPDATE & HELPERS
        // =====================================================================

        private void Update()
        {
            if (!HasActiveJob) return;

            float dt = Time.deltaTime;
            if (_hasJobTimer)
            {
                _jobRemainingTime -= dt;
                if (_jobRemainingTime <= 0f)
                {
                    _jobRemainingTime = 0f;
                    string failMsg = _activeJob == JobType.PizzaDelivery
                        ? LocalizationService.Tr("job.pizza.failed", "Süre doldu! Pizza teslimatı başarısız.")
                        : LocalizationService.Tr("job.cleanup.timeout", "Süre doldu! Sokak temizliği sona erdi.");
                    NotifyToast(failMsg);
                    FinishActiveJobCleanly();
                    return;
                }
            }

            switch (_activeJob)
            {
                case JobType.PizzaDelivery:
                    UpdatePizzaJob();
                    break;
                case JobType.Taxi:
                    UpdateTaxiJob(dt);
                    break;
                case JobType.StreetCleanup:
                    UpdateNearestLitterWaypoint();
                    break;
            }
        }

        private void SetJobWaypoint(Vector3 worldPos, float radius)
        {
            _hasJobWaypoint = true;
            _jobWaypointPos = worldPos;
            if (jobBeacon != null)
            {
                jobBeacon.SetTarget(worldPos, radius);
            }
        }

        private void FinishActiveJobCleanly(bool keepPassengerBrief = false)
        {
            if (_taxiBoardRoutine != null)
            {
                StopCoroutine(_taxiBoardRoutine);
                _taxiBoardRoutine = null;
            }
            if (jobBeacon != null)
            {
                jobBeacon.SetVisible(false);
            }
            if (!keepPassengerBrief && taxiPassengerObject != null)
            {
                taxiPassengerObject.SetActive(false);
            }
            if (_pizzaCustomerObj != null)
            {
                _pizzaCustomerObj.SetActive(false);
            }
            if (_carriedPizzaBoxVisual != null)
            {
                _carriedPizzaBoxVisual.SetActive(false);
            }
            if (_cargoTaggedVehicle != null)
            {
                _cargoTaggedVehicle.SetTrunkCargoLoaded(false);
                _cargoTaggedVehicle = null;
            }
            if (_taxiSeatedVehicle != null)
            {
                _taxiSeatedVehicle.SetPassengerSeated(false);
                _taxiSeatedVehicle = null;
            }
            OurWorld.World.IslandTaxiSystem.Instance?.OnPlayerEndedTaxiJob();
            for (int i = 0; i < _spawnedLitter.Count; i++)
            {
                if (_spawnedLitter[i] != null)
                {
                    Destroy(_spawnedLitter[i].gameObject);
                }
            }
            _spawnedLitter.Clear();
            _awardedLitter.Clear();

            _activeJob = JobType.None;
            _currentJobHudText = string.Empty;
            _hasJobTimer = false;
            _jobRemainingTime = 0f;
            _hasJobWaypoint = false;
            _pizzaTargetHouse = null;
            _pizzaHandoffBusy = false;
            _targetPaintHouse = null;
            _targetPaintSwatchIndex = -1;
            _taxiPassengerAboard = false;
            _taxiBoardingBusy = false;

            OnJobStateChanged?.Invoke();
        }

        private void RefreshJobHudText()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            bool inCar = mode != null && mode.IsDriving;
            bool en = LocalizationService.IsEnglish;

            switch (_activeJob)
            {
                case JobType.PizzaDelivery:
                {
                    string houseName = _pizzaTargetHouse != null ? _pizzaTargetHouse.DisplayName : "";
                    int deg = Mathf.RoundToInt(_pizzaTempCelsius);
                    string fmt = inCar
                        ? LocalizationService.Tr("job.hud.pizza_drive", "İŞ: Pizza ({0}/{1}) — {2} kapısında dur")
                        : LocalizationService.Tr("job.hud.pizza_enter_car", "İŞ: Pizza ({0}/{1}) — Bir arabaya bin ({2})");
                    string tempBadge = en ? $" [{deg}°C]" : $" [{deg}°C]";
                    _currentJobHudText = string.Format(fmt, _pizzaChainIndex, MaxPizzaChain, houseName) + tempBadge;
                    break;
                }
                case JobType.Taxi:
                {
                    if (!_taxiPassengerAboard)
                    {
                        _currentJobHudText = inCar
                            ? LocalizationService.Tr("job.hud.taxi_pickup", "İŞ: Taksi — El sallayan yolcunun yanında dur")
                            : LocalizationService.Tr("job.hud.taxi_enter_car", "İŞ: Taksi — Bir arabaya bin ve yolcuyu al");
                    }
                    else
                    {
                        string dest = LocalizationService.Tr(_taxiCurrentDest.NameKey, _taxiCurrentDest.FallbackTr);
                        string fmt = LocalizationService.Tr("job.hud.taxi_dropoff", "İŞ: Taksi — Yolcuyu {0} noktasına bırak");
                        string comfortTag = en ? $" [Comfort {_taxiComfortPct}%]" : $" [Konfor %{_taxiComfortPct}]";
                        _currentJobHudText = string.Format(fmt, dest) + comfortTag;
                        var meterSys = OurWorld.World.IslandTaxiSystem.Instance;
                        if (meterSys != null && meterSys.Meter.Active && !string.IsNullOrEmpty(meterSys.MeterText))
                            _currentJobHudText += "\n" + meterSys.MeterText;
                    }
                    break;
                }
                case JobType.StreetCleanup:
                {
                    string fmt = LocalizationService.Tr("job.hud.cleanup", "İŞ: Sokak Temizliği — Çöpleri topla ({0}/{1})");
                    _currentJobHudText = string.Format(fmt, _litterCollected, _litterTotal);
                    break;
                }
                case JobType.HousePainting:
                {
                    string houseName = _targetPaintHouse != null ? _targetPaintHouse.DisplayName : "";
                    string colorName = GetLocalizedColorName(_targetPaintSwatchIndex);
                    string fmt = LocalizationService.Tr("job.hud.paint", "İŞ: Ev Boyama — {0} evini {1} rengine boya");
                    _currentJobHudText = string.Format(fmt, houseName, colorName);
                    break;
                }
                default:
                    _currentJobHudText = string.Empty;
                    break;
            }
        }

        // =====================================================================
        // ANTI-INFINITE-MONEY QUOTA WINDOW (PERSISTED IN SAVEDATA)
        // =====================================================================
        private static void EnsureQuotaWindowCurrent(SaveData d)
        {
            if (d == null) return;
            if (d.sideJobWindowStartPlaySec < 0f ||
                (d.totalPlayTimeSeconds - d.sideJobWindowStartPlaySec) >= SideJobQuotaWindowPlaySec)
            {
                d.sideJobWindowStartPlaySec = d.totalPlayTimeSeconds;
                d.sideJobWindowEarnedTl = 0;
                d.pizzaShiftsInWindow = 0;
                d.taxiShiftsInWindow = 0;
                d.cleanupShiftsInWindow = 0;
                d.paintShiftsInWindow = 0;
            }
        }

        private static int GetShiftsForJob(SaveData d, JobType type)
        {
            if (d == null) return 0;
            switch (type)
            {
                case JobType.PizzaDelivery:  return d.pizzaShiftsInWindow;
                case JobType.Taxi:           return d.taxiShiftsInWindow;
                case JobType.StreetCleanup:  return d.cleanupShiftsInWindow;
                case JobType.HousePainting:  return d.paintShiftsInWindow;
                default:                     return 0;
            }
        }

        private static void IncrementShiftsForJob(SaveData d, JobType type)
        {
            if (d == null) return;
            switch (type)
            {
                case JobType.PizzaDelivery:  d.pizzaShiftsInWindow++; break;
                case JobType.Taxi:           d.taxiShiftsInWindow++; break;
                case JobType.StreetCleanup:  d.cleanupShiftsInWindow++; break;
                case JobType.HousePainting:  d.paintShiftsInWindow++; break;
            }
        }

        private static bool CanStartSideJobWithinQuota(JobType type, out int waitSeconds, out bool totalCapHit)
        {
            waitSeconds = 0;
            totalCapHit = false;
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return true;

            SaveData d = sm.Data;
            EnsureQuotaWindowCurrent(d);

            float elapsed = Mathf.Max(0f, d.totalPlayTimeSeconds - d.sideJobWindowStartPlaySec);
            int remainingSec = Mathf.Max(15, Mathf.CeilToInt(SideJobQuotaWindowPlaySec - elapsed));

            if (d.sideJobWindowEarnedTl >= MaxSideJobCashInWindowTl)
            {
                waitSeconds = remainingSec;
                totalCapHit = true;
                return false;
            }

            if (GetShiftsForJob(d, type) >= MaxShiftsPerJobInWindow)
            {
                waitSeconds = remainingSec;
                return false;
            }

            return true;
        }

        private int AwardSideJobCashCapped(JobType type, int rawAmount)
        {
            if (rawAmount <= 0) return 0;
            string careerId = CareerIdFor(type);
            int careerBase = rawAmount;
            rawAmount = Mathf.Max(1, Mathf.RoundToInt(rawAmount * OurWorld.World.ProgressionGoals.JobPayMult * OurWorld.World.CareerSystem.PayMult(careerId)));
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return rawAmount;

            SaveData d = sm.Data;
            EnsureQuotaWindowCurrent(d);

            if (!_currentShiftCountedInQuota)
            {
                _currentShiftCountedInQuota = true;
                IncrementShiftsForJob(d, type);
            }

            int shiftIdx = GetShiftsForJob(d, type); // 1, 2, or 3
            float dimMult = shiftIdx >= MaxShiftsPerJobInWindow ? 0.65f : 1.0f;
            int scaled = Mathf.Max(1, Mathf.RoundToInt(rawAmount * dimMult));
            int headroom = Mathf.Max(0, MaxSideJobCashInWindowTl - d.sideJobWindowEarnedTl);
            int granted = Mathf.Min(scaled, headroom);

            if (granted > 0)
            {
                d.sideJobWindowEarnedTl += granted;
                sm.AddMoney(granted);
                OurWorld.World.CareerSystem.AddXp(careerId, careerBase);
            }
            else
            {
                sm.Save();
            }

            return granted;
        }

        private static string CareerIdFor(JobType type)
        {
            switch (type)
            {
                case JobType.PizzaDelivery: return OurWorld.World.CareerSystem.Pizza;
                case JobType.Taxi: return OurWorld.World.CareerSystem.Taxi;
                case JobType.StreetCleanup: return OurWorld.World.CareerSystem.Cleanup;
                default: return OurWorld.World.CareerSystem.Paint;
            }
        }

        private static void NotifyToast(string msg)
        {
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(msg);
            }
        }
    }
}
