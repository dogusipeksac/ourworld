using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Jobs;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OurWorld.Player
{
    public enum ControlMode
    {
        OnFoot,
        Driving,
        Seated,
        Cycling,
        Tennis,
        ArenaSport
    }

    /// <summary>
    /// Coordinates On-Foot <-> Driving <-> Seated mode transitions, vehicle key checks,
    /// multi-car driving, doors, sitting on furniture/benches, house painting, side jobs,
    /// shops, beds, fuel pumps, vending machines, modal input locks, and save/load state restoration.
    /// </summary>
    public partial class PlayerModeController : MonoBehaviour
    {
        public static PlayerModeController Instance { get; private set; }

        [Header("Core References")]
        [SerializeField] private PlayerFootController footController;
        [SerializeField] private SedanVehicleController playerSedan;
        [SerializeField] private ThirdPersonCameraRig cameraRig;

        [Header("Interaction")]
        [SerializeField] private float vehicleExitMaxSpeedKmh = 18f;
        [SerializeField] private float seatTransitionSeconds = 0.35f;

        private readonly HashSet<object> _modalLocks = new HashSet<object>();

        private SedanVehicleController _currentVehicle;
        private BicycleController _currentBicycle;
        private TennisCourt _currentTennisCourt;
        private IPlayableSportArena _currentArenaSport;
        private SeatInteractable _currentSeat;
        private Vector3 _seatApproachPos;
        private Quaternion _seatApproachRot = Quaternion.identity;
        private float _seatedEnteredTime;
        private bool _isSeatTransitioning;
        private Coroutine _seatRoutine;

        private const float InteractableCellSize = 16f;
        private const float DynamicNearRadiusSq = 36f * 36f;
        private const float DynamicScanInterval = 0.08f;

        private InteractableTrigger[] _cachedInteractables;
        private readonly Dictionary<long, List<InteractableTrigger>> _staticInteractableGrid = new Dictionary<long, List<InteractableTrigger>>(256);
        private readonly Stack<List<InteractableTrigger>> _gridBucketPool = new Stack<List<InteractableTrigger>>(128);
        private readonly List<InteractableTrigger> _dynamicInteractables = new List<InteractableTrigger>(128);
        private readonly List<InteractableTrigger> _nearDynamicInteractables = new List<InteractableTrigger>(32);
        private readonly List<InteractableTrigger> _drivingInteractables = new List<InteractableTrigger>(48);
        private float _maxStaticInteractRadius = 4f;
        private float _nextDynScanTime = -1f;
        private Vector3 _lastDynScanPos;
        private Camera _cachedMainCam;
        private InteractableTrigger _nearestInteractable;
        private InteractableTrigger _closestWithin4m;
        private bool _dialogueActive;
        private bool _hasRestoredSavedState;
        private int _dialogueClosedFrame = -1;
        private int _interactConsumedFrame = -1;

        public ControlMode CurrentMode { get; private set; } = ControlMode.OnFoot;
        public bool IsDriving => CurrentMode == ControlMode.Driving;
        public bool IsSeated => CurrentMode == ControlMode.Seated;
        public bool IsDialogueActive => _dialogueActive;
        public bool IsModalLocked => _dialogueActive || _modalLocks.Count > 0;
        public IEnumerable<object> ActiveModalLocks => _modalLocks;
        public bool HasVehicleKeys => SaveManager.Instance != null && SaveManager.Instance.Data.hasVehicleKeys;
        public PlayerFootController FootController => footController;
        public SedanVehicleController PlayerSedan => playerSedan;
        public SedanVehicleController CurrentVehicle => _currentVehicle;
        public BicycleController CurrentBicycle => _currentBicycle;
        public TennisCourt CurrentTennisCourt => _currentTennisCourt;
        public IPlayableSportArena CurrentArenaSport => _currentArenaSport;
        public InteractableTrigger NearestInteractable => _nearestInteractable;
        public InteractableTrigger ClosestInteractableWithin4m => _closestWithin4m;

        public Vector3 ActiveWorldPosition =>
            IsDriving && _currentVehicle != null
                ? _currentVehicle.transform.position
                : _currentBicycle != null ? _currentBicycle.transform.position
                : (footController != null ? footController.transform.position : transform.position);

        // Use the filming camera for visual budgets. Interaction distances stay player-relative.
        internal Vector3 ViewFocus
        {
            get
            {
                if (OurWorld.UI.MainMenuController.IsMenuActive || OurWorld.UI.StoryIntroOverlay.IsShowing)
                {
                    if (cameraRig != null) return cameraRig.transform.position;
                    if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled) _cachedMainCam = Camera.main;
                    if (_cachedMainCam != null) return _cachedMainCam.transform.position;
                }
                return ActiveWorldPosition;
            }
        }

        public float ViewDistanceSq(Vector3 place)
        {
            Vector3 d = ActiveWorldPosition - place;
            d.y = 0f;
            float sq = d.sqrMagnitude;
            if (!OurWorld.UI.MainMenuController.IsMenuActive && !OurWorld.UI.StoryIntroOverlay.IsShowing) return sq;
            d = ViewFocus - place;
            d.y = 0f;
            return Mathf.Min(sq, d.sqrMagnitude);
        }

        public event Action<ControlMode> OnModeChanged;
        public event Action<InteractableTrigger> OnInteractableChanged;
        public event Action<InteractableTrigger> OnInteracted;
        public event Action<SedanVehicleController> OnEnteredVehicle;
        public event Action<SedanVehicleController> OnExitedVehicle;
        public event Action<string> OnStatusMessage;

        public void ConfigureReferences(PlayerFootController foot, SedanVehicleController sedan, ThirdPersonCameraRig rig)
        {
            footController = foot;
            playerSedan = sedan;
            cameraRig = rig;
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
            if (footController == null) footController = FindAnyObjectByType<PlayerFootController>();
            if (playerSedan == null) playerSedan = FindAnyObjectByType<SedanVehicleController>();
            if (cameraRig == null) cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();

            if (footController != null) NeighborhoodSports.Install(gameObject.scene, footController.Humanoid);
            RefreshInteractablesCache();

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnInteractPressed += HandleInteractPressed;
                InputHub.Instance.OnExitVehiclePressed += HandleExitVehiclePressed;
                InputHub.Instance.OnCycleCameraPressed += HandleCycleCameraPressed;
                InputHub.Instance.OnAttackPressed += HandleSportAction;
                InputHub.Instance.OnAttackReleased += HandleSportActionReleased;
                InputHub.Instance.OnJumpPressed += HandleSportSecondaryAction;
                InputHub.Instance.OnJumpReleased += HandleSportSecondaryActionReleased;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnBeforeSave += HandleBeforeSave;
            }

            if (PlayerNeedsController.Instance != null)
            {
                PlayerNeedsController.Instance.OnNeedsMessage += RaiseStatusMessage;
            }

            RestoreSavedPlayerAndVehicleState();
        }

        private void OnDestroy()
        {
            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnInteractPressed -= HandleInteractPressed;
                InputHub.Instance.OnExitVehiclePressed -= HandleExitVehiclePressed;
                InputHub.Instance.OnCycleCameraPressed -= HandleCycleCameraPressed;
                InputHub.Instance.OnAttackPressed -= HandleSportAction;
                InputHub.Instance.OnAttackReleased -= HandleSportActionReleased;
                InputHub.Instance.OnJumpPressed -= HandleSportSecondaryAction;
                InputHub.Instance.OnJumpReleased -= HandleSportSecondaryActionReleased;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnBeforeSave -= HandleBeforeSave;
            }

            if (PlayerNeedsController.Instance != null)
            {
                PlayerNeedsController.Instance.OnNeedsMessage -= RaiseStatusMessage;
            }
        }

        public void RaiseStatusMessage(string message)
        {
            if (!string.IsNullOrEmpty(message))
            {
                OnStatusMessage?.Invoke(message);
            }
        }

        public void RefreshInteractablesCache()
        {
            _cachedInteractables = FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include);
            EnforceSingleHomeBedPolicy();
            RebuildInteractableSpatialIndex();
        }

        private static long StaticGridKey(int cx, int cz) => ((long)(cx + 32768) << 20) | (uint)(cz + 32768);

        private static bool IsDynamicInteractable(InteractableTrigger trig)
        {
            switch (trig.Kind)
            {
                case InteractableKind.Npc:
                case InteractableKind.PlayerVehicle:
                case InteractableKind.TownVehicle:
                case InteractableKind.PickupPackage:
                case InteractableKind.TownCitizen:
                case InteractableKind.StreetCat:
                case InteractableKind.Football:
                case InteractableKind.CarryableProp:
                case InteractableKind.Bicycle:
                case InteractableKind.Motorcycle:
                case InteractableKind.FarmAnimal:
                case InteractableKind.FarmMachine:
                case InteractableKind.ServicePoint:
                    return true;
                default:
                    return trig.GetComponentInParent<Rigidbody>() != null;
            }
        }

        private void RebuildInteractableSpatialIndex()
        {
            foreach (var kv in _staticInteractableGrid)
            {
                kv.Value.Clear();
                _gridBucketPool.Push(kv.Value);
            }
            _staticInteractableGrid.Clear();
            _dynamicInteractables.Clear();
            _nearDynamicInteractables.Clear();
            _drivingInteractables.Clear();
            _maxStaticInteractRadius = 4f;
            _nextDynScanTime = -1f;

            if (_cachedInteractables == null) return;
            for (int i = 0; i < _cachedInteractables.Length; i++)
            {
                InteractableTrigger trig = _cachedInteractables[i];
                if (trig == null) continue;

                InteractableKind k = trig.Kind;
                if (k == InteractableKind.FuelPump ||
                    k == InteractableKind.JobBoard ||
                    k == InteractableKind.CarWashStation ||
                    k == InteractableKind.AtmTerminal)
                {
                    _drivingInteractables.Add(trig);
                }

                if (IsDynamicInteractable(trig))
                {
                    _dynamicInteractables.Add(trig);
                    continue;
                }

                Vector3 p = trig.transform.position;
                int cx = Mathf.FloorToInt(p.x / InteractableCellSize);
                int cz = Mathf.FloorToInt(p.z / InteractableCellSize);
                long key = StaticGridKey(cx, cz);
                if (!_staticInteractableGrid.TryGetValue(key, out List<InteractableTrigger> bucket))
                {
                    bucket = _gridBucketPool.Count > 0 ? _gridBucketPool.Pop() : new List<InteractableTrigger>(8);
                    _staticInteractableGrid[key] = bucket;
                }
                bucket.Add(trig);
                if (trig.InteractionRadius > _maxStaticInteractRadius)
                {
                    _maxStaticInteractRadius = trig.InteractionRadius;
                }
            }
        }

        private void EnforceSingleHomeBedPolicy()
        {
            if (_cachedInteractables == null) return;
            for (int i = 0; i < _cachedInteractables.Length; i++)
            {
                InteractableTrigger trig = _cachedInteractables[i];
                if (trig == null || trig.Kind != InteractableKind.Bed) continue;

                if (IsPlayerHomeBed(trig))
                {
                    trig.enabled = true;
                    trig.SetCustomPrompt(
                        "Kendi Yatağında Uyu (Evim · No:48)",
                        "Sleep in Your Bed (Home · No:48)");
                }
                else
                {
                    // Only the player's own home (No:48 Selman Sokağı) has a sleepable bed!
                    trig.enabled = false;
                }
            }
        }

        public static bool IsPlayerHomeBed(InteractableTrigger trig)
        {
            if (trig == null) return false;
            if (string.Equals(trig.InteractableId, "bed_player_home_48", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            Transform cur = trig.transform;
            while (cur != null)
            {
                if (cur.name == "Selman_No48_HeroHouse") return true;
                cur = cur.parent;
            }
            Vector3 homeCenter = new Vector3(-68.0f, 0f, 9.55f);
            Vector3 d = trig.transform.position - homeCenter;
            d.y = 0f;
            return d.sqrMagnitude <= 10.5f * 10.5f;
        }

        /// <summary>A panel closed itself earlier in this frame; the same Back press must not also open the pause menu.</summary>
        public bool ModalClosedThisFrame => _dialogueClosedFrame == Time.frameCount;

        public void SetModalLock(object source, bool locked)
        {
            if (source == null) return;

            bool wasLocked = IsModalLocked;
            if (locked)
            {
                _modalLocks.Add(source);
            }
            else
            {
                _modalLocks.Remove(source);
            }

            bool nowLocked = IsModalLocked;
            if (wasLocked && !nowLocked)
            {
                _dialogueClosedFrame = Time.frameCount;
            }

            ApplyLockToControllers(nowLocked);
        }

        public void SetDialogueActive(bool active)
        {
            if (_dialogueActive && !active)
            {
                _dialogueClosedFrame = Time.frameCount;
            }

            _dialogueActive = active;
            ApplyLockToControllers(IsModalLocked);
        }

        private void ApplyLockToControllers(bool locked)
        {
            if (locked && InputHub.Instance != null)
            {
                InputHub.Instance.ClearAllTouchInputs();
            }

            if (footController != null)
            {
                footController.SetMovementEnabled(!locked && CurrentMode == ControlMode.OnFoot);
            }

            if (_currentVehicle != null)
            {
                _currentVehicle.SetInputLocked(locked);
            }
            if (playerSedan != null && playerSedan != _currentVehicle)
            {
                playerSedan.SetInputLocked(locked);
            }
        }

        private void HandleBeforeSave(SaveData data)
        {
            if (data == null || !_hasRestoredSavedState) return;

            if (playerSedan != null)
            {
                data.missionSedanFuel = playerSedan.Fuel;
            }

            data.hasSavedPlayerState = true;
            if (IsDriving && _currentVehicle != null)
            {
                data.savedInVehicle = true;
                data.savedVehicleId = _currentVehicle.VehicleSaveId;
                Vector3 vp = _currentVehicle.transform.position;
                data.savedVehiclePosX = vp.x;
                data.savedVehiclePosY = vp.y;
                data.savedVehiclePosZ = vp.z;
                data.savedVehicleRotY = _currentVehicle.transform.eulerAngles.y;
                data.savedVehicleFuel = _currentVehicle.Fuel;

                Vector3 safeExit = _currentVehicle.GetSafeExitPosition();
                data.playerPosX = safeExit.x;
                data.playerPosY = safeExit.y;
                data.playerPosZ = safeExit.z;
                data.playerRotY = _currentVehicle.transform.eulerAngles.y;
            }
            else
            {
                data.savedInVehicle = false;
                data.savedVehicleId = string.Empty;
                Vector3 fp = IsSeated
                    ? _seatApproachPos
                    : (footController != null ? footController.transform.position : transform.position);
                float yaw = footController != null ? footController.transform.eulerAngles.y : 0f;
                if (_currentBicycle != null && _currentBicycle.TryGetDismount(out Vector3 dismount))
                {
                    fp = dismount;
                }
                if (_currentTennisCourt != null)
                {
                    fp = _currentTennisCourt.ReturnPosition;
                    yaw = _currentTennisCourt.ReturnRotation.eulerAngles.y;
                }
                if (_currentArenaSport != null)
                {
                    fp = _currentArenaSport.ReturnPosition;
                    yaw = _currentArenaSport.ReturnRotation.eulerAngles.y;
                }
                if (OurWorld.World.CityHomes.Instance != null && OurWorld.World.CityHomes.Instance.TryGetStreet(out Vector3 street, out float streetYaw))
                {
                    fp = street; yaw = streetYaw;                               // the rooms behind a city door exist only while one is in them
                }
                data.playerPosX = fp.x;
                data.playerPosY = fp.y;
                data.playerPosZ = fp.z;
                data.playerRotY = yaw;
            }
        }

        private void RestoreSavedPlayerAndVehicleState()
        {
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (playerSedan != null && data != null)
            {
                playerSedan.SetFuel(data.missionSedanFuel);
            }

            if (data == null || !data.hasSavedPlayerState)
            {
                _hasRestoredSavedState = true;
                SetOnFootMode(snapCamera: true);
                return;
            }

            if (data.savedInVehicle && !string.IsNullOrEmpty(data.savedVehicleId))
            {
                SedanVehicleController targetCar = FindVehicleBySaveId(data.savedVehicleId);
                if (targetCar != null && (targetCar != playerSedan || HasVehicleKeys))
                {
                    bool carPosValid = data.savedVehiclePosX >= -1020f && data.savedVehiclePosX <= 560f &&
                                       data.savedVehiclePosZ >= -600f && data.savedVehiclePosZ <= 600f &&
                                       data.savedVehiclePosY >= -6.5f && data.savedVehiclePosY <= 30f;
                    float safeY = data.savedVehiclePosY < -1.0f ? data.savedVehiclePosY : Mathf.Max(0.24f, data.savedVehiclePosY);
                    Vector3 vPos = carPosValid
                        ? new Vector3(data.savedVehiclePosX, safeY, data.savedVehiclePosZ)
                        : targetCar.transform.position;
                    Quaternion vRot = carPosValid ? Quaternion.Euler(0f, data.savedVehicleRotY, 0f) : targetCar.transform.rotation;
                    targetCar.TeleportAndReset(vPos, vRot);
                    targetCar.SetFuel(data.savedVehicleFuel);
                    TryEnterVehicle(targetCar, snapCamera: true);
                    _hasRestoredSavedState = true;
                    if (carPosValid) StartCoroutine(ConfirmSavedPositionAfterWorldBuild(isVehicle: true, targetCar, vPos, vRot));
                    return;
                }
            }

            if (footController != null)
            {
                bool footPosValid = data.playerPosX >= -1020f && data.playerPosX <= 560f &&
                                    data.playerPosZ >= -600f && data.playerPosZ <= 600f &&
                                    data.playerPosY >= -6.5f && data.playerPosY <= 32f;
                float safeY = data.playerPosY < -1.0f ? data.playerPosY : Mathf.Max(0.10f, data.playerPosY);
                Vector3 fPos = footPosValid
                    ? new Vector3(data.playerPosX, safeY, data.playerPosZ)
                    : new Vector3(-68.0f, 0.12f, -2.2f);
                Quaternion fRot = footPosValid ? Quaternion.Euler(0f, data.playerRotY, 0f) : Quaternion.identity;
                footController.TeleportTo(fPos, fRot);
                _hasRestoredSavedState = true;
                SetOnFootMode(snapCamera: true);
                if (footPosValid) StartCoroutine(ConfirmSavedPositionAfterWorldBuild(isVehicle: false, null, fPos, fRot));
                return;
            }

            _hasRestoredSavedState = true;
            SetOnFootMode(snapCamera: true);
        }

        /// <summary>
        /// Re-applies the saved position once after all procedural world builders (Istanbul, Outer Districts, Mall B1/Floors)
        /// finish their Start() so the player/car never falls through a runtime-built floor or bridge on Frame 1.
        /// </summary>
        private IEnumerator ConfirmSavedPositionAfterWorldBuild(bool isVehicle, SedanVehicleController car, Vector3 pos, Quaternion rot)
        {
            yield return null;
            if (isVehicle)
            {
                if (car != null && IsDriving && _currentVehicle == car)
                {
                    car.TeleportAndReset(pos, rot);
                }
            }
            else if (footController != null && CurrentMode == ControlMode.OnFoot)
            {
                if ((footController.transform.position - pos).sqrMagnitude > 1.0f)
                {
                    footController.TeleportTo(pos, rot);
                }
            }
        }

        private SedanVehicleController FindVehicleBySaveId(string saveId)
        {
            if (string.IsNullOrEmpty(saveId)) return null;
            SedanVehicleController[] cars = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Include);
            for (int i = 0; i < cars.Length; i++)
            {
                SedanVehicleController c = cars[i];
                if (c != null && string.Equals(c.VehicleSaveId, saveId, StringComparison.OrdinalIgnoreCase))
                {
                    return c;
                }
            }
            return null;
        }

        private int _fastTravelIndex;

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        private static string L(string tr, string en) => IsEn ? en : tr;

        private static readonly (string labelTr, string labelEn, Vector3 pos, float yaw)[] FastTravelSpots =
        {
            ("No:48 Selman Sokağı · Benim Evim",    "No:48 Selman St · My Home",         new Vector3( -62.0f, 0.12f,    4.5f),   0f),
            ("Kuzey Plaza AVM · 5 Katlı",        "Kuzey Plaza Mall · 5 Levels",    new Vector3(-116.0f, 0.12f,  -58.0f),   0f),
            ("Çınarlı Oto Galeri & Garaj",         "Çınarlı Auto Gallery",             new Vector3(-115.0f, 0.12f,   52.5f),   0f),
            ("Taktik Arena 4v4 · Maç",          "Tactical Arena 4v4 · Match",        new Vector3(  96.0f, 0.14f, -206.0f), 180f),
            ("Aydos Çiftliği",                      "Aydos Farm",                       new Vector3( 153.0f, 0.12f,    0.0f),  90f),
            ("Zümrüt Göleti & Balıkçılık",     "Emerald Lake & Fishing",        new Vector3(-164.0f, 0.12f,    0.0f), -90f),
            ("Çamtepe Oto Yıkama",           "Çamtepe Car Wash",           new Vector3( 124.0f, 0.12f,   -4.5f), 180f),
            ("Oto Servis & Modifiye",               "Auto Service & Tuning",             new Vector3( 138.1f, 0.12f,   21.0f),   0f),
            ("Çınarlı Halı Saha · Futbol",         "Çınarlı Football Pitch",           new Vector3( -14.0f, 0.12f,  -29.0f), 180f),
            ("Çınarlı Basketbol & Voleybol",       "Çınarlı Basketball & Volleyball",  new Vector3(  49.0f, 0.12f,  -31.0f), 180f),
            ("No:58 Selman Bakkal & ATM",           "No:58 Selman Market & ATM",         new Vector3(   6.5f, 0.12f,    4.5f),   0f),
            ("Hz. Osman Camii Avlusu",              "Hz. Osman Mosque Courtyard",        new Vector3(  82.0f, 0.12f,  -24.0f), 180f),
            ("Ada Bulvarı · Saat Kulesi",         "Island Blvd · Clock Tower Plaza",    new Vector3(   0.0f, 0.18f,  134.0f),   0f),
            ("Petrol Yolu Caddesi",                 "Petrol Yolu Avenue",                new Vector3( -18.0f, 0.12f,  -78.0f),  90f),
            ("Aziziye Cd. · İlkokul",               "Aziziye Ave · Primary School",      new Vector3( -16.0f, 0.12f, -114.0f), 180f),
            ("Büyük Meydan · Kent Meydanı",      "Büyük Meydan · Kent Square",     new Vector3( 172.0f, 0.14f,  184.0f),  20f),
            ("Rüzgarlı · Ada Raylı Hattı",  "Rüzgarlı · Ada Raylı Hattı Station",    new Vector3(  -6.0f, 0.14f,  265.0f),   0f),
            ("Zeytinlik · Millet Parkı & Metro",    "Zeytinlik · Millet Park & Metro",   new Vector3(-174.0f, 0.14f,  188.0f), -45f),
            ("Taşköprü · Semt Pazarı",            "Taşköprü · Street Bazaar",        new Vector3(-176.0f, 0.14f, -174.0f), 180f),
            ("Defne · Kültür Parkı",          "Defne · Culture Park",        new Vector3( -52.0f, 0.14f, -268.0f), 180f),
            ("Fenerburnu · Tarihi Fener Kalesi",   "Fenerburnu · Fener Castle",        new Vector3( 236.0f, 0.14f, -138.0f),  45f)
        };

        private void Update()
        {
            if (!IsModalLocked && Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame && DayNightCycle.Instance != null)
            {
                float h = DayNightCycle.Instance.CurrentHour;
                float nextHour;
                string label;
                if (h < 11.5f) { nextHour = 13.0f; label = L("Öğle (13:00 · Güneşli Kuzeyyaka Adası)", "Noon (13:00 · Sunny Kuzeyyaka Island)"); }
                else if (h < 17.5f) { nextHour = 18.75f; label = L("Gün Batımı (18:45 · Altın Saat)", "Sunset (18:45 · Golden Hour)"); }
                else if (h < 20.5f) { nextHour = 21.5f; label = L("Kuzeyyaka Adası Gecesi (21:30 · Sokak Lambaları)", "Kuzeyyaka Island Night (21:30 · Streetlamps)"); }
                else { nextHour = 9.0f; label = L("Sabah (09:00 · Taze Kuzeyyaka Sabahı)", "Morning (09:00 · Fresh Morning)"); }

                DayNightCycle.Instance.SetTimeOfDay(nextHour);
                GameFeelAudio.PlayUiClick();
                RaiseStatusMessage(L($"Saat değiştirildi: {label}", $"Time set to: {label}"));
            }

            // Quick Fast-Travel (G key on foot) between Selman Sokağı's iconic spots!
            if (!IsModalLocked && CurrentMode == ControlMode.OnFoot && !MosquePrayerInteractable.IsPlayerPraying &&
                footController != null && Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
            {
                if (PlayerShoppingCart.HasActiveItems)
                {
                    GameFeelAudio.PlayUiClick();
                    RaiseStatusMessage(L(
                        "Işınlanmadan önce elindeki / denediğin ürünleri kasada öde veya stanta bırak!",
                        "Pay at the register or return unpaid items before fast-traveling!"));
                    return;
                }
                CarryableProp.DropHeldPropIfAny();
                StreetCatController.CancelActivePet();
                var spot = FastTravelSpots[_fastTravelIndex % FastTravelSpots.Length];
                _fastTravelIndex = (_fastTravelIndex + 1) % FastTravelSpots.Length;
                footController.TeleportTo(spot.pos, Quaternion.Euler(0f, spot.yaw, 0f));
                GameFeelAudio.PlayUiClick();
                GameFeelAudio.SpawnBurst(spot.pos + Vector3.up * 1.1f, new Color(0.32f, 0.84f, 0.80f), count: 10, spread: 0.55f);
                RaiseStatusMessage(L($"Hızlı Geçiş: {spot.labelTr}", $"Fast Travel: {spot.labelEn}"));
            }

            if (CurrentMode == ControlMode.Seated)
            {
                _closestWithin4m = null;
                SetNearestInteractable(null);
                if (!IsModalLocked &&
                    !_isSeatTransitioning &&
                    Time.time - _seatedEnteredTime > 0.40f &&
                    InputHub.Instance != null &&
                    InputHub.Instance.MoveInput.magnitude > 0.5f)
                {
                    TryStandUp();
                }
                return;
            }

            if (IsModalLocked || _isSeatTransitioning)
            {
                _closestWithin4m = null;
                SetNearestInteractable(null);
                return;
            }

            if (_cachedInteractables == null || _cachedInteractables.Length == 0)
            {
                RefreshInteractablesCache();
            }

            // While driving slowly, detect FuelPump and JobBoard triggers so player can refuel or take driving jobs
            if (CurrentMode == ControlMode.Driving)
            {
                _closestWithin4m = null;
                if (_currentVehicle == null || _currentVehicle.SpeedKmh > 8f)
                {
                    SetNearestInteractable(null);
                    return;
                }

                Vector3 carPos = _currentVehicle.transform.position;
                InteractableTrigger bestDrivingTrig = null;
                float bestDriveDistSq = float.MaxValue;

                for (int i = 0; i < _drivingInteractables.Count; i++)
                {
                    InteractableTrigger trigger = _drivingInteractables[i];
                    if (trigger == null || !trigger.isActiveAndEnabled) continue;

                    float minDriveRadius = trigger.Kind == InteractableKind.CarWashStation ? 9.5f :
                                           (trigger.Kind == InteractableKind.AtmTerminal ? 6.5f : 4.2f);
                    float radius = Mathf.Max(minDriveRadius, trigger.InteractionRadius);
                    float distSq = (trigger.transform.position - carPos).sqrMagnitude;
                    if (distSq <= radius * radius && distSq < bestDriveDistSq)
                    {
                        bestDrivingTrig = trigger;
                        bestDriveDistSq = distSq;
                    }
                }

                SetNearestInteractable(bestDrivingTrig);
                return;
            }

            if (CurrentMode != ControlMode.OnFoot || footController == null)
            {
                _closestWithin4m = null;
                SetNearestInteractable(null);
                return;
            }

            Vector3 playerPos = footController.transform.position;
            Vector3 playerChest = playerPos + Vector3.up * 1.15f;
            Vector3 playerFwd = footController.transform.forward;
            playerFwd.y = 0f;
            if (playerFwd.sqrMagnitude > 0.001f) playerFwd.Normalize();

            InteractableTrigger best = null;
            float bestScore = float.MaxValue;
            OurWorld.Missions.MissionManager missionMgr = OurWorld.Missions.MissionManager.Instance;
            InteractableTrigger bestLook4m = null;
            float bestLookDistSq = 16.0f; // 4.0 m squared

            int pcx = Mathf.FloorToInt(playerPos.x / InteractableCellSize);
            int pcz = Mathf.FloorToInt(playerPos.z / InteractableCellSize);
            int cellSpan = Mathf.Max(1, Mathf.CeilToInt(_maxStaticInteractRadius / InteractableCellSize));
            for (int dz = -cellSpan; dz <= cellSpan; dz++)
            {
                for (int dx = -cellSpan; dx <= cellSpan; dx++)
                {
                    if (!_staticInteractableGrid.TryGetValue(StaticGridKey(pcx + dx, pcz + dz), out List<InteractableTrigger> bucket)) continue;
                    for (int i = 0; i < bucket.Count; i++)
                    {
                        EvaluateInteractableCandidate(bucket[i], playerPos, playerChest, playerFwd, missionMgr,
                            ref best, ref bestScore, ref bestLook4m, ref bestLookDistSq);
                    }
                }
            }

            if (Time.time >= _nextDynScanTime || (playerPos - _lastDynScanPos).sqrMagnitude > 16f)
            {
                _nextDynScanTime = Time.time + DynamicScanInterval;
                _lastDynScanPos = playerPos;
                _nearDynamicInteractables.Clear();
                for (int i = 0; i < _dynamicInteractables.Count; i++)
                {
                    InteractableTrigger trig = _dynamicInteractables[i];
                    if (trig == null) continue;
                    Vector3 tp = trig.transform.position;
                    float dx = tp.x - playerPos.x;
                    float dz = tp.z - playerPos.z;
                    if (dx * dx + dz * dz <= DynamicNearRadiusSq)
                    {
                        _nearDynamicInteractables.Add(trig);
                    }
                }
            }

            for (int i = 0; i < _nearDynamicInteractables.Count; i++)
            {
                EvaluateInteractableCandidate(_nearDynamicInteractables[i], playerPos, playerChest, playerFwd, missionMgr,
                    ref best, ref bestScore, ref bestLook4m, ref bestLookDistSq);
            }

            _closestWithin4m = bestLook4m;
            SetNearestInteractable(best);
        }

        private void EvaluateInteractableCandidate(
            InteractableTrigger trigger,
            Vector3 playerPos,
            Vector3 playerChest,
            Vector3 playerFwd,
            OurWorld.Missions.MissionManager missionMgr,
            ref InteractableTrigger best,
            ref float bestScore,
            ref InteractableTrigger bestLook4m,
            ref float bestLookDistSq)
        {
            if (trigger == null || !trigger.isActiveAndEnabled) return;

            Vector3 trigPos = trigger.transform.position;
            Vector3 delta = trigPos - playerPos;
            // Ignore interactables on another floor (> 2.3 m vertical gap)
            if (Mathf.Abs(delta.y) > 2.3f) return;

            float distSq = delta.sqrMagnitude;
            if (distSq <= bestLookDistSq)
            {
                bestLook4m = trigger;
                bestLookDistSq = distSq;
            }

            float radius = trigger.InteractionRadius;
            if (distSq <= radius * radius)
            {
                // The current mission objective must always be usable: an NPC or prop standing on top of it
                // must neither hide it (LOS) nor steal the prompt.
                bool isMissionTarget = trigger.IsPriorityTarget || (missionMgr != null && missionMgr.IsCurrentStepInteractTarget(trigger));
                // Prevent selecting triggers behind solid walls (except doors, vehicles & outdoor sports arenas)
                bool checkLos = trigger.Kind != InteractableKind.Door &&
                                trigger.Kind != InteractableKind.PlayerVehicle &&
                                trigger.Kind != InteractableKind.TownVehicle &&
                                trigger.Kind != InteractableKind.PaintableHouse &&
                                trigger.Kind != InteractableKind.Tennis &&
                                trigger.Kind != InteractableKind.SportsArena &&
                                trigger.Kind != InteractableKind.FarmPlot &&
                                trigger.Kind != InteractableKind.FarmAnimal &&
                                trigger.Kind != InteractableKind.FarmMarket &&
                                trigger.Kind != InteractableKind.FarmBoard &&
                                trigger.Kind != InteractableKind.FarmMachine &&
                                trigger.Kind != InteractableKind.FarmOrderBoard &&
                                trigger.Kind != InteractableKind.HouseLoot &&
                                trigger.Kind != InteractableKind.StreetGig &&
                                trigger.Kind != InteractableKind.FishingPier &&
                                trigger.Kind != InteractableKind.CarWashStation &&
                                trigger.Kind != InteractableKind.HomeDecorBoard &&
                                trigger.Kind != InteractableKind.HomeMangal;
                if (checkLos && !isMissionTarget && distSq > 0.45f)
                {
                    float probeUp = trigger.Kind == InteractableKind.ShopItem ? 0.12f : 0.85f;
                    Vector3 trigProbe = trigPos + Vector3.up * probeUp;
                    if (IsBehindWall(playerChest, trigProbe, playerPos.y, trigger.transform)) return;
                }

                // Facing-weighted score: prefers interactables in front of player when two overlap
                Vector3 flatDir = new Vector3(delta.x, 0f, delta.z);
                float facingBonus = 0f;
                if (flatDir.sqrMagnitude > 0.04f)
                {
                    float dot = Vector3.Dot(playerFwd, flatDir.normalized);
                    // Facing must win over a slightly closer neighbour: with 0.55 an NPC standing beside a vending
                    // machine / shelf item / sink always took the prompt, so those objects could never be used.
                    float weight = trigger.Kind == InteractableKind.ShopItem ? 1.4f : 1.1f;
                    facingBonus = (1f - dot) * weight;
                }
                float score = Mathf.Sqrt(distSq) + facingBonus - (isMissionTarget ? 1.5f : 0f);
                // A passer-by who happens to stand at a kiosk must not take its button
                if (trigger.InteractableId != null && trigger.InteractableId.StartsWith("diverse_npc_", System.StringComparison.Ordinal)) score += 1.2f;
                if (score < bestScore)
                {
                    best = trigger;
                    bestScore = score;
                }
            }
        }

        /// <summary>
        /// True when something solid stands between the player and the trigger. Counters, desks and stalls do not count:
        /// a hand reaches over anything that ends below shoulder height.
        /// </summary>
        private bool IsBehindWall(Vector3 from, Vector3 to, float feetY, Transform trigger)
        {
            for (int i = 0; i < 5; i++)
            {
                if (!Physics.Linecast(from, to, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)) return false;
                Transform t = hit.transform;
                bool own = t.IsChildOf(footController.transform) || t.IsChildOf(trigger) || trigger.IsChildOf(t) || IsPerson(hit.collider);
                // The shell drawn round the trigger's own box (cash machine, kiosk) is no wall in front of it either
                Bounds shell = hit.collider.bounds;
                if (!own && shell.size.x < 3f && shell.size.z < 3f && shell.Contains(to)) own = true;
                if (!own && hit.collider.bounds.max.y - feetY > 1.5f) return true;
                Vector3 step = to - hit.point;
                if (step.sqrMagnitude < 0.0025f) return false;
                from = hit.point + step.normalized * 0.04f;
            }
            return false;
        }

        /// <summary>People are no walls: neither for a prompt nor for the camera. The figure hangs above or below the collider.</summary>
        public static bool IsPerson(Collider c) =>
            c.GetComponentInParent<ProceduralHumanoid>() != null || (c is CapsuleCollider && c.GetComponentInChildren<ProceduralHumanoid>() != null);

        private void SetNearestInteractable(InteractableTrigger next)
        {
            if (_nearestInteractable == next) return;
            _nearestInteractable = next;
            OnInteractableChanged?.Invoke(_nearestInteractable);
        }

        public void RefreshCurrentInteractPrompt()
        {
            OnInteractableChanged?.Invoke(_nearestInteractable);
        }

        private void HandleExitVehiclePressed()
        {
            if (IsModalLocked ||
                Time.frameCount == _dialogueClosedFrame ||
                Time.frameCount == _interactConsumedFrame)
            {
                return;
            }

            switch (CurrentMode)
            {
                case ControlMode.Driving:
                    TryExitVehicle();
                    break;
                case ControlMode.Cycling:
                    ExitBicycle();
                    break;
                case ControlMode.Tennis:
                    ExitTennis();
                    break;
                case ControlMode.ArenaSport:
                    ExitArenaSport();
                    break;
            }
        }

        public void StartTennisMatch(TennisCourt court, Vector3? exitPositionOverride = null, Quaternion? exitRotationOverride = null)
        {
            if (court == null || footController == null) return;
            PrepareForDirectSportEntry(exitPositionOverride, exitRotationOverride);
            _currentTennisCourt = court;
            court.Begin(footController);
            SetSportMode(ControlMode.Tennis, footController.transform);
        }

        public void StartArenaSport(IPlayableSportArena arena, Vector3? exitPositionOverride = null, Quaternion? exitRotationOverride = null)
        {
            if (arena == null || footController == null) return;
            PrepareForDirectSportEntry(exitPositionOverride, exitRotationOverride);
            _currentArenaSport = arena;
            arena.BeginPlayerMatch(footController);
            SetSportMode(ControlMode.ArenaSport, footController.transform);
        }

        private void PrepareForDirectSportEntry(Vector3? exitPositionOverride, Quaternion? exitRotationOverride)
        {
            if (CurrentMode != ControlMode.OnFoot)
            {
                SetOnFootMode(snapCamera: false);
            }
            CarryableProp.DropHeldPropIfAny();
            StreetCatController.CancelActivePet();
            MosquePrayerInteractable.CancelActivePrayerIfAny();
            if (exitPositionOverride.HasValue)
            {
                Quaternion rot = exitRotationOverride ?? Quaternion.identity;
                footController.TeleportTo(exitPositionOverride.Value, rot);
            }
        }

        private void SetSportMode(ControlMode mode, Transform cameraTarget)
        {
            CurrentMode = mode;
            _closestWithin4m = null;
            SetNearestInteractable(null);
            if (cameraRig != null)
            {
                cameraRig.SetSeatedMode(false);
                cameraRig.SetTarget(cameraTarget, drivingMode: mode == ControlMode.Cycling, snapBehindTarget: true);
            }
            OnModeChanged?.Invoke(mode);
        }

        private void HandleSportAction()
        {
            if (IsModalLocked ||
                Time.frameCount == _interactConsumedFrame ||
                Time.frameCount == _dialogueClosedFrame)
            {
                return;
            }

            if (_currentTennisCourt != null)
            {
                _currentTennisCourt.Hit();
                return;
            }

            if (_currentArenaSport != null)
            {
                _currentArenaSport.TriggerPrimaryAction();
            }
        }

        private void HandleSportSecondaryAction()
        {
            if (IsModalLocked ||
                Time.frameCount == _interactConsumedFrame ||
                Time.frameCount == _dialogueClosedFrame)
            {
                return;
            }

            if (_currentTennisCourt != null)
            {
                _currentTennisCourt.TriggerSecondaryAction();
                return;
            }

            if (_currentArenaSport != null)
            {
                _currentArenaSport.TriggerSecondaryAction();
            }
        }

        private void HandleSportActionReleased(float holdSeconds)
        {
            if (IsModalLocked) return;
            if (_currentTennisCourt != null)
            {
                _currentTennisCourt.TriggerPrimaryRelease(holdSeconds);
                return;
            }
            if (_currentArenaSport != null)
            {
                _currentArenaSport.TriggerPrimaryRelease(holdSeconds);
            }
        }

        private void HandleSportSecondaryActionReleased(float holdSeconds)
        {
            if (IsModalLocked) return;
            if (_currentTennisCourt != null)
            {
                _currentTennisCourt.TriggerSecondaryRelease(holdSeconds);
                return;
            }
            if (_currentArenaSport != null)
            {
                _currentArenaSport.TriggerSecondaryRelease(holdSeconds);
            }
        }

        private void ExitBicycle()
        {
            if (_currentBicycle == null || _currentBicycle.IsTransitioning) return;
            if (_currentBicycle.SpeedKmh > 5f)
            {
                RaiseStatusMessage(LocalizationService.Tr(_currentBicycle.IsMotorcycle
                    ? "vehicle.motorcycle.slow_down" : "sports.bicycle.slow_down"));
                return;
            }
            if (!_currentBicycle.TryGetDismount(out Vector3 position))
            {
                RaiseStatusMessage(LocalizationService.Tr("sports.bicycle.no_space"));
                return;
            }

            Vector3 bikeFwd = _currentBicycle.transform.forward;
            bikeFwd.y = 0f;
            Quaternion rotation = bikeFwd.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(bikeFwd.normalized, Vector3.up)
                : Quaternion.Euler(0f, _currentBicycle.transform.eulerAngles.y, 0f);
            _currentBicycle.Dismount(position, rotation, () => FinishBicycleExit(position, rotation));
        }

        private void FinishBicycleExit(Vector3 position, Quaternion rotation)
        {
            ClearActiveSport();
            footController.TeleportTo(position, rotation);
            SetSportMode(ControlMode.OnFoot, footController.transform);
            footController.SetMovementEnabled(!IsModalLocked);
        }

        private void ExitTennis()
        {
            if (_currentTennisCourt == null) return;
            Vector3 position = _currentTennisCourt.ReturnPosition;
            Quaternion rotation = _currentTennisCourt.ReturnRotation;
            ClearActiveSport();
            footController.TeleportTo(position, rotation);
            SetSportMode(ControlMode.OnFoot, footController.transform);
            footController.SetMovementEnabled(!IsModalLocked);
        }

        private void ExitArenaSport()
        {
            if (_currentArenaSport == null) return;
            Vector3 position = _currentArenaSport.ReturnPosition;
            Quaternion rotation = _currentArenaSport.ReturnRotation;
            ClearActiveSport();
            footController.TeleportTo(position, rotation);
            SetSportMode(ControlMode.OnFoot, footController.transform);
            footController.SetMovementEnabled(!IsModalLocked);
        }

        private void ClearActiveSport()
        {
            if (_currentBicycle != null) _currentBicycle.Release();
            if (_currentTennisCourt != null) _currentTennisCourt.End();
            if (_currentArenaSport != null) _currentArenaSport.EndPlayerMatch();
            _currentBicycle = null;
            _currentTennisCourt = null;
            _currentArenaSport = null;
            if (cameraRig != null) cameraRig.SetSportCameraOverride(false);
        }

        private bool _isHijackingVehicle;
        public bool IsHijackingVehicle => _isHijackingVehicle;

        public void BeginGtaHijackTakeover(
            SedanVehicleController vehicle,
            VehicleOccupants.OccupantSnapshot evictedOccupants,
            Action onSeated = null)
        {
            if (vehicle == null) return;
            if ((!evictedOccupants.HasDriver && !evictedOccupants.HasPassenger) || footController == null)
            {
                TryEnterVehicle(vehicle);
                onSeated?.Invoke();
                return;
            }
            if (_isHijackingVehicle) return;
            StartCoroutine(GtaHijackTakeoverRoutine(vehicle, evictedOccupants, onSeated));
        }

        private System.Collections.IEnumerator GtaHijackTakeoverRoutine(
            SedanVehicleController vehicle,
            VehicleOccupants.OccupantSnapshot evictedOccupants,
            Action onSeated)
        {
            _isHijackingVehicle = true;
            Rigidbody vehRb = vehicle.GetComponent<Rigidbody>();
            bool wasKinematic = vehRb != null && vehRb.isKinematic;
            CharacterController playerCc = footController.GetComponent<CharacterController>();
            bool playerCcWasEnabled = playerCc != null && playerCc.enabled;
            HijackSwingingDoor leftDoor = null;
            HijackSwingingDoor rightDoor = null;
            EvictedVehicleOccupantActor driverActor = null;
            EvictedVehicleOccupantActor paxActor = null;

            try
            {
                ClearActiveSport();
                ClearActiveSeatImmediate();
                _closestWithin4m = null;
                SetNearestInteractable(null);

                // Keep stolen vehicle stationary while player walks to the door, opens it, pulls the driver out & gets in
                if (vehRb != null)
                {
                    vehRb.linearVelocity = Vector3.zero;
                    vehRb.angularVelocity = Vector3.zero;
                    vehRb.isKinematic = true;
                }

                Transform carTr = vehicle.transform;
                Vector3 carFwd = carTr.forward;
                carFwd.y = 0f;
                if (carFwd.sqrMagnitude < 0.001f) carFwd = Vector3.forward;
                carFwd.Normalize();
                Vector3 carRight = Vector3.Cross(Vector3.up, carFwd).normalized;

                VehicleRig rig = vehicle.GetComponentInChildren<VehicleRig>(true);
                CoachStyle style = rig != null ? rig.Style : CoachStyle.Classic;
                Chassis ch = Chassis.Of(style);
                float halfW = ch.width * 0.5f;
                float baseSeatZ = style == CoachStyle.Van ? 0.86f : style == CoachStyle.Pickup ? 0.12f : style == CoachStyle.GT ? -0.086f : -0.25f;
                VehicleOccupants.GetSteeringWheelSpec(style, out Vector3 swCenter, out _, out _);
                float seatZ = Mathf.Clamp(swCenter.z - 0.50f, baseSeatZ - 0.04f, swCenter.z - 0.42f);

                // 0. Spawn articulated paint-matched door(s) + keep the EXACT Mixamo driver/passenger SEATED inside (ZERO pop!)
                leftDoor = HijackSwingingDoor.Attach(vehicle, leftSide: true);
                if (evictedOccupants.HasPassenger)
                {
                    rightDoor = HijackSwingingDoor.Attach(vehicle, leftSide: false);
                }
                (driverActor, paxActor) = VehicleHijackEjection.SpawnStagedOccupants(
                    carTr, evictedOccupants, vehicle, startSeatedInside: true);

                footController.SetMovementEnabled(false);

                // 1. SMOOTH APPROACH TO DRIVER'S DOOR (zero player teleport!)
                // Stand cleanly behind the open door swing (even on long Coupe/GT doors) & clear of the driver's pull-out lane
                float standAft = (style == CoachStyle.Coupe || style == CoachStyle.GT) ? 0.46f : 0.38f;
                Vector3 doorStandPos = carTr.position - carRight * (halfW + 0.60f) + carFwd * (seatZ - standAft);
                doorStandPos.y = footController.transform.position.y;
                Quaternion faceDoorRot = Quaternion.LookRotation((carRight + carFwd * 0.28f).normalized, Vector3.up);

                // If player pressed Drive from the right side of the car, arc cleanly around the closer bumper first
                Vector3 relPlayer = footController.transform.position - carTr.position;
                if (Vector3.Dot(relPlayer, carRight) > 0.15f)
                {
                    float bumperSign = Vector3.Dot(relPlayer, carFwd) >= 0f ? 1f : -1f;
                    Vector3 bumperWp = carTr.position + carFwd * (bumperSign * (ch.length * 0.5f + 0.58f)) - carRight * (halfW + 0.54f);
                    yield return WalkPlayerSmoothlyTo(bumperWp, carTr.position, playerCc, maxDuration: 0.58f, arriveDist: 0.34f);
                }

                yield return WalkPlayerSmoothlyTo(doorStandPos, carTr.position + carFwd * seatZ, playerCc, maxDuration: 0.65f, arriveDist: 0.16f);

                // Smoothly turn to face the left door handle
                float turnT = 0f;
                while (turnT < 0.12f && vehicle != null)
                {
                    float dt = Time.deltaTime;
                    turnT += dt;
                    footController.transform.rotation = Quaternion.Slerp(footController.transform.rotation, faceDoorRot, 1f - Mathf.Exp(-18f * dt));
                    footController.SetExternalLocomotionVisual(0f, true, false);
                    footController.Humanoid?.SetLocomotion(0f, true, 0f);
                    yield return null;
                }

                // 2. REACH FOR CHROME HANDLE & SWING DRIVER DOOR WIDE OPEN (0° -> +68°)
                if (leftDoor != null && footController.Humanoid != null)
                {
                    footController.Humanoid.PlayDoorReach(leftDoor.HandleTransform, duration: 0.46f, reachTime: 0.11f);
                }
                yield return new WaitForSeconds(0.10f);

                GameFeelAudio.PlayCarDoorOpenAndClose();
                vehicle.TriggerDoorSuspensionJolt(leftSide: true, strength: 0.95f);
                leftDoor?.Open(68f, speedDegPerSec: 320f);
                driverActor?.NotifyDoorOpened(footController.transform.position);
                yield return new WaitForSeconds(0.22f);

                // 3. GRAB & CONTINUOUSLY PULL DRIVER OUT OF SEAT THROUGH OPEN DOOR ONTO ASPHALT!
                //    At the same beat, any front passenger opens the right door & steps out onto the street!
                footController.Humanoid?.PlayPunch();
                vehicle.TriggerDoorSuspensionJolt(leftSide: true, strength: 1.45f);
                cameraRig?.AddLandingDip(0.15f);
                driverActor?.BeginPullOut();

                yield return new WaitForSeconds(0.12f);
                if (paxActor != null)
                {
                    rightDoor?.Open(-64f, speedDegPerSec: 320f);
                    paxActor.BeginPassengerBailOut(fromSeated: true);
                }

                // Let the player watch the driver get pulled continuously out of the seat & hit the street
                yield return new WaitForSeconds(evictedOccupants.HasPassenger ? 0.44f : 0.38f);

                // 4. PLAYER STEPS TO OPEN THRESHOLD, DUCKS INTO DRIVER SEAT (ZERO ROOF CLIP / ZERO POP!) & SLAMS DOOR SHUT
                if (playerCc != null) playerCc.enabled = false;
                Vector3 stepFrom = footController.transform.position;
                Vector3 thresholdPos = carTr.position - carRight * (halfW + 0.28f) + carFwd * (seatZ - 0.04f);
                thresholdPos.y = stepFrom.y;
                float seatHeight = Mathf.Clamp(ch.height - 1.01f, 0.266f, 0.68f);
                Vector3 seatEntryPos = carTr.TransformPoint(new Vector3(-0.38f, seatHeight, seatZ));

                // 4a. Step cleanly to the open door sill (outside roofline)
                float stepDurA = 0.14f;
                float stepT = 0f;
                while (stepT < stepDurA && vehicle != null)
                {
                    float dt = Time.deltaTime;
                    stepT += dt;
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stepT / stepDurA));
                    footController.transform.position = Vector3.Lerp(stepFrom, thresholdPos, u);
                    footController.transform.rotation = Quaternion.Slerp(
                        faceDoorRot,
                        Quaternion.LookRotation((carRight * 0.85f + carFwd * 0.52f).normalized, Vector3.up),
                        u);
                    footController.SetExternalLocomotionVisual(2.2f, true, false);
                    footController.Humanoid?.SetLocomotion(2.2f, true, 0f, carRight);
                    yield return null;
                }

                // 4b. Duck into seated posture while sliding into driver's seat so head clears roofline cleanly
                footController.SetExternalLocomotionVisual(0f, true, false);
                footController.Humanoid?.SetLocomotion(0f, true, 0f);
                footController.Humanoid?.SetSitting(true, driving: false);
                float stepDurB = 0.16f;
                stepT = 0f;
                Quaternion midRot = footController.transform.rotation;
                Quaternion fwdRot = Quaternion.LookRotation(carFwd, Vector3.up);
                while (stepT < stepDurB && vehicle != null)
                {
                    float dt = Time.deltaTime;
                    stepT += dt;
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stepT / stepDurB));
                    footController.transform.position = Vector3.Lerp(thresholdPos, seatEntryPos, u);
                    footController.transform.rotation = Quaternion.Slerp(midRot, fwdRot, u);
                    yield return null;
                }
            }
            finally
            {
                // Safety: restore foot humanoid upright state before handing off to SeatedDriverRoot or OnFoot
                footController?.Humanoid?.SetSitting(false, driving: false);
                // Ensure occupants aren't left frozen inside if interrupted
                if (driverActor != null && driverActor.IsSeatedOrBeingPulled) driverActor.BeginPullOut();
                if (paxActor != null && paxActor.IsSteppingOut) paxActor.BeginPassengerBailOut(fromSeated: true);
                if (playerCc != null && playerCcWasEnabled && CurrentMode == ControlMode.OnFoot) playerCc.enabled = true;
                if (vehRb != null && !wasKinematic)
                {
                    vehRb.isKinematic = false;
                }
                _isHijackingVehicle = false;
            }

            if (vehicle != null)
            {
                TryEnterVehicle(vehicle, snapCamera: false);
                // Slam left door shut behind Deniz & close passenger door cleanly after passenger clears it!
                leftDoor?.CloseAndDestroy(delaySeconds: 0.02f, speedDegPerSec: 360f);
                rightDoor?.CloseAndDestroy(delaySeconds: 0.35f, speedDegPerSec: 320f);
                onSeated?.Invoke();
            }
            else
            {
                if (leftDoor != null) Destroy(leftDoor.gameObject);
                if (rightDoor != null) Destroy(rightDoor.gameObject);
                if (footController != null) footController.SetMovementEnabled(!IsModalLocked);
            }
        }

        private System.Collections.IEnumerator WalkPlayerSmoothlyTo(
            Vector3 targetPos,
            Vector3 lookRefPos,
            CharacterController cc,
            float maxDuration,
            float arriveDist)
        {
            float elapsed = 0f;
            while (elapsed < maxDuration && footController != null)
            {
                Vector3 delta = targetPos - footController.transform.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist <= arriveDist) break;

                float dt = Time.deltaTime;
                elapsed += dt;
                Vector3 dir = delta / Mathf.Max(0.001f, dist);
                float spd = Mathf.Clamp(dist * 5.2f, 1.85f, 3.65f);

                footController.transform.rotation = Quaternion.Slerp(
                    footController.transform.rotation,
                    Quaternion.LookRotation(dir, Vector3.up),
                    1f - Mathf.Exp(-14f * dt));

                if (cc != null && cc.enabled)
                {
                    cc.Move((dir * spd + Vector3.down * 4.5f) * dt);
                }
                else
                {
                    Vector3 p = footController.transform.position + dir * (spd * dt);
                    footController.transform.position = p;
                }

                footController.SetExternalLocomotionVisual(spd, true, spd > 3.1f);
                footController.Humanoid?.SetLocomotion(spd, true, 0f, dir);
                yield return null;
            }
        }

        public void TryEnterVehicle()
        {
            TryEnterVehicle(playerSedan, snapCamera: false);
        }

        public void TryEnterVehicle(SedanVehicleController v, bool snapCamera = false)
        {
            if (v == null) return;

            ClearActiveSport();
            ClearActiveSeatImmediate();

            if (_currentVehicle != null && _currentVehicle != v)
            {
                _currentVehicle.SetPlayerDriving(false);
            }

            _currentVehicle = v;
            CurrentMode = ControlMode.Driving;
            _closestWithin4m = null;
            SetNearestInteractable(null);

            if (footController != null)
            {
                footController.SetCharacterActive(false);
            }

            _currentVehicle.SetPlayerDriving(true);
            _currentVehicle.SetInputLocked(IsModalLocked);
            if (!snapCamera)
            {
                GameFeelAudio.PlayCarDoorOpenAndClose();
                _currentVehicle.TriggerDoorSuspensionJolt(leftSide: true, strength: 1.0f);
                cameraRig?.AddLandingDip(0.18f);
            }

            if (cameraRig != null)
            {
                cameraRig.SetSeatedMode(false);
                cameraRig.SetTarget(_currentVehicle.transform, drivingMode: true, snapBehindTarget: snapCamera);
            }

            OnModeChanged?.Invoke(CurrentMode);
            OnEnteredVehicle?.Invoke(_currentVehicle);
        }

        private void HandleCycleCameraPressed()
        {
            if (IsModalLocked || cameraRig == null) return;
            cameraRig.CycleCameraPreset();
            GameFeelAudio.PlayUiClick();
            RaiseStatusMessage($"🎥 {cameraRig.GetCameraPresetLabel(IsEn)}");
        }

        public void TryExitVehicle()
        {
            SedanVehicleController activeVeh = _currentVehicle != null ? _currentVehicle : playerSedan;
            if (activeVeh == null || footController == null) return;

            float exitSpeedKmh = activeVeh.SpeedKmh;
            bool highSpeedBailOut = exitSpeedKmh > vehicleExitMaxSpeedKmh;
            Vector3 carVel = Vector3.zero;
            Rigidbody carRb = activeVeh.GetComponent<Rigidbody>();
            if (carRb != null) carVel = carRb.linearVelocity;

            Vector3 exitPos = activeVeh.GetSafeExitPosition();
            Vector3 flatFwd = activeVeh.transform.forward;
            flatFwd.y = 0f;
            Quaternion exitRot = flatFwd.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(flatFwd.normalized, Vector3.up)
                : Quaternion.Euler(0f, activeVeh.transform.eulerAngles.y, 0f);

            activeVeh.SetPlayerDriving(false);
            // Preserve forward coasting momentum when player bails out of a speeding car GTA-style!
            if (highSpeedBailOut && carRb != null)
            {
                carRb.linearVelocity = carVel * 0.88f;
            }

            _currentVehicle = null;
            SetNearestInteractable(null);

            footController.SetCharacterActive(true);
            footController.TeleportTo(exitPos, exitRot);
            footController.SetMovementEnabled(!IsModalLocked);

            CurrentMode = ControlMode.OnFoot;
            if (cameraRig != null)
            {
                cameraRig.SetSeatedMode(false);
                cameraRig.SetTarget(footController.transform, drivingMode: false, snapBehindTarget: false);
            }

            OnModeChanged?.Invoke(CurrentMode);
            OnExitedVehicle?.Invoke(activeVeh);

            if (highSpeedBailOut)
            {
                footController.TriggerVehicleBailOut(carVel, exitSpeedKmh);
            }
            else
            {
                GameFeelAudio.PlayCarDoorClose();
                activeVeh.TriggerDoorSuspensionJolt(leftSide: true, strength: 0.82f);
                cameraRig?.AddLandingDip(0.14f);
            }
        }

        public void TrySitOnSeat(SeatInteractable seat)
        {
            if (footController == null || seat == null || seat.IsOccupied || _isSeatTransitioning)
            {
                return;
            }

            _seatApproachPos = footController.transform.position;
            _seatApproachRot = footController.transform.rotation;
            _currentSeat = seat;
            _currentSeat.SetOccupied(true);
            _seatedEnteredTime = Time.time;

            CurrentMode = ControlMode.Seated;
            _closestWithin4m = null;
            SetNearestInteractable(null);

            footController.SetSeatedState(true);
            if (footController.Humanoid != null)
            {
                footController.Humanoid.SetSitting(true, driving: false);
                footController.Humanoid.SetSeatContact(SeatFloor(seat.SitPoint), 0f);
            }

            if (cameraRig != null)
            {
                cameraRig.SetSeatedMode(true);
            }

            if (_seatRoutine != null)
            {
                StopCoroutine(_seatRoutine);
            }
            _seatRoutine = StartCoroutine(SitBlendRoutine(seat.SitPoint.position, seat.SitPoint.rotation));

            OnModeChanged?.Invoke(CurrentMode);
        }

        public void TryStandUp()
        {
            if (CurrentMode != ControlMode.Seated || _isSeatTransitioning || footController == null)
            {
                return;
            }

            Transform sitPt = _currentSeat != null ? _currentSeat.SitPoint : footController.transform;
            Vector3 flatForward = sitPt.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.forward;
            }
            flatForward.Normalize();

            Quaternion standRot = Quaternion.LookRotation(flatForward, Vector3.up);
            Vector3 candidate = sitPt.position + flatForward * 0.6f;
            candidate.y = _seatApproachPos.y;

            Vector3 rayOrigin = new Vector3(candidate.x, sitPt.position.y + 0.45f, candidate.z);
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit floorHit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (floorHit.point.y < sitPt.position.y - 0.15f)
                {
                    candidate.y = floorHit.point.y + 0.02f;
                }
            }

            Vector3 capBottom = candidate + Vector3.up * 0.46f;
            Vector3 capTop = candidate + Vector3.up * 1.42f;
            bool capsuleFree = !Physics.CheckCapsule(capBottom, capTop, 0.34f, ~0, QueryTriggerInteraction.Ignore);
            Vector3 finalPos = capsuleFree ? candidate : _seatApproachPos;

            if (cameraRig != null)
            {
                cameraRig.SetSeatedMode(false);
            }

            if (_seatRoutine != null)
            {
                StopCoroutine(_seatRoutine);
            }
            _seatRoutine = StartCoroutine(StandUpRoutine(finalPos, standRot));
        }

        private IEnumerator SitBlendRoutine(Vector3 targetPos, Quaternion targetRot)
        {
            _isSeatTransitioning = true;
            Vector3 startPos = footController.transform.position;
            Quaternion startRot = footController.transform.rotation;
            float floor = _currentSeat != null ? SeatFloor(_currentSeat.SitPoint) : _seatApproachPos.y;
            float duration = Mathf.Max(0.54f, seatTransitionSeconds);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                footController.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPos, targetPos, t),
                    Quaternion.Slerp(startRot, targetRot, Mathf.SmoothStep(0f, 1f, elapsed / (duration * 0.66f))));
                footController.Humanoid?.SetSeatContact(floor, t);
                yield return null;
            }

            footController.transform.SetPositionAndRotation(targetPos, targetRot);
            footController.Humanoid?.SetSeatContact(floor, 1f);
            _isSeatTransitioning = false;
            _seatRoutine = null;
        }

        private IEnumerator StandUpRoutine(Vector3 targetPos, Quaternion targetRot)
        {
            _isSeatTransitioning = true;
            Vector3 startPos = footController.transform.position;
            Quaternion startRot = footController.transform.rotation;
            float floor = _currentSeat != null ? SeatFloor(_currentSeat.SitPoint) : targetPos.y;
            float duration = Mathf.Max(0.51f, seatTransitionSeconds);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                footController.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPos, targetPos, t),
                    Quaternion.Slerp(startRot, targetRot, t));
                footController.Humanoid?.SetSeatContact(floor, 1f - t);
                yield return null;
            }

            if (_currentSeat != null)
            {
                _currentSeat.SetOccupied(false);
                _currentSeat = null;
            }

            footController.SetSeatedState(false);
            footController.Humanoid?.SetSitting(false, driving: false);
            footController.TeleportTo(targetPos, targetRot);
            footController.SetMovementEnabled(!IsModalLocked);

            _isSeatTransitioning = false;
            _seatRoutine = null;
            CurrentMode = ControlMode.OnFoot;
            OnModeChanged?.Invoke(CurrentMode);
        }

        private float SeatFloor(Transform seat)
        {
            Vector3 origin = seat.position + seat.forward * 0.47f + Vector3.up * 0.2f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1.35f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && hit.point.y < seat.position.y - 0.30f)
                return hit.point.y;
            return _seatApproachPos.y;
        }

        private void ClearActiveSeatImmediate()
        {
            if (_seatRoutine != null)
            {
                StopCoroutine(_seatRoutine);
                _seatRoutine = null;
            }

            _isSeatTransitioning = false;

            if (_currentSeat != null)
            {
                _currentSeat.SetOccupied(false);
                _currentSeat = null;
            }

            if (footController != null && footController.Humanoid != null)
            {
                footController.Humanoid.SetSitting(false, driving: false);
            }

            if (cameraRig != null)
            {
                cameraRig.SetSeatedMode(false);
            }
        }

        public void SetOnFootMode(bool snapCamera)
        {
            ClearActiveSport();
            ClearActiveSeatImmediate();
            CurrentMode = ControlMode.OnFoot;

            if (_currentBicycle != null)
            {
                _currentBicycle.HoldStartGridLock = false;
                _currentBicycle.SetOffTrackDrag(1f);
                _currentBicycle.SetTrackSuperbikeMode(false);
                _currentBicycle.Release();
                _currentBicycle = null;
            }
            if (_currentVehicle != null)
            {
                _currentVehicle.SetPlayerDriving(false);
                _currentVehicle = null;
            }
            if (playerSedan != null)
            {
                playerSedan.SetPlayerDriving(false);
            }

            if (footController != null)
            {
                if (footController.Humanoid != null)
                {
                    footController.Humanoid.SetCycling(false);
                    footController.Humanoid.SetSitting(false, driving: false);
                }
                footController.SetSeatedState(false);
                // Ensure upright standing orientation (clears any leftover motorcycle bank/pitch roll!)
                Vector3 eul = footController.transform.eulerAngles;
                footController.transform.rotation = Quaternion.Euler(0f, eul.y, 0f);
                footController.SetCharacterActive(true);
                footController.SetMovementEnabled(!IsModalLocked);
                if (cameraRig != null)
                {
                    cameraRig.SetTarget(footController.transform, drivingMode: false, snapBehindTarget: snapCamera);
                }
            }

            OnModeChanged?.Invoke(CurrentMode);
        }

        public void ForceVehicleMode(bool snapCamera)
        {
            if (playerSedan == null) return;

            ClearActiveSport();
            ClearActiveSeatImmediate();

            if (_currentBicycle != null)
            {
                _currentBicycle.HoldStartGridLock = false;
                _currentBicycle.SetOffTrackDrag(1f);
                _currentBicycle.SetTrackSuperbikeMode(false);
                _currentBicycle.Release();
                _currentBicycle = null;
            }
            if (_currentVehicle != null && _currentVehicle != playerSedan)
            {
                _currentVehicle.SetPlayerDriving(false);
            }

            _currentVehicle = playerSedan;
            CurrentMode = ControlMode.Driving;

            if (footController != null)
            {
                footController.SetCharacterActive(false);
            }

            _currentVehicle.SetPlayerDriving(true);
            _currentVehicle.SetInputLocked(IsModalLocked);
            if (!snapCamera)
            {
                GameFeelAudio.PlayCarDoorOpenAndClose();
                _currentVehicle.TriggerDoorSuspensionJolt(leftSide: true, strength: 1.0f);
                cameraRig?.AddLandingDip(0.18f);
            }

            if (cameraRig != null)
            {
                cameraRig.SetTarget(_currentVehicle.transform, drivingMode: true, snapBehindTarget: snapCamera);
            }

            OnModeChanged?.Invoke(CurrentMode);
        }

        public bool ForceMountBicycle(BicycleController bicycle, Vector3 worldPos, Quaternion worldRot)
        {
            if (bicycle == null || footController == null) return false;

            if (_currentVehicle != null)
            {
                _currentVehicle.SetPlayerDriving(false);
                _currentVehicle = null;
            }
            if (_currentBicycle != null && _currentBicycle != bicycle)
            {
                _currentBicycle.Release();
                _currentBicycle = null;
            }
            ClearActiveSport();
            ClearActiveSeatImmediate();

            footController.SetCharacterActive(true);
            footController.TeleportTo(worldPos, worldRot);
            bicycle.TeleportBike(worldPos, worldRot, zeroSpeed: true);

            _currentBicycle = bicycle;
            bicycle.Mount(footController);
            SetSportMode(ControlMode.Cycling, bicycle.transform);
            if (cameraRig != null)
            {
                cameraRig.SetTarget(bicycle.transform, drivingMode: true, snapBehindTarget: true);
            }
            return true;
        }

        public void ForceDismountBicycleImmediate(Vector3 footPos, Quaternion footRot)
        {
            if (_currentBicycle != null)
            {
                _currentBicycle.HoldStartGridLock = false;
                _currentBicycle.SetOffTrackDrag(1f);
                _currentBicycle.SetTrackSuperbikeMode(false);
                _currentBicycle.Release();
                _currentBicycle = null;
            }
            ClearActiveSport();
            if (footController != null)
            {
                if (footController.Humanoid != null)
                {
                    footController.Humanoid.SetCycling(false);
                    footController.Humanoid.SetSitting(false, driving: false);
                }
                footController.SetSeatedState(false);
                Quaternion uprightRot = Quaternion.Euler(0f, footRot.eulerAngles.y, 0f);
                footController.SetCharacterActive(true);
                footController.TeleportTo(footPos, uprightRot);
                SetSportMode(ControlMode.OnFoot, footController.transform);
                footController.SetMovementEnabled(!IsModalLocked);
            }
        }
    }
}
