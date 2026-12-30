using OurWorld.IslandRules;
using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OurWorld.Vehicle
{
    public enum VehicleRoadSurface
    {
        Asphalt = 0,
        Cobblestone = 1,
        OffroadGrass = 2,
        Sand = 3
    }

    [Serializable]
    public class AxleInfo
    {
        public WheelCollider leftWheel;
        public WheelCollider rightWheel;
        public Transform leftWheelVisual;
        public Transform rightWheelVisual;
        public bool motor;
        public bool steering;
    }

    /// <summary>
    /// Realistic WheelCollider vehicle controller with torque curve, 5-speed automatic gearbox,
    /// aerodynamic drag, Ackermann speed-sensitive steering, 60/40 ABS braking, handbrake drift,
    /// fuel tank consumption (~15 min full tank), night-aware headlights, collision impulse reporting,
    /// and seated driver + steering wheel animation.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(Rigidbody))]
    public partial class SedanVehicleController : MonoBehaviour
    {
        [Header("Axles (Unity 6 WheelCollider Tutorial Pattern)")]
        [SerializeField] private List<AxleInfo> axleInfos = new List<AxleInfo>();

        [Header("Drivetrain")]
        [SerializeField] private float idleRpm = 850f;
        [SerializeField] private float redlineRpm = 6500f;
        [SerializeField] private float upshiftRpm = 5800f;
        [SerializeField] private float downshiftRpm = 2200f;
        [SerializeField] private float shiftDuration = 0.25f;
        [SerializeField] private float finalDriveRatio = 3.9f;
        [SerializeField] private float drivetrainEfficiency = 0.85f;
        [SerializeField] private float[] gearRatios = { 3.6f, 2.2f, 1.5f, 1.15f, 0.92f };
        [SerializeField] private float reverseGearRatio = 3.4f;
        [SerializeField] private float maxReverseSpeedKmh = 25f;

        [Header("Fuel")]
        [SerializeField] private float fuel = 0.8f;

        [Header("Braking & Aerodynamics")]
        [SerializeField] private float maxBrakeTorque = 3200f;
        [SerializeField] private float parkedBrakeTorque = 3800f;
        [SerializeField] private float frontBrakeBias = 0.6f;
        [SerializeField] private float absSlipThreshold = 0.35f;
        [SerializeField] private float airDensity = 1.2f;
        [SerializeField] private float dragCoefficient = 0.30f;
        [SerializeField] private float frontalArea = 2.2f;
        [SerializeField] private float rollingResistanceFactor = 12f;

        [Header("Ackermann Steering")]
        [SerializeField] private float wheelbase = 2.70f;
        [SerializeField] private float trackWidth = 1.68f;
        [SerializeField] private float maxSteeringAngleLowSpeed = 36f;
        [SerializeField] private float maxSteeringAngleHighSpeed = 9f;
        [SerializeField] private float steerRateLowSpeed = 120f;
        [SerializeField] private float steerRateHighSpeed = 60f;

        [Header("Tyre Drift & Stability")]
        [SerializeField] private float baseRearSidewaysStiffness = 1.8f;
        [SerializeField] private float handbrakeRearSidewaysStiffness = 0.9f;
        [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, -0.42f, 0.08f);
        [SerializeField] private float antiRollForce = 4200f;
        [SerializeField] private float downforceFactor = 16f;

        [Header("Entry / Exit Points")]
        [SerializeField] private Transform leftExitPoint;
        [SerializeField] private Transform rightExitPoint;

        [Header("Visuals & Seated Driver")]
        [SerializeField] private Transform bodyVisualRoot;
        [SerializeField] private GameObject seatedDriverObject;
        [SerializeField] private Transform steeringWheelTransform;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Rigidbody _rb;
        private InteractableTrigger _selfTrigger;
        private VehicleDamageSystem _damageSystem;
        private readonly Collider[] _pedOverlapBuffer = new Collider[24];
        private float _rammedCoastTimer;
        private bool _isPlayerDriving;
        private bool _inputLocked;
        private bool _warnedEmptyFuel;
        private float _currentSteerAngle;
        private float _shiftTimer;
        private float _shiftCooldown;
        private float _currentRearSidewaysStiffness = 1.8f;

        private Vector3 _prevVelocity;
        private float _bodyPitch;
        private float _bodyRoll;
        private float _shiftPitchKick;
        private OurWorld.CameraSystem.ThirdPersonCameraRig _cachedCamRig;
        private bool _nitroVisualActive;

        // Real-world detail state: car alarm, water hydro-lock flooding, rain spray, driver crash cooldown,
        // road surface feel, progressive dirt accumulation, turn signals / emergency hazards, and tire skid marks
        private float _alarmTimer;
        private float _alarmPulseTimer;
        private bool _alarmFlashOn;
        private bool _alarmHighTone;
        private float _deepWaterSubmergeTime;
        private float _waterFloodTimer;
        private float _wetSprayTimer;
        private float _driverCrashHurtCooldown;
        private float _lastRecklessHitTime = -99f;
        private EngineAudio _engineAudio;
        private float _surfaceSampleTimer;
        private readonly DriveResponse _response = new DriveResponse();
        private int _nitroStage;
        public float TurboBoost => _response.Boost;
        private float _offroadDustTimer;
        private float _dirtiness01;
        private float _appliedDirtiness = -1f;
        private int _manualSignalState; // -1 = left, 0 = off, +1 = right, 2 = 4-way hazards
        private bool _signalTurnEngaged;
        private float _blinkerTimer;
        private bool _blinkerPhaseOn;
        private bool _blinkerWasActive;
        private readonly List<Renderer> _leftSignalRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _rightSignalRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _paintBodyRenderers = new List<Renderer>(8);

        private readonly List<Renderer> _headlightRenderers = new List<Renderer>();
        private readonly List<Renderer> _taillightRenderers = new List<Renderer>();
        private readonly List<Color> _taillightBaseEmissions = new List<Color>();
        private readonly List<Renderer> _reverseRenderers = new List<Renderer>();
        private MaterialPropertyBlock _mpb;
        private readonly Dictionary<Renderer, Material[]> _lightOriginalMaterials = new Dictionary<Renderer, Material[]>(16);
        private bool _lastBrakingVisual;
        private bool _lastReversingVisual;
        private bool _lastHeadlightOnVisual;
        private bool _headlightsInitialized;
        private bool _lightsCached;
        private bool _headlightsManualOverride;
        private bool _headlightsManualState;
        private float _nitroCharge = 1.0f;
        private float _nitroFxTimer;
        private float _driftSmokeTimer;
        private float _exhaustWispTimer;
        private float _driftStreakSeconds;
        private float _driftGraceTimer;
        private float _burnoutCharge01;
        private bool _wasNitroEmptyWarned;
        public bool IsAllWheelsAirborne { get; private set; }

        private ProceduralHumanoid _seatedDriverHumanoid;
        private Light _headlightBeam;
        private Quaternion _steeringWheelBaseRot = Quaternion.identity;
        private bool _steeringWheelCached;
        private bool _cockpitUpgraded;
        private static Material _sharedCockpitGaugeMat;
        private static Material _sharedCargoWoodMat;
        private static Material _sharedCargoStrapMat;
        private static Material _sharedCargoWarmBoxMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSharedVehicleVisualMats()
        {
            _sharedCockpitGaugeMat = null;
            _sharedCargoWoodMat = null;
            _sharedCargoStrapMat = null;
            _sharedCargoWarmBoxMat = null;
        }
        private bool _wheelVisualsSynced;

        // Phase 2 Tuning & Car Wash state + Phase 4 Oto Galeri vehicle spec
        private float _tuningTurboMult = 1.0f;
        private float _dealershipTorqueMult = 1.0f;
        private float _tuningBrakeMult = 1.0f;
        private VehicleRig _rig;

        private GameObject _spoilerObj;
        private GameObject _roofRackObj;
        private GameObject _aeroKitObj;
        private GameObject _sportExhaustObj;
        private GameObject _customNeonObj;
        private Light _customNeonLight;
        private float _baseBodyVisualY;
        private bool _hasCachedBodyY;

        public static readonly Color[] TuningNeonColors =
        {
            Color.clear,
            new Color(0.10f, 0.94f, 0.90f), // 1: Turkuaz Neon
            new Color(1.00f, 0.18f, 0.22f), // 2: Ateş Kırmızısı
            new Color(0.20f, 0.52f, 1.00f), // 3: Boğaz Mavisi
            new Color(0.76f, 0.24f, 1.00f), // 4: Mor Neon
            new Color(1.00f, 0.80f, 0.18f)  // 5: Altın Sarısı
        };

        public static readonly string[] CustomLicensePlates =
        {
            "34 GRD 01",
            "34 SBY 34",
            "34 TRB 99",
            "34 BOS 34",
            "34 DRF 07",
            "34 IST 53"
        };

        public struct DynoStats
        {
            public int Horsepower;
            public int TopSpeedKmh;
            public float ZeroToHundredSec;
            public int HandlingScore;
            public string ClassTier;
        }

        public static DynoStats ComputeDynoStats(SaveData d)
        {
            // Same calculator the physics use, so the sheet is what the car really does.
            var sheet = OurWorld.Automotive.VehicleGarage.Sheet(d ?? (d = new SaveData()), OurWorld.Automotive.VehicleGarage.RecordFor(d), false);
            return new DynoStats
            {
                Horsepower = sheet.Horsepower,
                TopSpeedKmh = sheet.TopSpeed,
                ZeroToHundredSec = sheet.ZeroToHundred,
                HandlingScore = Mathf.Clamp(Mathf.RoundToInt(60f * sheet.Lateral), 20, 100),
                ClassTier = sheet.Tier
            };
        }
        private GameObject _vipLuxuryTrimRoot;
        private GameObject _seatedPassengerObj;
        private ProceduralHumanoid _seatedPassengerHumanoid;
        private GameObject _trunkCargoObj;
        private readonly List<Material> _passengerAndCargoMats = new List<Material>(6);

        public static readonly Color[] TuningPaintColors =
        {
            new Color(0.11f, 0.56f, 0.58f), // 0: İstanbul Turkuazı
            new Color(0.76f, 0.14f, 0.14f), // 1: Ateş Kırmızısı
            new Color(0.10f, 0.11f, 0.14f), // 2: Gece Siyahı
            new Color(0.94f, 0.94f, 0.92f), // 3: İnci Beyazı
            new Color(0.14f, 0.44f, 0.24f), // 4: Aydos Yeşili
            new Color(0.92f, 0.72f, 0.14f), // 5: Altın Sarısı
            new Color(0.42f, 0.18f, 0.62f), // 6: Metalik Mor
            new Color(0.16f, 0.42f, 0.82f)  // 7: Boğaz Mavisi
        };

        public static readonly Color[] TuningRimColors =
        {
            new Color(0.84f, 0.86f, 0.88f), // 0: Klasik Gümüş
            new Color(0.14f, 0.14f, 0.16f), // 1: Spor Mat Siyah
            new Color(0.92f, 0.72f, 0.22f), // 2: Altın Alaşım
            new Color(0.14f, 0.76f, 0.72f)  // 3: Turkuaz Krom
        };

        public bool IsPlayerDriving => _isPlayerDriving;
        public bool IsInputLocked => _inputLocked;
        public bool AreHeadlightsOn => _lastHeadlightOnVisual;
        public bool IsEngineFlooded => _waterFloodTimer > 0f;
        public bool IsAlarmActive => _alarmTimer > 0f;
        public VehicleRoadSurface CurrentRoadSurface { get; private set; } = VehicleRoadSurface.Asphalt;
        public bool IsRoadWet { get; private set; }
        public float Dirtiness01 => _dirtiness01;
        public bool HazardLightsActive => _manualSignalState == 2 || IsAutoEmergencyHazards();
        // Valet controls combine brake and reverse. A braking press must not become a
        // direction change while the driver is lining up. Release and press again to reverse.
        public bool HoldBrakeUntilRelease { get; set; }
        private bool _stopForward, _stopReverse;

        public float SpeedKmh => _rb != null ? _rb.linearVelocity.magnitude * 3.6f : 0f;
        public float ForwardSpeedMs => _rb != null ? Vector3.Dot(_rb.linearVelocity, transform.forward) : 0f;
        public Transform BodyVisualRoot => bodyVisualRoot;
        public List<AxleInfo> AxleInfos => axleInfos;
        public float Fuel => fuel;
        public VehicleDamageSystem CachedDamageSystem => _damageSystem;
        public bool HasSeatedPassenger => _seatedPassengerObj != null && _seatedPassengerObj.activeSelf;
        private float _careElapsed, _careDistance, _careThrottle, _careBrake;
        private SaveData OwnedCare => PlayerModeController.Instance != null &&
            PlayerModeController.Instance.PlayerSedan == this ? SaveManager.Instance?.Data : null;
        public float CareBrakeMultiplier => VehicleCare.BrakeMultiplier(OwnedCare);
        public float CareGripMultiplier => VehicleCare.GripMultiplier(OwnedCare);
        public void RepairVehicleCareVisuals() => _damageSystem?.RepairFull();

        public void SampleOwnership(float dt, float speed, float throttle, float brake)
        {
            if (dt <= 0f) return;
            SaveData data = OwnedCare;
            if (data == null) return;
            _careElapsed += dt;
            _careDistance += speed / 3.6f * dt;
            _careThrottle += throttle * dt;
            _careBrake += brake * dt;
            if (_careElapsed < .5f) return;
            float consumed = VehicleCare.DriveSample(data, _careDistance, _careElapsed, speed,
                _careThrottle / _careElapsed, _careBrake / _careElapsed);
            SetFuel(fuel - consumed * (Dynamics != null ? Dynamics.FuelUse * Condition.Fuel : 1f));
            OnDriveSample?.Invoke(_careDistance, _careElapsed, _careThrottle / _careElapsed, _careBrake / _careElapsed);
            _careElapsed = _careDistance = _careThrottle = _careBrake = 0f;
        }

        public string VehicleSaveId
        {
            get
            {
                if (_selfTrigger == null) _selfTrigger = GetComponent<InteractableTrigger>();
                if (_selfTrigger != null && !string.IsNullOrEmpty(_selfTrigger.InteractableId))
                {
                    return _selfTrigger.InteractableId;
                }
                return gameObject.name;
            }
        }

        public int CurrentGear { get; private set; }
        public float EngineRpm { get; private set; }
        public bool IsBraking { get; private set; }
        public bool IsReversing { get; private set; }
        public float CurrentThrottle { get; private set; }
        public float MaxRearSidewaysSlip { get; private set; }

        public event Action<SedanVehicleController, float> OnCollisionImpulse;

        public void ConfigureSetup(
            List<AxleInfo> axles,
            Transform bodyRoot,
            Transform leftExit,
            Transform rightExit,
            GameObject seatedDriver = null,
            Transform steeringWheel = null)
        {
            axleInfos = axles;
            bodyVisualRoot = bodyRoot;
            leftExitPoint = leftExit;
            rightExitPoint = rightExit;
            if (seatedDriver != null) seatedDriverObject = seatedDriver;
            if (steeringWheel != null) steeringWheelTransform = steeringWheel;
        }

        public void ConfigureTuning(
            float wheelbaseMeters,
            float trackWidthMeters,
            float antiRoll,
            Vector3 comOffset,
            float maxBrake = 3200f,
            float finalDrive = 3.9f)
        {
            wheelbase = wheelbaseMeters;
            trackWidth = trackWidthMeters;
            antiRollForce = antiRoll;
            centerOfMassOffset = comOffset;
            maxBrakeTorque = maxBrake;
            finalDriveRatio = finalDrive;
        }

        public void SetFuel(float normalizedFuel)
        {
            if (VehicleDamageSystem.IsInProtectedRace())
            {
                normalizedFuel = Mathf.Max(normalizedFuel, 0.20f);
            }
            fuel = Mathf.Clamp01(normalizedFuel);
            if (fuel > 0.02f)
            {
                _warnedEmptyFuel = false;
            }

            if (PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan == this &&
                SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.missionSedanFuel = fuel;
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _selfTrigger = GetComponent<InteractableTrigger>();
            _engineAudio = GetComponent<EngineAudio>();
            _damageSystem = GetComponent<VehicleDamageSystem>();
            if (_damageSystem == null)
            {
                _damageSystem = gameObject.AddComponent<VehicleDamageSystem>();
            }
            _rb.centerOfMass = centerOfMassOffset;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            EngineRpm = idleRpm;
            CurrentGear = 0;
            fuel = Mathf.Clamp01(fuel);
            _currentRearSidewaysStiffness = baseRearSidewaysStiffness;
            _mpb = new MaterialPropertyBlock();

            if (bodyVisualRoot && axleInfos?.Count == 2)
            {
                _rig = VehicleRig.Install(transform, bodyVisualRoot, WheelVisuals, VehicleRig.Model(name));
                SetDimensions(_rig.Style);
            }
            CacheVisualReferences();
            UpdateSeatedDriverVisibility();
        }

        public void NotifyRammed(float coastSeconds = 1.4f)
        {
            _rammedCoastTimer = Mathf.Max(_rammedCoastTimer, coastSeconds);
            if (_rb != null && _rb.IsSleeping())
            {
                _rb.WakeUp();
            }
            if (!_isPlayerDriving)
            {
                TriggerCarAlarm(7.5f);
            }
        }

        /// <summary>
        /// Triggers a real-world pulsating parked car alarm (flashing headlights/taillights + siren chirp + nearby witness shock).
        /// </summary>
        public void TriggerCarAlarm(float duration = 7.5f)
        {
            bool newlyTriggered = _alarmTimer <= 0.05f;
            _alarmTimer = Mathf.Max(_alarmTimer, Mathf.Clamp(duration, 2.5f, 12f));
            if (newlyTriggered)
            {
                _alarmPulseTimer = 0f;
                _alarmFlashOn = true;
                _alarmHighTone = true;
                AlertNearbyWitnessesToAlarm();
                NpcWorldAwareness.NotifyCarAlarm(transform.position);
            }
        }

        public void SilenceCarAlarm()
        {
            if (_alarmTimer <= 0f && !_alarmFlashOn) return;
            _alarmTimer = 0f;
            _alarmFlashOn = false;
            _headlightsInitialized = false;
            _lastBrakingVisual = !IsBraking;
            UpdateHeadlightState();
        }

        private void AlertNearbyWitnessesToAlarm()
        {
            bool en = LocalizationService.IsEnglish;
            int alerted = 0;
            for (int i = 0; i < TownPedestrian.ActiveCitizens.Count && alerted < 2; i++)
            {
                TownPedestrian ped = TownPedestrian.ActiveCitizens[i];
                if (ped == null || ped.IsBusyOrPanicking) continue;
                Vector3 d = ped.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 14f * 14f) continue;
                ProceduralHumanoid hum = ped.GetComponentInChildren<ProceduralHumanoid>();
                hum?.PlayStartled(1.0f, transform.position);
                if (alerted == 0)
                {
                    NpcSpeechBubbleManager.Say(
                        ped.transform,
                        ped.CitizenName,
                        en ? "Whoa! Someone's car alarm is going off!" : "Eyvah! Kimin arabasının alarmı çalıyor?!",
                        2.8f,
                        NpcBubbleMood.Alert,
                        3.5f);
                }
                alerted++;
            }
        }

        private void Start()
        {
            if (DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.OnNightStateChanged += HandleNightStateChanged;
            }
            UpdateHeadlightState();

            if (SaveManager.Instance != null && SaveManager.Instance.Data != null &&
                PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan == this)
            {
                ApplyTuningFromSave(SaveManager.Instance.Data);
                OurWorld.World.PlayerCarCustomizer.ApplyTo(gameObject);
            }
        }

        public void ApplyTuningFromSave(SaveData data)
        {
            if (data == null) return;

            int engStage = Mathf.Clamp(data.carEngineStage, 0, 3);
            int turboStage = Mathf.Clamp(Mathf.Max(data.carTurboStage, (data.carHasTurboUpgrade || data.hasTurboKit) ? 1 : 0), 0, 3);
            int brakeStage = Mathf.Clamp(data.carBrakeStage, 0, 3);
            int suspStage = Mathf.Clamp(Mathf.Max(data.carSuspensionStage, data.carHasSportSuspension ? 1 : 0), 0, 3);
            int nitroStage = Mathf.Clamp(Mathf.Max(data.carNitroStage, data.carHasNitroUpgrade ? 1 : 0), 0, 3);

            _response.Configure(turboStage, data.carHasSportExhaust);
            _nitroStage = nitroStage;
            _tuningTurboMult = 1.0f + engStage * 0.12f + turboStage * 0.11f + (data.carHasSportExhaust ? 0.04f : 0f);
            _tuningBrakeMult = 1.0f + brakeStage * 0.18f + (suspStage > 0 ? 0.08f : 0f);
            ApplyDealershipChassisFromId(data.activeOwnedVehicleId);
            baseRearSidewaysStiffness = 1.65f + suspStage * 0.30f + (data.carHasAeroKit ? 0.12f : 0f);
            if (PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan == this)
                ApplyDynamics(OurWorld.Automotive.VehicleGarage.ProfileFor(data));
            if (nitroStage > 0)
            {
                _nitroCharge = Mathf.Max(_nitroCharge, 1.0f);
            }

            // 1. Live Body Paint + Paint Finish (0=Gloss, 1=Matte, 2=Metallic, 3=Chrome) + Window Tint (0..3)
            bool useVipPaint = data.ownsIapLuxuryGarageBoat && data.equippedVipCarFinish > 0;
            bool useStandardPaint = !useVipPaint && data.carPaintIndex >= 0 && data.carPaintIndex < TuningPaintColors.Length;
            bool applyPaint = useVipPaint || useStandardPaint || data.carPaintFinish > 0;
            if (bodyVisualRoot != null)
            {
                Color paint = useStandardPaint ? TuningPaintColors[data.carPaintIndex] : new Color(0.14f, 0.56f, 0.58f);
                float metallic = 0.24f;
                float smoothness = 0.84f;
                if (useVipPaint)
                {
                    metallic = 0.88f;
                    smoothness = 0.94f;
                    paint = data.equippedVipCarFinish switch
                    {
                        1 => new Color(0.96f, 0.78f, 0.24f), // Gold Chrome
                        2 => new Color(0.24f, 0.12f, 0.44f), // Midnight Pearl Violet
                        _ => new Color(0.08f, 0.56f, 0.38f)  // Emerald Gloss
                    };
                }
                else
                {
                    switch (Mathf.Clamp(data.carPaintFinish, 0, 3))
                    {
                        case 1: metallic = 0.05f; smoothness = 0.22f; break; // Matte
                        case 2: metallic = 0.62f; smoothness = 0.88f; break; // Metallic
                        case 3: metallic = 0.94f; smoothness = 0.96f; break; // Chrome / Mirror
                        default: metallic = 0.22f; smoothness = 0.84f; break; // Gloss
                    }
                }

                Color tintCol = Mathf.Clamp(data.carWindowTintLevel, 0, 3) switch
                {
                    1 => new Color(0.18f, 0.24f, 0.30f, 0.72f),
                    2 => new Color(0.08f, 0.10f, 0.14f, 0.88f),
                    3 => new Color(0.02f, 0.03f, 0.04f, 0.96f),
                    _ => new Color(0.32f, 0.44f, 0.54f, 0.52f)
                };

                Renderer[] renderers = bodyVisualRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null) continue;
                    string n = r.gameObject.name;

                    // Window Tint live update
                    if (n.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (data.carWindowTintLevel > 0)
                        {
                            Material[] wMats = r.materials;
                            for (int m = 0; m < wMats.Length; m++)
                            {
                                if (wMats[m] == null) continue;
                                if (wMats[m].HasProperty("_BaseColor")) wMats[m].SetColor("_BaseColor", tintCol);
                                if (wMats[m].HasProperty("_Color")) wMats[m].SetColor("_Color", tintCol);
                            }
                            r.materials = wMats;
                        }
                        continue;
                    }

                    if (!applyPaint) continue;
                    if (n.IndexOf("Headlight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Taillight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Reverse", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Spoiler", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("RoofRack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("AeroKit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("SportExhaust", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("CustomNeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("VipLuxury", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Driver", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }

                    Material[] mats = r.materials;
                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null) continue;
                        // Trim, chrome and glass share the body mesh and must keep their own look.
                        if (OurWorld.Automotive.VehicleLookApplier.IsPaint(r, mat))
                        {
                            if (useStandardPaint || useVipPaint)
                            {
                                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", paint);
                                if (mat.HasProperty("_Color")) mat.SetColor("_Color", paint);
                            }
                            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                            if (data.carPaintFinish != 1) UrpRealismLightingOverhaul.EnableClearcoatOnMaterial(mat);
                            changed = true;
                        }
                    }
                    if (changed) r.materials = mats;
                }

                // Single-source ride height drop (coilover drop or Auto Service lowered mod — never double-stacked!)
                if (!_hasCachedBodyY)
                {
                    _baseBodyVisualY = bodyVisualRoot.localPosition.y;
                    _hasCachedBodyY = true;
                }
                float dropY = Mathf.Max(
                    Mathf.Clamp(data.carSuspensionDrop, 0, 2) * 0.042f,
                    data.playerCarLowered ? 0.07f : 0f);
                Vector3 blp = bodyVisualRoot.localPosition;
                blp.y = _baseBodyVisualY - dropY;
                bodyVisualRoot.localPosition = blp;
            }

            // 2. Custom Alloy Rims on all 4 wheels
            if (data.carRimIndex >= 0 && data.carRimIndex < TuningRimColors.Length)
            {
                Color rimCol = TuningRimColors[data.carRimIndex];
                for (int i = 0; i < axleInfos.Count; i++)
                {
                    TintWheelRim(axleInfos[i].leftWheelVisual, rimCol);
                    TintWheelRim(axleInfos[i].rightWheelVisual, rimCol);
                }
            }

            // 3. Headlight Kit (0=Warm, 1=Ice Xenon, 2=Golden Rally)
            if (_headlightBeam != null)
            {
                _headlightBeam.color = data.carHeadlightMode == 1
                    ? new Color(0.76f, 0.92f, 1.0f)
                    : (data.carHeadlightMode == 2 ? new Color(1.0f, 0.86f, 0.36f) : new Color(1.0f, 0.95f, 0.82f));
                _headlightBeam.intensity = data.carHeadlightMode > 0 ? 155f : 128f;
                _headlightBeam.range = Mathf.Max(_headlightBeam.range, 68f);
                _headlightBeam.spotAngle = Mathf.Max(_headlightBeam.spotAngle, 84f);
                _headlightBeam.innerSpotAngle = Mathf.Max(_headlightBeam.innerSpotAngle, 48f);
            }

            // 4. Blender GT Spoiler & Overland Roof Rack mounts!
            Transform attachRoot = bodyVisualRoot != null ? bodyVisualRoot : transform;
            if (data.carHasSpoiler)
            {
                if (_spoilerObj == null)
                {
                    _spoilerObj = OurWorldModelLibrary.InstantiateModel(
                        "OW_CarSpoilerSport", attachRoot, new Vector3(0f, 0.96f, -1.96f), Quaternion.identity, Vector3.one * 0.92f);
                }
                if (_spoilerObj != null)
                {
                    var c = Chassis.Of(_rig ? _rig.Style : CoachStyle.Classic);
                    _spoilerObj.transform.localPosition = new Vector3(0, c.belt, .23f - c.length / 2);
                    _spoilerObj.SetActive(true);
                }
            }
            else if (_spoilerObj != null)
            {
                _spoilerObj.SetActive(false);
            }

            if (data.carHasRoofRack)
            {
                if (_roofRackObj == null)
                {
                    _roofRackObj = OurWorldModelLibrary.InstantiateModel(
                        "OW_CarRoofRack", attachRoot, new Vector3(0f, 1.44f, -0.18f), Quaternion.identity, Vector3.one * 0.95f);
                }
                if (_roofRackObj != null)
                {
                    var c = Chassis.Of(_rig ? _rig.Style : CoachStyle.Classic);
                    _roofRackObj.transform.localPosition = new Vector3(0, c.height - .02f, (c.roofFront + c.roofRear) / 2);
                    _roofRackObj.SetActive(true);
                }
            }
            else if (_roofRackObj != null)
            {
                _roofRackObj.SetActive(false);
            }

            // 4b. Carbon Front Splitter Lip + Side Skirts (Aero Kit)
            if (data.carHasAeroKit)
            {
                var chAero = Chassis.Of(_rig ? _rig.Style : CoachStyle.Classic);
                if (_aeroKitObj == null)
                {
                    _aeroKitObj = new GameObject("AeroKit_Carbon");
                    _aeroKitObj.transform.SetParent(attachRoot, false);
                    GameObject splitKit = OurWorld.World.WorldKit.Place(
                        "Mod_AeroSplitter", _aeroKitObj.transform,
                        new Vector3(0f, 0.16f, chAero.length * 0.5f - 0.08f), 0f, shadows: false);
                    if (splitKit != null)
                    {
                        OurWorld.World.WorldKit.Place("Mod_SideSkirt", _aeroKitObj.transform, new Vector3(-0.92f, 0.18f, 0f), 180f, shadows: false);
                        OurWorld.World.WorldKit.Place("Mod_SideSkirt", _aeroKitObj.transform, new Vector3( 0.92f, 0.18f, 0f),   0f, shadows: false);
                    }
                    else
                    {
                        Material carbon = OurWorld.World.PbrMaterialLibrary.Get(OurWorld.World.PbrSurfaceId.CarbonFiber);
                        GameObject lip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        lip.name = "AeroKit_FrontLip";
                        lip.transform.SetParent(_aeroKitObj.transform, false);
                        lip.transform.localPosition = new Vector3(0f, 0.17f, 1.88f);
                        lip.transform.localScale = new Vector3(1.74f, 0.07f, 0.22f);
                        Destroy(lip.GetComponent<Collider>());
                        lip.GetComponent<Renderer>().sharedMaterial = carbon;
                    }
                }
                _aeroKitObj.SetActive(true);
            }
            else if (_aeroKitObj != null) _aeroKitObj.SetActive(false);

            // 4c. Dual Chrome Sport Exhaust Tips
            if (data.carHasSportExhaust)
            {
                var chExh = Chassis.Of(_rig ? _rig.Style : CoachStyle.Classic);
                if (_sportExhaustObj == null)
                {
                    _sportExhaustObj = new GameObject("SportExhaust_Dual");
                    _sportExhaustObj.transform.SetParent(attachRoot, false);
                    if (OurWorld.World.WorldKit.Place(
                            "Mod_DualExhaust", _sportExhaustObj.transform,
                            new Vector3(0f, 0.23f, -chExh.length * 0.5f + 0.10f), 0f, shadows: false) == null)
                    {
                        Material chrome = OurWorld.World.PbrMaterialLibrary.Get(OurWorld.World.PbrSurfaceId.Chrome);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                            pipe.name = s < 0 ? "SportExhaust_L" : "SportExhaust_R";
                            pipe.transform.SetParent(_sportExhaustObj.transform, false);
                            pipe.transform.localPosition = new Vector3(s * 0.52f, 0.24f, -1.78f);
                            pipe.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                            pipe.transform.localScale = new Vector3(0.10f, 0.15f, 0.10f);
                            Destroy(pipe.GetComponent<Collider>());
                            pipe.GetComponent<Renderer>().sharedMaterial = chrome;
                        }
                    }
                }
                _sportExhaustObj.SetActive(true);
            }
            else if (_sportExhaustObj != null) _sportExhaustObj.SetActive(false);

            // 4d. Custom Underglow Neon Kit (5 vibrant colors)
            int neonIdx = Mathf.Clamp(data.carNeonColorIndex, 0, TuningNeonColors.Length - 1);
            if (neonIdx > 0)
            {
                Color nc = TuningNeonColors[neonIdx];
                if (_customNeonObj == null)
                {
                    _customNeonObj = new GameObject("CustomNeon_Underglow");
                    _customNeonObj.transform.SetParent(attachRoot, false);
                    Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                    Material nm = new Material(unlit) { name = "MAT_CustomNeon" };

                    GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bar.name = "CustomNeon_Strip";
                    bar.transform.SetParent(_customNeonObj.transform, false);
                    bar.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                    bar.transform.localScale = new Vector3(1.52f, 0.03f, 3.25f);
                    Destroy(bar.GetComponent<Collider>());
                    MeshRenderer mr = bar.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = nm;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    GameObject lgo = new GameObject("CustomNeon_Light");
                    lgo.transform.SetParent(_customNeonObj.transform, false);
                    lgo.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                    _customNeonLight = lgo.AddComponent<Light>();
                    _customNeonLight.type = LightType.Point;
                    _customNeonLight.range = 4.6f;
                    _customNeonLight.intensity = 3.2f;
                    _customNeonLight.shadows = LightShadows.None;
                }
                Renderer neonR = _customNeonObj.GetComponentInChildren<Renderer>();
                if (neonR != null && neonR.sharedMaterial != null)
                {
                    if (neonR.sharedMaterial.HasProperty("_BaseColor")) neonR.sharedMaterial.SetColor("_BaseColor", nc);
                    if (neonR.sharedMaterial.HasProperty("_Color")) neonR.sharedMaterial.SetColor("_Color", nc);
                }
                if (_customNeonLight != null) _customNeonLight.color = nc;
                _customNeonObj.SetActive(true);
            }
            else if (_customNeonObj != null) _customNeonObj.SetActive(false);

            // 5. VIP Luxury Garage Neon Underglow & Golden Crest (Non-Consumable Luxury Garage & Yacht Pack)
            if (useVipPaint)
            {
                if (_vipLuxuryTrimRoot != null) Destroy(_vipLuxuryTrimRoot);
                _vipLuxuryTrimRoot = new GameObject("VipLuxuryTrimRoot");
                _vipLuxuryTrimRoot.transform.SetParent(attachRoot, false);

                Color neonCol = data.equippedVipCarFinish switch
                {
                    1 => new Color(1.00f, 0.80f, 0.18f),
                    2 => new Color(0.76f, 0.28f, 1.00f),
                    _ => new Color(0.14f, 0.96f, 0.72f)
                };
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material neonMat = new Material(sh);
                if (neonMat.HasProperty("_BaseColor")) neonMat.SetColor("_BaseColor", neonCol);
                if (neonMat.HasProperty("_EmissionColor"))
                {
                    neonMat.EnableKeyword("_EMISSION");
                    neonMat.SetColor("_EmissionColor", neonCol * 2.2f);
                }

                // Side neon skirts under chassis
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    strip.name = side < 0 ? "VipLuxuryUnderglowL" : "VipLuxuryUnderglowR";
                    Destroy(strip.GetComponent<Collider>());
                    strip.transform.SetParent(_vipLuxuryTrimRoot.transform, false);
                    strip.transform.localPosition = new Vector3(side * 0.86f, 0.16f, 0f);
                    strip.transform.localScale = new Vector3(0.06f, 0.05f, 2.75f);
                    Renderer sr = strip.GetComponent<Renderer>();
                    if (sr != null)
                    {
                        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        sr.sharedMaterial = neonMat;
                    }
                }

                // Sculpted gilded luxury hood star crest
                var chVip = Chassis.Of(_rig ? _rig.Style : CoachStyle.Classic);
                if (OurWorld.World.WorldKit.Place(
                        "Mod_HoodCrest", _vipLuxuryTrimRoot.transform,
                        new Vector3(0f, chVip.belt + 0.04f, chVip.length * 0.5f - 0.16f), 0f, shadows: false) == null)
                {
                    GameObject crest = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    crest.name = "VipLuxuryHoodCrest";
                    Destroy(crest.GetComponent<Collider>());
                    crest.transform.SetParent(_vipLuxuryTrimRoot.transform, false);
                    crest.transform.localPosition = new Vector3(0f, 0.86f, 1.98f);
                    crest.transform.localScale = new Vector3(0.12f, 0.06f, 0.12f);
                    Renderer cr = crest.GetComponent<Renderer>();
                    if (cr != null) cr.sharedMaterial = neonMat;
                }
            }
            else if (_vipLuxuryTrimRoot != null)
            {
                _vipLuxuryTrimRoot.SetActive(false);
            }
        }

        public void ApplyDealershipChassisFromId(string vehicleId)
        {
            var style = VehicleRig.Model(vehicleId);
            _dealershipTorqueMult = style switch
            {
                CoachStyle.Utility => 1.14f, CoachStyle.Pickup => 1.18f,
                CoachStyle.Coupe => 1.28f, CoachStyle.GT => 1.42f, _ => 1f
            };
            ApplyTrafficModel(style);
        }

        public void ApplyTrafficModel(CoachStyle style)
        {
            if (_rig && _rig.Style != style)
            {
                _rig.Fit(style);
                SetDimensions(style);
                _damageSystem?.ResetShell();
            }
        }

        private void SetDimensions(CoachStyle style)
        {
            var c = Chassis.Of(style);
            wheelbase = c.axle - c.backAxle;
            trackWidth = c.track * 2;
            bool lowSport = style == CoachStyle.GT || style == CoachStyle.Coupe;
            float seatHeight = lowSport
                ? Mathf.Clamp(c.height - 1.10f, .17f, .64f)
                : Mathf.Clamp(c.height - 1.04f, .24f, .66f);
            float baseSeatZ = style == CoachStyle.Van ? .86f : style == CoachStyle.Pickup ? .12f :
                style == CoachStyle.GT ? -.086f : -.25f;
            // Align rotating OW_SteeringWheel coaxially with the Blender Coach_*.fbx interior steering column
            // (eliminating any double-wheel gap on Compact/Executive/Utility/GT) and place driver at ergonomic reach.
            VehicleOccupants.GetSteeringWheelSpec(style, out Vector3 swCenter, out _, out _);
            float seatZ = Mathf.Clamp(swCenter.z - .50f, baseSeatZ - .04f, swCenter.z - .42f);
            if (seatedDriverObject)
                seatedDriverObject.transform.localPosition = new Vector3(-.38f, seatHeight, seatZ);
            if (steeringWheelTransform)
            {
                var pivot = swCenter + new Vector3(0f, .002f, -.006f);
                Vector3 shift = pivot - steeringWheelTransform.localPosition;
                steeringWheelTransform.localPosition = pivot;
                steeringWheelTransform.localRotation = Quaternion.Euler(114f, 0f, 0f);
                _steeringWheelBaseRot = steeringWheelTransform.localRotation;
                _steeringWheelCached = true;
                foreach (var part in new[] { "Cockpit_GaugeGlow", "Cockpit_NavGlow" })
                {
                    var t = bodyVisualRoot.Find(part);
                    if (t) t.localPosition += shift;
                }
            }
            if (_headlightBeam) _headlightBeam.transform.localPosition = new Vector3(0, c.belt - .2f, c.length / 2 + .06f);
            for (int i = 0; i < 2; i++)
            {
                var a = axleInfos[i];
                Align(a.leftWheel, -1);
                Align(a.rightWheel, 1);
                void Align(WheelCollider wheel, int sign)
                {
                    if (!wheel) return;
                    float ride = wheel.transform.localPosition.y - wheel.radius;
                    wheel.radius = c.radius;
                    wheel.transform.localPosition = new Vector3(sign * c.track, c.radius + ride, i == 0 ? c.axle : c.backAxle);
                }
            }
            _wheelVisualsSynced = false;
            var box = transform.Find("ChassisCollider")?.GetComponent<BoxCollider>();
            if (box)
            {
                float height = c.height - .46f;
                box.size = new Vector3(c.width, height, c.length);
                box.center = Vector3.up * (.225f + height * .5f);
            }
        }

        public void SparklePolishClean()
        {
            OurWorld.Automotive.VehicleSurface.For(this)?.CleanAll();
            _dirtiness01 = 0f;
            _appliedDirtiness = -1f;
            if (_damageSystem != null)
            {
                _damageSystem.RepairFull();
            }
            if (OwnedCare != null)
            {
                OwnedCare.vehicleCareBodyDamage = 0f;
                RepairVehicleCareVisuals();
            }
            if (bodyVisualRoot != null)
            {
                MaterialPropertyBlock polishMpb = new MaterialPropertyBlock();
                Renderer[] renderers = bodyVisualRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null) continue;
                    Material[] mats = r.sharedMaterials;
                    for (int s = 0; s < mats.Length; s++)
                    {
                        Material sm = mats[s];
                        if (sm == null) continue;
                        if (sm.name.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            sm.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            r.GetPropertyBlock(polishMpb, s);
                            if (sm.HasProperty("_Smoothness")) polishMpb.SetFloat("_Smoothness", 0.88f);
                            r.SetPropertyBlock(polishMpb, s);
                        }
                    }
                }
            }
        }

        private static void TintWheelRim(Transform wheelVisual, Color rimCol)
        {
            if (wheelVisual == null) return;
            Renderer[] rends = wheelVisual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                Material[] mats = r.materials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    string mn = mat.name;
                    if (mn.IndexOf("Tire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Rubber", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", rimCol);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", rimCol);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.72f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.76f);
                    changed = true;
                }
                if (changed) r.materials = mats;
            }
        }

        private void OnDestroy()
        {
            if (_nitroVisualActive && _cachedCamRig != null)
            {
                _cachedCamRig.SetNitroBoost(false);
                _nitroVisualActive = false;
            }
            if (DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.OnNightStateChanged -= HandleNightStateChanged;
            }
            for (int i = 0; i < _passengerAndCargoMats.Count; i++)
            {
                if (_passengerAndCargoMats[i] != null) Destroy(_passengerAndCargoMats[i]);
            }
            _passengerAndCargoMats.Clear();
        }

        private void HandleNightStateChanged(bool _)
        {
            UpdateHeadlightState();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.contactCount == 0) return;

            ContactPoint contact = collision.GetContact(0);
            float relSpeed = collision.relativeVelocity.magnitude;
            float impulse = collision.impulse.magnitude;
            SaveData care = OwnedCare;
            if (care != null && Mathf.Abs(contact.normal.y) < .7f)
            {
                VehicleCare.RecordImpact(care, relSpeed, impulse);
                if (impulse >= 600f) OurWorld.Automotive.VehicleHealth.Impact(care, OurWorld.Automotive.VehicleGarage.RecordFor(care), transform.InverseTransformPoint(contact.point), relSpeed, () => UnityEngine.Random.value);
            }

            if (impulse > 150f)
            {
                OnCollisionImpulse?.Invoke(this, impulse);
            }

            // Pedestrian direct collision
            TownPedestrian ped = collision.collider != null
                ? collision.collider.GetComponentInParent<TownPedestrian>()
                : null;
            if (ped != null && SpeedKmh >= 7f)
            {
                ped.OnHitByVehicle(transform.position, _rb != null ? _rb.linearVelocity : transform.forward * 6f, SpeedKmh);
                if (_damageSystem != null)
                {
                    _damageSystem.ApplyPedestrianHitFeedback(contact.point, -transform.forward, SpeedKmh, _isPlayerDriving);
                }
                return;
            }

            // Ignore gentle ground scrapes
            if (contact.normal.y > 0.72f && relSpeed < 6.5f)
            {
                return;
            }

            // Coming down on the belly after a jump: what counts is how fast it came down, not how fast it drives. A jump at 60 used to take 40% of the car.
            if (contact.normal.y > 0.72f && transform.up.y > 0.7f)
            {
                relSpeed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)) - 4f;
                if (relSpeed < 3.2f) { _damageSystem?.PlayLanding(contact.point, _isPlayerDriving); return; }
            }

            // If ramming another parked/moving vehicle, release its parked brake so it physically shoves & spins!
            if (collision.collider != null)
            {
                SedanVehicleController otherCar = collision.collider.GetComponentInParent<SedanVehicleController>();
                if (otherCar != null && otherCar != this && relSpeed >= 3.2f)
                {
                    otherCar.NotifyRammed(1.6f);

                    // Reckless high-speed hit-and-run on neighborhood vehicles triggers rule-violation heat!
                    if (_isPlayerDriving && relSpeed >= 10.2f && Time.time - _lastRecklessHitTime >= 4.5f)
                    {
                        _lastRecklessHitTime = Time.time;
                        bool inMissionOrJob = (OurWorld.Missions.MissionManager.Instance != null &&
                                               OurWorld.Missions.MissionManager.Instance.ActiveMission != null &&
                                               !OurWorld.Missions.MissionManager.Instance.IsInFreeRoam) ||
                                              (OurWorld.Jobs.JobManager.Instance != null &&
                                               OurWorld.Jobs.JobManager.Instance.HasActiveJob);
                        float heat = inMissionOrJob ? 1.15f : 0.70f;
                        bool en = OurWorld.Core.LocalizationService.IsEnglish;
                        NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                            NeighborhoodOffenseKind.TrafficViolation,
                            contact.point,
                            en ? "Reckless Crash" : "Trafikte Çarpma",
                            repPenalty: 6,
                            immediateFineTl: 0,
                            heatDelta: heat);
                    }
                }
            }

            if (relSpeed >= 3.2f && _damageSystem != null)
            {
                // Push vertices inward from impact face into the car chassis
                Vector3 pushInward = contact.normal;
                if (Vector3.Dot(pushInward, transform.position - contact.point) < 0f)
                {
                    pushInward = -pushInward;
                }
                _damageSystem.ApplyCrashImpact(contact.point, pushInward, relSpeed, _isPlayerDriving);
            }

            // Hard crash driver whiplash / airbag injury (> ~41 km/h sudden collision impact; disabled during races!)
            if (_isPlayerDriving && !VehicleDamageSystem.IsInProtectedRace() && relSpeed >= 11.4f && _driverCrashHurtCooldown <= 0f && PlayerNeedsController.Instance != null)
            {
                _driverCrashHurtCooldown = 1.5f;
                float crashSeverity = Mathf.Clamp01((relSpeed - 11.4f) / 14.5f);
                float driverDmg = Mathf.Lerp(6f, 26f, crashSeverity);
                PlayerNeedsController.Instance.TakeVehicleCrashDamage(driverDmg, contact.point, severe: relSpeed >= 17.5f);
            }
        }

        private void CacheVisualReferences()
        {
            if (bodyVisualRoot == null) return;

            if (!_lightsCached)
            {
                _lightsCached = true;
                _headlightRenderers.Clear();
                _taillightRenderers.Clear();
                _taillightBaseEmissions.Clear();
                _reverseRenderers.Clear();
                _leftSignalRenderers.Clear();
                _rightSignalRenderers.Clear();
                _paintBodyRenderers.Clear();

                Renderer[] renderers = bodyVisualRoot.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in renderers)
                {
                    string objName = r.gameObject.name;
                    if (objName == "Placeholder_HeadlightL" || objName == "Placeholder_HeadlightR" || objName == "Car_Headlights")
                    {
                        _headlightRenderers.Add(r);
                        float localX = bodyVisualRoot.InverseTransformPoint(r.bounds.center).x;
                        if (objName.EndsWith("L", StringComparison.Ordinal) || localX < -0.15f) _leftSignalRenderers.Add(r);
                        else if (objName.EndsWith("R", StringComparison.Ordinal) || localX > 0.15f) _rightSignalRenderers.Add(r);
                        else { _leftSignalRenderers.Add(r); _rightSignalRenderers.Add(r); }
                    }
                    else if (objName == "Placeholder_TaillightL" || objName == "Placeholder_TaillightR" || objName == "Car_Taillights")
                    {
                        _taillightRenderers.Add(r);
                        Color baseEm = new Color(1.0f, 0.12f, 0.08f) * 2.6f;
                        if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(EmissionColorId))
                        {
                            baseEm = r.sharedMaterial.GetColor(EmissionColorId);
                        }
                        _taillightBaseEmissions.Add(baseEm);
                        float localX = bodyVisualRoot.InverseTransformPoint(r.bounds.center).x;
                        if (objName.EndsWith("L", StringComparison.Ordinal) || localX < -0.15f) _leftSignalRenderers.Add(r);
                        else if (objName.EndsWith("R", StringComparison.Ordinal) || localX > 0.15f) _rightSignalRenderers.Add(r);
                        else { _leftSignalRenderers.Add(r); _rightSignalRenderers.Add(r); }
                    }
                    else if (objName == "Placeholder_ReverseL" || objName == "Placeholder_ReverseR" || objName == "Car_ReverseLights")
                    {
                        _reverseRenderers.Add(r);
                    }
                    else if (r.sharedMaterial != null &&
                             (r.sharedMaterial.name.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              r.sharedMaterial.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        _paintBodyRenderers.Add(r);
                    }
                }
            }

            if (seatedDriverObject == null)
            {
                Transform found = bodyVisualRoot.Find("SeatedDriverRoot");
                if (found != null) seatedDriverObject = found.gameObject;
            }

            if (seatedDriverObject != null && _seatedDriverHumanoid == null)
            {
                _seatedDriverHumanoid = seatedDriverObject.GetComponentInChildren<ProceduralHumanoid>(true);
                if (_seatedDriverHumanoid != null)
                {
                    _seatedDriverHumanoid.SetSitting(true, driving: true);
                }
            }

            if (_headlightBeam == null)
            {
                Transform beamTr = bodyVisualRoot.Find("Headlight_Beam");
                if (beamTr != null)
                {
                    _headlightBeam = beamTr.GetComponent<Light>();
                }
                else
                {
                    GameObject beamObj = new GameObject("Headlight_Beam");
                    beamObj.transform.SetParent(bodyVisualRoot, false);
                    beamObj.transform.localPosition = new Vector3(0f, 0.80f, 2.25f);
                    beamObj.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                    _headlightBeam = beamObj.AddComponent<Light>();
                    _headlightBeam.type = LightType.Spot;
                    _headlightBeam.shadows = LightShadows.None;
                }
            }

            if (_headlightBeam != null)
            {
                // Calibrate car headlight beam for crisp URP Linear night street visibility
                _headlightBeam.type = LightType.Spot;
                _headlightBeam.color = new Color(1.0f, 0.95f, 0.82f);
                _headlightBeam.range = Mathf.Max(_headlightBeam.range, 68f);
                _headlightBeam.spotAngle = Mathf.Max(_headlightBeam.spotAngle, 84f);
                _headlightBeam.innerSpotAngle = Mathf.Max(_headlightBeam.innerSpotAngle, 48f);
                _headlightBeam.intensity = LiveLights < 1f ? 128f * LiveLights : Mathf.Max(_headlightBeam.intensity, 128f);
                _headlightBeam.shadows = LightShadows.None;
            }

            if (steeringWheelTransform == null)
            {
                steeringWheelTransform = bodyVisualRoot.Find("SteeringWheel");
            }

            if (steeringWheelTransform != null && !_steeringWheelCached)
            {
                steeringWheelTransform.localRotation = Quaternion.Euler(114f, 0f, 0f);
                _steeringWheelBaseRot = steeringWheelTransform.localRotation;
                _steeringWheelCached = true;
            }

            if (!_cockpitUpgraded && steeringWheelTransform != null)
            {
                _cockpitUpgraded = true;
                UpgradeCockpitSteeringWheelAndGlow();
            }
        }

        /// <summary>
        /// Replaces primitive cylinder/cube steering wheel with sculpted 37cm Blender OW_SteeringWheel.fbx
        /// (contoured leather rim, crimson 12-o'clock sport stripe, brushed 3-spoke aluminum hub, multifunction buttons &amp; paddles).
        /// Legacy flat cyan Cockpit_GaugeGlow/Cockpit_NavGlow placeholder quads are omitted because every Coach_*.fbx
        /// now includes real sculpted recessed dual gauges, digital trip TFT, and an angled widescreen infotainment display.
        /// </summary>
        private void UpgradeCockpitSteeringWheelAndGlow()
        {
            GameObject sculptedWheel = OurWorldModelLibrary.InstantiateModel(
                "OW_SteeringWheel", steeringWheelTransform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (sculptedWheel != null)
            {
                for (int i = 0; i < steeringWheelTransform.childCount; i++)
                {
                    Transform ch = steeringWheelTransform.GetChild(i);
                    if (ch != null && ch.gameObject != sculptedWheel &&
                        (ch.name.Contains("Rim") || ch.name.Contains("Spoke")))
                    {
                        ch.gameObject.SetActive(false);
                    }
                }
            }

            // Clean up any legacy placeholder glow quads if present on a pre-existing scene instance
            if (bodyVisualRoot != null)
            {
                foreach (var oldQuad in new[] { "Cockpit_GaugeGlow", "Cockpit_NavGlow" })
                {
                    Transform t = bodyVisualRoot.Find(oldQuad);
                    if (t != null) t.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Computes authentic driver-seat eye position inside the 3D cockpit behind the rotating steering wheel,
        /// looking over the glowing instrument binnacle and sloped clearcoat hood through the transparent windshield.
        /// Automatically adapts cleanly across Sedan, Hatchback, SportsCoupe, SUV, Pickup & DeliveryVan!
        /// </summary>
        public Vector3 GetFirstPersonCockpitEyeWorldPos()
        {
            if (steeringWheelTransform != null && bodyVisualRoot != null)
            {
                Vector3 swLocal = steeringWheelTransform.localPosition;
                // Place eye right behind the steering wheel with comfortable headroom below the dark roof headliner
                float eyeUp = swLocal.y < 0.92f ? 0.19f : 0.22f; // Extra-low roof clearance on SportsCoupe
                Vector3 localEye = new Vector3(swLocal.x, swLocal.y + eyeUp, swLocal.z - 0.36f);
                return bodyVisualRoot.TransformPoint(localEye);
            }
            return transform.TransformPoint(new Vector3(-0.36f, 1.21f, -0.05f));
        }

        private void UpdateSeatedDriverVisibility()
        {
            if (seatedDriverObject != null)
            {
                if (_isPlayerDriving)
                {
                    if (_seatedDriverHumanoid == null)
                    {
                        _seatedDriverHumanoid = seatedDriverObject.GetComponentInChildren<ProceduralHumanoid>(true);
                        _seatedDriverHumanoid?.SetSitting(true, driving: true);
                    }
                    PlayerFootController.EnsureSeatedPlayerDriverVisual(seatedDriverObject, _seatedDriverHumanoid);
                }
                seatedDriverObject.SetActive(_isPlayerDriving);
                if (_isPlayerDriving)
                {
                    PlayerFootController.SyncSeatedPlayerDriverAppearance(seatedDriverObject);
                }
            }
            UpdateHeadlightState();
        }

        private void UpdateHeadlightState()
        {
            bool nightNow = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
            bool headlightsOn = _isPlayerDriving && (_headlightsManualOverride ? _headlightsManualState : nightNow);

            if (_headlightBeam != null)
            {
                _headlightBeam.enabled = headlightsOn;
            }

            if (!_headlightsInitialized || headlightsOn != _lastHeadlightOnVisual)
            {
                _headlightsInitialized = true;
                _lastHeadlightOnVisual = headlightsOn;

                Color headEmission = headlightsOn ? new Color(1.0f, 0.92f, 0.70f) * 4.5f : Color.black;
                for (int i = 0; i < _headlightRenderers.Count; i++)
                {
                    ApplyCachedLightEmission(_headlightRenderers[i], headEmission, headlightsOn);
                }
            }
        }

        public void SetPlayerDriving(bool driving)
        {
            if (!driving && _isPlayerDriving && _careElapsed > 0f)
            {
                SaveData data = OwnedCare;
                if (data != null)
                    SetFuel(fuel - VehicleCare.DriveSample(data, _careDistance, _careElapsed, SpeedKmh,
                        _careThrottle / _careElapsed, _careBrake / _careElapsed));
                _careElapsed = _careDistance = _careThrottle = _careBrake = 0f;
            }
            if (driving && !_isPlayerDriving && OwnedCare is SaveData startingCare)
                startingCare.vehicleCareBatteryWear = Mathf.Clamp01(startingCare.vehicleCareBatteryWear + .0005f);
            _isPlayerDriving = driving;
            _parkedSleepTimer = 0f;
            _isParkedSleeping = false;
            if (driving && _rb != null) _rb.WakeUp();
            TurkishCarRadio.SetDrivingActive(driving);
            if (driving)
            {
                CarryableProp.DropHeldPropIfAny();
                SilenceCarAlarm();
                if (_engineAudio == null) _engineAudio = GetComponent<EngineAudio>();
                if (fuel > 0.01f && _waterFloodTimer <= 0f && (_damageSystem == null || !_damageSystem.IsStalled))
                {
                    _engineAudio?.PlayIgnitionStart();
                }
            }
            UpdateSeatedDriverVisibility();

            if (!driving)
            {
                CurrentThrottle = 0f;
                CurrentGear = 0;
                IsBraking = false;
                IsReversing = false;
                if (_nitroVisualActive)
                {
                    _nitroVisualActive = false;
                    if (_cachedCamRig != null) _cachedCamRig.SetNitroBoost(false);
                }
                if (InputHub.Instance != null)
                {
                    InputHub.Instance.ClearDrivingTouchInputs();
                }
            }
            else if (CurrentGear == 0)
            {
                CurrentGear = 1;
            }
        }

        /// <summary>
        /// Standard minimal vertical clearance above verified drivable ground so WheelColliders settle smoothly
        /// without dropping from the sky or clipping into asphalt.
        /// </summary>
        public const float VehicleGroundClearanceY = 0.08f;

        private static readonly RaycastHit[] s_groundRayHits = new RaycastHit[32];
        private static readonly Collider[] s_clearOverlapHits = new Collider[24];

        /// <summary>
        /// Returns true if <paramref name="col"/> belongs to a vehicle, character, animal, dynamic rigidbody,
        /// or overhead canopy/awning that must NEVER be accepted as drivable ground beneath a spawned car.
        /// </summary>
        public static bool IsNonGroundSurfaceCollider(Collider col)
        {
            if (col == null || col.isTrigger) return true;
            if (col.attachedRigidbody != null) return true;

            Transform tr = col.transform;
            if (tr.GetComponentInParent<SedanVehicleController>() != null ||
                tr.GetComponentInParent<VehicleRig>() != null ||
                tr.GetComponentInParent<BicycleController>() != null ||
                tr.GetComponentInParent<PlayerFootController>() != null ||
                tr.GetComponentInParent<TownPedestrian>() != null ||
                tr.GetComponentInParent<LivingNpcColliderBridge>() != null ||
                tr.GetComponentInParent<StreetCatController>() != null ||
                tr.GetComponentInParent<OurWorld.Agro.AgroAnimalActor>() != null)
            {
                return true;
            }

            InteractableTrigger trig = tr.GetComponentInParent<InteractableTrigger>();
            if (trig != null && (
                trig.Kind == InteractableKind.TownVehicle ||
                trig.Kind == InteractableKind.PlayerVehicle ||
                trig.Kind == InteractableKind.Bicycle ||
                trig.Kind == InteractableKind.Motorcycle ||
                trig.Kind == InteractableKind.TownCitizen ||
                trig.Kind == InteractableKind.StreetCat ||
                trig.Kind == InteractableKind.CarryableProp))
            {
                return true;
            }

            return HasNonGroundName(col.name) || (tr.root != tr && HasNonGroundName(tr.root.name));
        }

        private static bool HasNonGroundName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n.IndexOf("ParkedCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("StaticCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("MallCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("ValetCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("ShowroomCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("TrafficCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("PoliceCruiser", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("ChassisCollider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Vehicle_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("HijackedTrafficCar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Canopy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Awning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Umbrella", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Parasol", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Tente", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsDrivableGroundColliderAt(Collider col, float groundY)
        {
            if (col == null || col.isTrigger) return true;
            if (IsNonGroundSurfaceCollider(col)) return false;
            if (col is TerrainCollider) return true;

            Bounds b = col.bounds;
            if (b.max.y <= groundY + 0.24f) return true;
            if ((b.size.x > 40f || b.size.z > 40f) && b.size.y < 1.8f && b.max.y <= groundY + 0.45f) return true;

            string n = col.name;
            if (!string.IsNullOrEmpty(n) && b.size.y < 1.8f && b.max.y <= groundY + 0.45f &&
                (n.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 n.IndexOf("Asphalt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 n.IndexOf("BridgeDeck", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 n.IndexOf("BridgeRoad", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 n.IndexOf("Ramp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 n.IndexOf("Sidewalk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// Immediately deactivates a GameObject and disables all colliders in its hierarchy, syncing PhysX transforms
        /// right away so a newly spawned replacement vehicle in the same frame can never collide with it and launch skyward.
        /// </summary>
        public static void DisableHierarchyCollidersImmediate(GameObject go, bool disableColliders = true)
        {
            if (go == null) return;
            if (disableColliders)
            {
                Collider[] cols = go.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] != null) cols[i].enabled = false;
                }
            }
            go.SetActive(false);
            Physics.SyncTransforms();
        }

        private static bool IsNamedRoadSurface(Collider col)
        {
            if (col == null) return false;
            return HasRoadSurfaceName(col.name) ||
                   (col.transform.parent != null && HasRoadSurfaceName(col.transform.parent.name));
        }

        private static bool HasRoadSurfaceName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Asphalt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Street", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("BridgeDeck", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("BridgeRoad", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Driveway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Parking", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Lane", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Boulevard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Avenue", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Highway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Crosswalk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("GarageFloor", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Raycasts downward through vehicles/characters/canopies to find the real drivable ground elevation
        /// within [<paramref name="minAllowedY"/>, <paramref name="maxAllowedY"/>]. Rejects car roofs, steep slopes,
        /// water interiors, and closed building roofs (unless <paramref name="allowUnderRoof"/> is true).
        /// </summary>
        public static bool TrySampleDrivableGroundY(
            Vector3 xz,
            float rayStartY,
            float maxDistance,
            float minAllowedY,
            float maxAllowedY,
            Transform ignoreRoot,
            out float groundY,
            bool rejectWater = true,
            bool allowUnderRoof = false)
        {
            return TrySampleDrivableGroundY(
                xz, rayStartY, maxDistance, minAllowedY, maxAllowedY, ignoreRoot,
                out groundY, out _, rejectWater, allowUnderRoof);
        }

        public static bool TrySampleDrivableGroundY(
            Vector3 xz,
            float rayStartY,
            float maxDistance,
            float minAllowedY,
            float maxAllowedY,
            Transform ignoreRoot,
            out float groundY,
            out bool isRoadSurface,
            bool rejectWater = true,
            bool allowUnderRoof = false)
        {
            groundY = 0f;
            isRoadSurface = false;
            int hitCount = Physics.RaycastNonAlloc(
                new Vector3(xz.x, rayStartY, xz.z),
                Vector3.down,
                s_groundRayHits,
                maxDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            float bestY = float.NegativeInfinity;
            Collider bestCol = null;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = s_groundRayHits[i];
                Collider c = hit.collider;
                if (c == null) continue;
                if (ignoreRoot != null && (c.transform == ignoreRoot || c.transform.IsChildOf(ignoreRoot))) continue;
                if (hit.point.y < minAllowedY || hit.point.y > maxAllowedY) continue;
                if (hit.normal.y < 0.78f) continue;
                if (IsNonGroundSurfaceCollider(c)) continue;

                if (hit.point.y > bestY)
                {
                    bestY = hit.point.y;
                    bestCol = c;
                    found = true;
                }
            }

            if (!found) return false;

            if (!allowUnderRoof)
            {
                for (int i = 0; i < hitCount; i++)
                {
                    RaycastHit hit = s_groundRayHits[i];
                    Collider c = hit.collider;
                    if (c == null) continue;
                    if (ignoreRoot != null && (c.transform == ignoreRoot || c.transform.IsChildOf(ignoreRoot))) continue;
                    if (hit.point.y <= bestY + 2.1f || hit.point.y >= bestY + 16f) continue;
                    if (IsNonGroundSurfaceCollider(c)) continue;
                    Bounds b = c.bounds;
                    if (b.size.x >= 3.0f && b.size.z >= 3.0f) return false;
                }
            }

            if (rejectWater && WaterZone.TrySampleWater(new Vector3(xz.x, bestY, xz.z), out float waterY, out _) && bestY < waterY - 0.08f)
            {
                return false;
            }

            groundY = bestY;
            isRoadSurface = IsNamedRoadSurface(bestCol);
            return true;
        }

        /// <summary>
        /// Checks whether an oriented full-height vehicle footprint (from 0.28 m to 2.04 m above <paramref name="groundPoint"/>)
        /// is completely free of other vehicles, props, poles, pedestrians, and walls.
        /// </summary>
        public static bool IsVehicleFootprintClear(Vector3 groundPoint, Quaternion rot, Transform ignoreRoot = null, Vector3? customHalfExtents = null)
        {
            Vector3 half = customHalfExtents ?? new Vector3(1.12f, 0.88f, 2.35f);
            Vector3 center = groundPoint + Vector3.up * (0.28f + half.y);
            int count = Physics.OverlapBoxNonAlloc(center, half, s_clearOverlapHits, rot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = s_clearOverlapHits[i];
                if (c == null || c.isTrigger) continue;
                if (ignoreRoot != null && (c.transform == ignoreRoot || c.transform.IsChildOf(ignoreRoot))) continue;
                if (IsDrivableGroundColliderAt(c, groundPoint.y)) continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Nearest spot to <paramref name="preferred"/> where a car body fits cleanly on real drivable ground.
        /// Rejects vehicle roofs, water, walls, and overlapping traffic/parked cars.
        /// </summary>
        public static Vector3 FindClearSpot(SedanVehicleController car, Vector3 preferred, Quaternion rot)
        {
            Transform ignoreRoot = car != null ? car.transform : null;
            bool onBridge = preferred.x >= -769f && preferred.x <= -551f && Mathf.Abs(preferred.z) < 9f;
            bool underground = preferred.y < -1.5f;

            float deckY = onBridge ? WestShoreIslandExpansion.BridgeRoadY(preferred.x, out _) : 0f;
            float minY = underground ? preferred.y - 1.2f : (onBridge ? deckY - 0.8f : -0.35f);
            float maxY = underground ? preferred.y + 1.2f : (onBridge ? deckY + 0.8f : 1.15f);
            float rayStartY = underground ? preferred.y + 2.2f : (onBridge ? deckY + 8f : Mathf.Max(preferred.y + 12f, 18f));
            float rayDist = underground ? 6f : 32f;

            Vector3[] offsets =
            {
                Vector3.zero,
                new Vector3(0f, 0f, 3.5f), new Vector3(0f, 0f, -3.5f),
                new Vector3(3.5f, 0f, 0f), new Vector3(-3.5f, 0f, 0f),
                new Vector3(0f, 0f, 6.5f), new Vector3(-6f, 0f, 3.5f), new Vector3(-6f, 0f, 0f),
                new Vector3(6f, 0f, 3.5f), new Vector3(6f, 0f, 0f),
                new Vector3(-10f, 0f, 3.5f), new Vector3(10f, 0f, 3.5f),
                new Vector3(0f, 0f, -6.5f), new Vector3(-6f, 0f, -3.5f), new Vector3(6f, 0f, -3.5f),
            };

            foreach (Vector3 off in offsets)
            {
                Vector3 p = preferred + off;
                bool candOnBridge = p.x >= -769f && p.x <= -551f && Mathf.Abs(p.z) < 9f;
                float cMinY = minY;
                float cMaxY = maxY;
                float cRayStart = rayStartY;
                if (candOnBridge)
                {
                    float cDeck = WestShoreIslandExpansion.BridgeRoadY(p.x, out _);
                    cMinY = cDeck - 0.8f;
                    cMaxY = cDeck + 0.8f;
                    cRayStart = cDeck + 8f;
                }

                float groundY;
                bool hasGround = TrySampleDrivableGroundY(
                    p, cRayStart, rayDist, cMinY, cMaxY, ignoreRoot,
                    out groundY, rejectWater: !candOnBridge, allowUnderRoof: underground);

                if (!hasGround)
                {
                    // In minimal unit-test scenes without a floor collider, fall back only if preferred.y is grounded.
                    if (Physics.Raycast(new Vector3(p.x, cRayStart, p.z), Vector3.down, rayDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }
                    groundY = Mathf.Clamp(preferred.y - VehicleGroundClearanceY, cMinY, cMaxY);
                }

                Vector3 groundPos = new Vector3(p.x, groundY, p.z);
                if (IsVehicleFootprintClear(groundPos, rot, ignoreRoot))
                {
                    return new Vector3(p.x, groundY + VehicleGroundClearanceY, p.z);
                }
            }

            if (TrySampleDrivableGroundY(preferred, rayStartY, rayDist, minY, maxY, ignoreRoot, out float fallbackGroundY, rejectWater: !onBridge, allowUnderRoof: underground))
            {
                return new Vector3(preferred.x, fallbackGroundY + VehicleGroundClearanceY, preferred.z);
            }
            return preferred;
        }

        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
        }

        /// <summary>
        /// Applies a tactile chassis suspension roll & pitch dip when a door opens/closes and a person enters or exits.
        /// </summary>
        public void TriggerDoorSuspensionJolt(bool leftSide = true, float strength = 1f)
        {
            float s = Mathf.Clamp(strength, 0.3f, 1.8f);
            _bodyRoll = Mathf.Clamp(_bodyRoll + (leftSide ? 2.25f : -2.25f) * s, -7.5f, 7.5f);
            _shiftPitchKick = Mathf.Clamp(_shiftPitchKick - 0.68f * s, -3.5f, 3.5f);
        }

        /// <summary>
        /// Shows or hides a real 3D seated passenger in the front-right cabin seat (for Taxi rides & Neighbor Escort missions).
        /// </summary>
        public void SetPassengerSeated(bool seated, Color? shirtTint = null)
        {
            if (!seated)
            {
                if (_seatedPassengerObj != null && _seatedPassengerObj.activeSelf)
                {
                    _seatedPassengerObj.SetActive(false);
                    TriggerDoorSuspensionJolt(leftSide: false, strength: 0.75f);
                }
                return;
            }

            Transform parentRoot = bodyVisualRoot != null ? bodyVisualRoot : transform;
            if (_seatedPassengerObj == null)
            {
                Vector3 passengerLocalPos = new Vector3(0.38f, 0.36f, 0.04f);
                Quaternion passengerLocalRot = Quaternion.identity;
                if (seatedDriverObject != null)
                {
                    Vector3 drvLocal = seatedDriverObject.transform.localPosition;
                    passengerLocalPos = new Vector3(Mathf.Max(0.34f, Mathf.Abs(drvLocal.x)), drvLocal.y, drvLocal.z);
                    passengerLocalRot = seatedDriverObject.transform.localRotation;
                }

                if (seatedDriverObject != null)
                {
                    _seatedPassengerObj = Instantiate(seatedDriverObject, parentRoot);
                    _seatedPassengerObj.name = "SeatedPassengerRoot";
                    _seatedPassengerObj.transform.localPosition = passengerLocalPos;
                    _seatedPassengerObj.transform.localRotation = passengerLocalRot;
                    // Strip any player-driver skin so taxi/escort passengers remain distinct NPCs (never a clone of Deniz!)
                    SeatedPlayerDriverSkin clonedPlayerSkin = _seatedPassengerObj.GetComponentInChildren<SeatedPlayerDriverSkin>(true);
                    if (clonedPlayerSkin != null)
                    {
                        if (clonedPlayerSkin.VisualRoot != null) Destroy(clonedPlayerSkin.VisualRoot.gameObject);
                        Destroy(clonedPlayerSkin);
                    }
                    _seatedPassengerHumanoid = _seatedPassengerObj.GetComponentInChildren<ProceduralHumanoid>(true);
                }
                else
                {
                    _seatedPassengerObj = new GameObject("SeatedPassengerRoot");
                    _seatedPassengerObj.transform.SetParent(parentRoot, false);
                    _seatedPassengerObj.transform.localPosition = passengerLocalPos;
                    Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                    Material skin = new Material(lit);
                    Material shirt = new Material(lit);
                    Material pants = new Material(lit);
                    if (skin.HasProperty("_BaseColor")) skin.SetColor("_BaseColor", new Color(0.86f, 0.69f, 0.56f));
                    if (shirt.HasProperty("_BaseColor")) shirt.SetColor("_BaseColor", shirtTint ?? new Color(0.22f, 0.44f, 0.68f));
                    if (pants.HasProperty("_BaseColor")) pants.SetColor("_BaseColor", new Color(0.16f, 0.18f, 0.22f));
                    _passengerAndCargoMats.Add(skin);
                    _passengerAndCargoMats.Add(shirt);
                    _passengerAndCargoMats.Add(pants);
                    _seatedPassengerHumanoid = ProceduralHumanoid.Build(_seatedPassengerObj.transform, skin, shirt, pants, pants, skin, 1.72f);
                }

                Collider[] cols = _seatedPassengerObj.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
            }

            if (shirtTint.HasValue && _seatedPassengerObj != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                Renderer[] rends = _seatedPassengerObj.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    Renderer r = rends[i];
                    if (r == null) continue;
                    string n = r.gameObject.name;
                    if (n.IndexOf("Torso", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("UpperArm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Shirt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Tops", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        r.GetPropertyBlock(_mpb);
                        _mpb.SetColor("_BaseColor", shirtTint.Value);
                        r.SetPropertyBlock(_mpb);
                    }
                }
            }

            _seatedPassengerObj.SetActive(true);
            _seatedPassengerHumanoid?.SetSitting(true, driving: false);
            TriggerDoorSuspensionJolt(leftSide: false, strength: 0.95f);
        }

        /// <summary>
        /// Displays or clears strapped cargo crates / delivery boxes on the vehicle's rear deck during active delivery tasks.
        /// </summary>
        public void SetTrunkCargoLoaded(bool loaded)
        {
            if (!loaded)
            {
                if (_trunkCargoObj != null && _trunkCargoObj.activeSelf)
                {
                    _trunkCargoObj.SetActive(false);
                }
                return;
            }

            Transform parentRoot = bodyVisualRoot != null ? bodyVisualRoot : transform;
            if (_trunkCargoObj == null)
            {
                _trunkCargoObj = new GameObject("LoadedTrunkCargoVisual");
                _trunkCargoObj.transform.SetParent(parentRoot, false);
                _trunkCargoObj.transform.localPosition = new Vector3(0f, 0.92f, -1.62f);

                if (_sharedCargoWoodMat == null)
                {
                    Shader lit = Shader.Find("GRIDROAM/MobilePBR") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                    _sharedCargoWoodMat = new Material(lit) { name = "MAT_TrunkCargoWood", enableInstancing = true };
                    _sharedCargoStrapMat = new Material(lit) { name = "MAT_TrunkCargoStrap", enableInstancing = true };
                    _sharedCargoWarmBoxMat = new Material(lit) { name = "MAT_TrunkCargoBox", enableInstancing = true };
                    if (_sharedCargoWoodMat.HasProperty("_BaseColor")) _sharedCargoWoodMat.SetColor("_BaseColor", new Color(0.68f, 0.48f, 0.26f));
                    if (_sharedCargoStrapMat.HasProperty("_BaseColor")) _sharedCargoStrapMat.SetColor("_BaseColor", new Color(0.14f, 0.48f, 0.74f));
                    if (_sharedCargoWarmBoxMat.HasProperty("_BaseColor")) _sharedCargoWarmBoxMat.SetColor("_BaseColor", new Color(0.84f, 0.22f, 0.18f));
                }

                BuildCargoPart("CrateL", PrimitiveType.Cube, _trunkCargoObj.transform, new Vector3(-0.22f, 0.12f, 0f), new Vector3(0.38f, 0.22f, 0.34f), _sharedCargoWoodMat);
                BuildCargoPart("CrateR", PrimitiveType.Cube, _trunkCargoObj.transform, new Vector3( 0.22f, 0.10f, 0.02f), new Vector3(0.36f, 0.18f, 0.34f), _sharedCargoWarmBoxMat);
                BuildCargoPart("Strap", PrimitiveType.Cube, _trunkCargoObj.transform, new Vector3(0f, 0.13f, 0f), new Vector3(0.84f, 0.24f, 0.035f), _sharedCargoStrapMat);
            }

            if (!_trunkCargoObj.activeSelf)
            {
                _trunkCargoObj.SetActive(true);
                _shiftPitchKick = Mathf.Clamp(_shiftPitchKick - 0.85f, -3.5f, 3.5f);
            }
        }

        private static void BuildCargoPart(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;
            p.transform.localScale = localScale;
            Collider c = p.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = p.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public Vector3 GetSafeExitPosition(float playerRadius = 0.42f, float playerHeight = 1.8f)
        {
            if (leftExitPoint != null && TryValidateExitPoint(leftExitPoint.position, playerRadius, playerHeight, out Vector3 safePos))
            {
                return safePos;
            }
            if (rightExitPoint != null && TryValidateExitPoint(rightExitPoint.position, playerRadius, playerHeight, out safePos))
            {
                return safePos;
            }

            // Wider left/right and rear-quarter fallbacks when parked close to a wall or curb
            Vector3 basePos = transform.position;
            Vector3 right = transform.right;
            Vector3 fwd = transform.forward;
            if (TryValidateExitPoint(basePos - right * 2.15f, playerRadius, playerHeight, out safePos)) return safePos;
            if (TryValidateExitPoint(basePos + right * 2.15f, playerRadius, playerHeight, out safePos)) return safePos;
            if (TryValidateExitPoint(basePos - right * 1.65f - fwd * 2.2f, playerRadius, playerHeight, out safePos)) return safePos;
            if (TryValidateExitPoint(basePos + right * 1.65f - fwd * 2.2f, playerRadius, playerHeight, out safePos)) return safePos;

            // hemmed in on both sides: before or behind the car, before giving up
            if (TryValidateExitPoint(basePos - fwd * 3.2f, playerRadius, playerHeight, out safePos)) return safePos;
            if (TryValidateExitPoint(basePos + fwd * 3.2f, playerRadius, playerHeight, out safePos)) return safePos;

            Vector3 fallback = basePos - right * 2.2f;
            if (Physics.Raycast(fallback + Vector3.up * 1.6f, Vector3.down, out RaycastHit hit, 4.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                fallback.y = hit.point.y + 0.05f;
            }
            else
            {
                fallback.y += 0.12f;
            }
            return fallback;
        }

        private bool TryValidateExitPoint(Vector3 candidatePos, float playerRadius, float playerHeight, out Vector3 snappedPos)
        {
            snappedPos = candidatePos;
            if (!Physics.Raycast(candidatePos + Vector3.up * 1.35f, Vector3.down, out RaycastHit ground, 3.2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.65f)
            {
                return false;
            }

            snappedPos = new Vector3(candidatePos.x, ground.point.y + 0.05f, candidatePos.z);
            Vector3 bottom = snappedPos + Vector3.up * (playerRadius + 0.12f);
            Vector3 top = snappedPos + Vector3.up * Mathf.Max(playerHeight - playerRadius, playerRadius + 0.25f);
            return !Physics.CheckCapsule(bottom, top, playerRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public void TeleportAndReset(Vector3 position, Quaternion rotation)
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            // With interpolation on, the next physics step writes the old body pose back onto the transform,
            // so the rigidbody itself has to be moved as well or the car snaps back to where it was.
            _rb.position = position;
            _rb.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
            if (!_rb.isKinematic) _rb.WakeUp();
            _currentSteerAngle = 0f;
            _prevVelocity = Vector3.zero;
            _parkedSleepTimer = 0f;
            _isParkedSleeping = false;
            _bodyPitch = 0f;
            _bodyRoll = 0f;
            _shiftTimer = 0f;
            _response.Reset();
            EngineRpm = idleRpm;
            CurrentGear = _isPlayerDriving ? 1 : 0;
            IsBraking = false;
            IsReversing = false;
            CurrentThrottle = 0f;
            MaxRearSidewaysSlip = 0f;
            if (bodyVisualRoot != null)
            {
                bodyVisualRoot.localRotation = Quaternion.identity;
            }
        }

        private float EvaluateEngineTorque(float rpm)
        {
            return OurWorld.Automotive.VehiclePerformanceCalculator.BaseTorque(rpm, idleRpm, redlineRpm);
        }

        public void TriggerHorn()
        {
            if (TryGetComponent(out DrivablePoliceCruiser policeCruiser))
            {
                policeCruiser.ToggleSiren();
                StartleNearbyPedestriansFromHorn();
                return;
            }
            if (GameFeelAudio.PlayCarHorn())
            {
                StartleNearbyPedestriansFromHorn();
                RealWorldDetailsSystem.Instance?.NotifyPlayerCarHorn(transform.position);
            }
        }

        public void ToggleHeadlights()
        {
            _headlightsManualOverride = true;
            _headlightsManualState = !_lastHeadlightOnVisual;
            UpdateHeadlightState();
            GameFeelAudio.PlayUiClick();
            if (PlayerModeController.Instance != null)
            {
                bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
                PlayerModeController.Instance.RaiseStatusMessage(_headlightsManualState
                    ? (isEn ? "Headlights turned on." : "Farlar açıldı.")
                    : (isEn ? "Headlights turned off." : "Farlar kapatıldı."));
            }
        }

        public string CycleCarRadio()
        {
            string station = TurkishCarRadio.CycleStation();
            GameFeelAudio.PlayUiClick();
            if (PlayerModeController.Instance != null)
            {
                bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
                PlayerModeController.Instance.RaiseStatusMessage(isEn ? $"Car Radio: {station}" : $"Araç Radyosu: {station}");
            }
            return station;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_driverCrashHurtCooldown > 0f)
            {
                _driverCrashHurtCooldown = Mathf.Max(0f, _driverCrashHurtCooldown - dt);
            }

            if (_alarmTimer > 0f)
            {
                _alarmTimer -= dt;
                _alarmPulseTimer -= dt;
                if (_alarmPulseTimer <= 0f)
                {
                    _alarmPulseTimer = 0.44f;
                    _alarmFlashOn = !_alarmFlashOn;
                    if (_alarmFlashOn)
                    {
                        _alarmHighTone = !_alarmHighTone;
                        RealWorldDetailsSystem.PlayCarAlarmChirp(transform.position, _alarmHighTone);
                    }
                    ApplyAlarmStrobeVisuals(_alarmFlashOn);
                }
                if (_alarmTimer <= 0f)
                {
                    SilenceCarAlarm();
                }
            }

            if (!_isPlayerDriving || _inputLocked || Keyboard.current == null)
            {
                return;
            }

            if (Keyboard.current.hKey.wasPressedThisFrame)
            {
                TriggerHorn();
            }

            if (Keyboard.current.lKey.wasPressedThisFrame)
            {
                ToggleHeadlights();
            }

            if (Keyboard.current.rKey.wasPressedThisFrame)
            {
                CycleCarRadio();
            }

            if (Keyboard.current.zKey.wasPressedThisFrame)
            {
                ToggleTurnSignal(-1);
            }
            else if (Keyboard.current.cKey.wasPressedThisFrame)
            {
                ToggleTurnSignal(1);
            }
            else if (Keyboard.current.xKey.wasPressedThisFrame)
            {
                ToggleTurnSignal(2);
            }
        }

        private bool IsAutoEmergencyHazards()
        {
            return _waterFloodTimer > 0f || (_damageSystem != null && (_damageSystem.IsStalled || _damageSystem.Health < 28f));
        }

        public void ToggleTurnSignal(int mode)
        {
            if (Condition.NoSignals)
            {
                PlayerModeController.Instance?.RaiseStatusMessage(LocalizationService.IsEnglish ? "Indicators dead: a fuse has blown." : "Sinyaller çalışmıyor: sigorta yanmış.");
                return;
            }
            _manualSignalState = (_manualSignalState == mode) ? 0 : mode;
            _signalTurnEngaged = false;
            _blinkerTimer = 0f;
            _blinkerPhaseOn = false;
            bool en = LocalizationService.IsEnglish;
            if (_manualSignalState == 0)
            {
                RestoreLightsAfterBlinker();
            }
            else if (PlayerModeController.Instance != null)
            {
                string msg = _manualSignalState == -1
                    ? (en ? "◀ Left turn signal ON" : "◀ Sol sinyal açık")
                    : (_manualSignalState == 1
                        ? (en ? "▶ Right turn signal ON" : "▶ Sağ sinyal açık")
                        : (en ? "⚠ Hazard flashers ON" : "⚠ Dörtlü flaşörler açık"));
                PlayerModeController.Instance.RaiseStatusMessage(msg);
            }
        }

        private void RestoreLightsAfterBlinker()
        {
            _headlightsInitialized = false;
            _lastBrakingVisual = !IsBraking;
            UpdateHeadlightState();
        }

        private void ApplyAlarmStrobeVisuals(bool on)
        {
            if (!_lightsCached) CacheVisualReferences();

            Color headCol = on ? new Color(1.0f, 0.72f, 0.14f) * 4.2f : Color.black;
            for (int i = 0; i < _headlightRenderers.Count; i++)
            {
                ApplyCachedLightEmission(_headlightRenderers[i], headCol, on);
            }

            float tailMult = on ? 4.2f : 0.25f;
            for (int i = 0; i < _taillightRenderers.Count; i++)
            {
                ApplyCachedLightEmission(_taillightRenderers[i], _taillightBaseEmissions[i] * tailMult, enableEmission: true);
            }
        }

        private void StartleNearbyPedestriansFromHorn()
        {
            Vector3 probeCenter = transform.position + transform.forward * 7.5f;
            Collider[] hits = Physics.OverlapSphere(probeCenter, 9.5f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null) continue;
                TownPedestrian ped = hits[i].GetComponentInParent<TownPedestrian>();
                if (ped != null)
                {
                    ProceduralHumanoid hum = ped.GetComponentInChildren<ProceduralHumanoid>();
                    if (hum != null)
                    {
                        hum.PlayStartled(1.25f);
                    }
                }
            }
        }

        private float _parkedSleepTimer;
        private bool _isParkedSleeping;

        private void FixedUpdate()
        {
            // Zero-cost sleep for parked unoccupied cars (prevents 10+ parked WheelCollider rigs from burning ARM CPU at 50 Hz!)
            if (!_isPlayerDriving && _rammedCoastTimer <= 0f && _waterFloodTimer <= 0f && _rb != null)
            {
                if (_isParkedSleeping)
                {
                    if (_rb.IsSleeping() || (_rb.linearVelocity.sqrMagnitude < 0.02f && _rb.angularVelocity.sqrMagnitude < 0.02f))
                    {
                        return;
                    }
                    _isParkedSleeping = false;
                    _parkedSleepTimer = 0f;
                }
                else if (_rb.IsSleeping() || (_rb.linearVelocity.sqrMagnitude < 0.015f && _rb.angularVelocity.sqrMagnitude < 0.015f))
                {
                    _parkedSleepTimer += Time.fixedDeltaTime;
                    if (_parkedSleepTimer >= 1.25f)
                    {
                        if (axleInfos != null)
                        {
                            for (int i = 0; i < axleInfos.Count; i++)
                            {
                                AxleInfo ax = axleInfos[i];
                                if (ax.leftWheel != null) { ax.leftWheel.motorTorque = 0f; ax.leftWheel.brakeTorque = maxBrakeTorque; }
                                if (ax.rightWheel != null) { ax.rightWheel.motorTorque = 0f; ax.rightWheel.brakeTorque = maxBrakeTorque; }
                            }
                        }
                        SyncWheelVisuals();
                        UpdateLightVisuals();
                        if (!_rb.isKinematic)
                        {
                            _rb.linearVelocity = Vector3.zero;
                            _rb.angularVelocity = Vector3.zero;
                            _rb.Sleep();
                        }
                        _isParkedSleeping = true;
                        return;
                    }
                }
                else
                {
                    _parkedSleepTimer = 0f;
                }
            }
            else
            {
                _isParkedSleeping = false;
                _parkedSleepTimer = 0f;
            }

            // Allow driving cleanly inside Atlas AVM's B1 Underground Covered Parking Garage (y = -4.60m)!
            if (transform.position.y < -9.5f)
            {
                Vector3 safePos = new Vector3(
                    Mathf.Clamp(transform.position.x, -1020f, 560f),
                    0.35f,
                    Mathf.Clamp(transform.position.z, -600f, 600f));
                TeleportAndReset(safePos, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                return;
            }
            if (_rb == null || axleInfos == null || axleInfos.Count == 0)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (_rammedCoastTimer > 0f)
            {
                _rammedCoastTimer = Mathf.Max(0f, _rammedCoastTimer - dt);
            }

            float speedKmh = SpeedKmh;
            float forwardMs = ForwardSpeedMs;

            if (_passed.Count > 0) RestorePassed();
            // Reliable high-speed pedestrian run-over & hood-launch physics sweep
            if (speedKmh >= 8f)
            {
                CheckPedestrianSweep(speedKmh);
            }

            // A borrowed or street car is put right on the forecourt of the auto service; the player's own car is repaired in its bay.
            if (_isPlayerDriving && speedKmh < 3.5f && OwnedCare == null && _damageSystem != null && _damageSystem.Health < 98f && RepairServiceLocator.OnForecourt(transform.position))
            {
                _damageSystem.RepairFull();
                PlayerModeController.Instance?.RaiseStatusMessage(LocalizationService.IsEnglish ? "🔧 Auto Service: Vehicle fully repaired!" : "🔧 Oto Servis: Araç tamamen onarıldı!");
            }

            float steerInput = 0f;
            float throttleInput = 0f;
            float brakeInput = 0f;
            bool handbrake = false;

            if (_isPlayerDriving && !_inputLocked && InputHub.Instance != null)
            {
                steerInput = InputHub.Instance.DriveSteer;
                throttleInput = InputHub.Instance.DriveThrottle;
                brakeInput = InputHub.Instance.DriveBrake;
                handbrake = InputHub.Instance.HandbrakeHeld;
            }
            ApplyExternalControl(ref steerInput, ref throttleInput, ref brakeInput, ref handbrake);
            ApplySpeedCap(ref throttleInput, ref brakeInput);

            float speedFactor120 = IsReversing ? 0f : Mathf.InverseLerp(0f, 120f, speedKmh);
            float maxSteerAtSpeed = Mathf.Lerp(maxSteeringAngleLowSpeed, maxSteeringAngleHighSpeed, speedFactor120);
            float baseSteerRate = DynSteerRate * Mathf.Lerp(Mathf.Max(steerRateLowSpeed, 165f), Mathf.Max(steerRateHighSpeed, 78f), speedFactor120);

            if (Mathf.Abs(steerInput) > 0.01f)
            {
                float targetSteer = steerInput * maxSteerAtSpeed;
                // Snappy 2.15x counter-steering boost when reversing wheel direction across center
                bool counterSteering = _currentSteerAngle * targetSteer < -0.5f;
                float steerRate = counterSteering ? baseSteerRate * 2.15f : baseSteerRate;
                _currentSteerAngle = Mathf.MoveTowards(_currentSteerAngle, targetSteer, steerRate * dt);
            }
            else
            {
                float centerRate = Mathf.Lerp(110f, 185f, Mathf.InverseLerp(0f, 60f, speedKmh));
                _currentSteerAngle = Mathf.MoveTowards(_currentSteerAngle, 0f, centerRate * dt);
            }

            ComputeAckermannAngles(_currentSteerAngle + DynSteerPull(forwardMs, serviceBrakeLast), out float leftSteerAngle, out float rightSteerAngle);

            if (_shiftTimer > 0f) _shiftTimer = Mathf.Max(0f, _shiftTimer - dt);
            if (_shiftCooldown > 0f) _shiftCooldown = Mathf.Max(0f, _shiftCooldown - dt);

            float drivenWheelRpmSum = 0f;
            int drivenWheelCount = 0;
            foreach (AxleInfo axle in axleInfos)
            {
                if (!axle.motor) continue;
                if (axle.leftWheel != null)
                {
                    drivenWheelRpmSum += Mathf.Abs(axle.leftWheel.rpm);
                    drivenWheelCount++;
                }
                if (axle.rightWheel != null)
                {
                    drivenWheelRpmSum += Mathf.Abs(axle.rightWheel.rpm);
                    drivenWheelCount++;
                }
            }
            float avgWheelRpm = drivenWheelCount > 0 ? drivenWheelRpmSum / drivenWheelCount : 0f;

            float effectiveThrottle = 0f;
            float serviceBrake = 0f;
            bool parked = (!_isPlayerDriving || _inputLocked) && !_externalActive;
            if (HoldBrakeUntilRelease)
            {
                _stopForward = !parked && brakeInput > .01f && throttleInput <= .01f && (_stopForward || forwardMs > .6f);
                _stopReverse = !parked && throttleInput > .01f && (_stopReverse || forwardMs < -.6f);
            }

            if (parked)
            {
                CurrentGear = 0;
                IsBraking = false;
                IsReversing = false;
            }
            else
            {
                if (throttleInput > 0.01f)
                {
                    if (forwardMs < -0.6f || (HoldBrakeUntilRelease && _stopReverse))
                    {
                        serviceBrake = throttleInput;
                        IsBraking = true;
                        IsReversing = false;
                    }
                    else
                    {
                        if (CurrentGear <= 0) CurrentGear = 1;
                        effectiveThrottle = throttleInput;
                        IsBraking = false;
                        IsReversing = false;
                    }
                }
                else if (brakeInput > 0.01f)
                {
                    if (forwardMs > 0.6f || (HoldBrakeUntilRelease && _stopForward))
                    {
                        serviceBrake = brakeInput;
                        IsBraking = true;
                        IsReversing = false;
                    }
                    else
                    {
                        CurrentGear = -1;
                        IsBraking = false;
                        IsReversing = true;
                        if (-forwardMs * 3.6f < maxReverseSpeedKmh)
                        {
                            effectiveThrottle = brakeInput;
                        }
                    }
                }
                else
                {
                    IsBraking = handbrake;
                    IsReversing = CurrentGear == -1 && forwardMs < -0.15f;
                    if (CurrentGear == -1 && Mathf.Abs(forwardMs) < 0.25f)
                    {
                        CurrentGear = 1;
                    }
                }
            }

            bool hasFuel = fuel > 0.0001f;
            if (!hasFuel)
            {
                if (_isPlayerDriving && effectiveThrottle > 0.1f && !_warnedEmptyFuel)
                {
                    _warnedEmptyFuel = true;
                    if (PlayerNeedsController.Instance != null)
                    {
                        // Surface empty-tank hint once
                        PlayerModeController mode = PlayerModeController.Instance;
                        if (mode != null)
                        {
                            mode.RaiseStatusMessage(LocalizationService.Tr("ui.fuel.empty", "Yakıt bitti! Benzin istasyonuna uğra."));
                        }
                    }
                }
                effectiveThrottle = 0f;
            }

            CurrentThrottle = effectiveThrottle;
            serviceBrakeLast = serviceBrake;

            float activeGearRatio = 0f;
            if (CurrentGear == -1)
            {
                activeGearRatio = reverseGearRatio;
            }
            else if (CurrentGear >= 1 && gearRatios != null && gearRatios.Length > 0)
            {
                int idx = Mathf.Clamp(CurrentGear - 1, 0, gearRatios.Length - 1);
                activeGearRatio = GearRatio(idx);
            }

            float driveRatio = finalDriveRatio * (Dynamics != null ? Dynamics.FinalDrive : 1f);
            float wheelDrivenRpm = avgWheelRpm * activeGearRatio * driveRatio;
            float clutchSlipFloor = hasFuel ? (idleRpm + effectiveThrottle * 750f) : 0f;
            float targetRpm = (CurrentGear == 0 || !hasFuel)
                ? (hasFuel ? idleRpm : 0f)
                : Mathf.Clamp(Mathf.Max(clutchSlipFloor, wheelDrivenRpm), idleRpm, redlineRpm);

            if (_shiftTimer > 0f && hasFuel)
            {
                targetRpm = Mathf.Max(idleRpm, targetRpm * 0.85f);
            }

            EngineRpm = Mathf.Lerp(EngineRpm, targetRpm, 1f - Mathf.Exp(-10f * dt));

            // Consume fuel proportional to throttle * rpm (full tank ≈ 15 minutes of driving)
            if (_isPlayerDriving && !_inputLocked && OwnedCare != null)
            {
                SampleOwnership(dt, speedKmh, effectiveThrottle, Mathf.Max(serviceBrake, handbrake ? 1f : 0f));
            }
            else if (_isPlayerDriving && !_inputLocked && hasFuel)
            {
                float rpmNorm = Mathf.Clamp01(EngineRpm / Mathf.Max(1000f, redlineRpm));
                float burnFactor = 0.03f + 0.97f * (effectiveThrottle * rpmNorm);
                float burnPerSec = burnFactor / 380f;
                fuel = Mathf.Max(0f, fuel - burnPerSec * dt);

                if (PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan == this &&
                    SaveManager.Instance != null && SaveManager.Instance.Data != null)
                {
                    SaveManager.Instance.Data.missionSedanFuel = fuel;
                }
            }

            if (!parked && hasFuel && CurrentGear >= 1 && gearRatios != null && _shiftTimer <= 0f && _shiftCooldown <= 0f)
            {
                if (EngineRpm >= upshiftRpm && CurrentGear < gearRatios.Length && effectiveThrottle > 0.1f)
                {
                    CurrentGear++;
                    _shiftTimer = shiftDuration * DynShift;
                    ShiftCount++;
                    _shiftCooldown = shiftDuration + 0.30f;
                    activeGearRatio = GearRatio(CurrentGear - 1);
                    // Tactile gear-shift suspension nod, exhaust puff & subtle FOV kick
                    _shiftPitchKick = 1.65f;
                    if (_isPlayerDriving)
                    {
                        if (_cachedCamRig == null) _cachedCamRig = FindAnyObjectByType<OurWorld.CameraSystem.ThirdPersonCameraRig>();
                        _cachedCamRig?.AddFovImpulse(1.25f);
                        _engineAudio?.PlayGearShiftClick(upshift: true);
                        Vector3 shiftExhaust = _rig ? _rig.Exhaust : transform.TransformPoint(new Vector3(-0.42f, 0.30f, -2.28f));
                        VisualEffectsManager.SpawnNitroExhaust(shiftExhaust, -transform.forward, _response.Backfire(EngineRpm, effectiveThrottle));
                    }
                }
                else if (EngineRpm <= downshiftRpm && CurrentGear > 1)
                {
                    CurrentGear--;
                    _shiftTimer = shiftDuration * 0.75f * DynShift;
                    _shiftCooldown = shiftDuration + 0.30f;
                    activeGearRatio = GearRatio(CurrentGear - 1);
                    _shiftPitchKick = -0.85f;
                    if (_isPlayerDriving)
                    {
                        _engineAudio?.PlayGearShiftClick(upshift: false);
                    }
                }
            }

            // Real-world water flooding / hydro-lock + wet rain road physics + surface texture & puddle splash!
            float roadWetness = NeighborhoodWeatherSystem.Instance != null ? NeighborhoodWeatherSystem.Instance.Wetness01 : 0f;
            bool isRaining = NeighborhoodWeatherSystem.Instance != null &&
                             NeighborhoodWeatherSystem.Instance.CurrentWeather == NeighborhoodWeatherState.SummerShower;
            bool inPuddle = IslandThemeOverhaul.IsPositionInPuddle(transform.position);
            IsRoadWet = isRaining || roadWetness > 0.35f || inPuddle;

            _surfaceSampleTimer -= dt;
            if (_surfaceSampleTimer <= 0f)
            {
                _surfaceSampleTimer = 0.22f;
                SampleVehicleRoadSurface();
            }

            // Gradual realistic paint dirt accumulation off-road or in rain (cleaned at Aydos Oto Yıkama!)
            if (_isPlayerDriving && speedKmh > 14f)
            {
                float dirtRate = CurrentRoadSurface == VehicleRoadSurface.OffroadGrass || CurrentRoadSurface == VehicleRoadSurface.Sand
                    ? 0.018f
                    : (IsRoadWet ? 0.0055f : 0f);
                if (Dynamics == null && dirtRate > 0f && _dirtiness01 < 1f)
                {
                    _dirtiness01 = Mathf.Min(1f, _dirtiness01 + dirtRate * dt);
                    if (_dirtiness01 - _appliedDirtiness >= 0.08f)
                    {
                        _appliedDirtiness = _dirtiness01;
                        ApplyPaintDirtinessVisual();
                    }
                }
            }

            bool inWater = WaterZone.TrySampleWater(transform.position, out float waterSurfY, out _);
            float waterDepth = inWater ? (waterSurfY - transform.position.y) : 0f;

            if (waterDepth > 0.22f)
            {
                // Heavy hydrodynamic drag in deep water + splash spray
                _rb.AddForce(-_rb.linearVelocity * (_rb.mass * Mathf.Clamp(waterDepth * 2.2f, 0.5f, 3.4f)), ForceMode.Force);
                _wetSprayTimer -= dt;
                if (_wetSprayTimer <= 0f && speedKmh > 6f)
                {
                    _wetSprayTimer = 0.20f;
                    VisualEffectsManager.SpawnWaterSplash(
                        new Vector3(transform.position.x, waterSurfY, transform.position.z),
                        bigDive: speedKmh > 24f);
                }

                if (waterDepth > 0.52f)
                {
                    _deepWaterSubmergeTime += dt;
                    if (_deepWaterSubmergeTime >= 0.85f && _waterFloodTimer <= 0f)
                    {
                        _waterFloodTimer = 7.0f;
                        RealWorldDetailsSystem.PlayEngineSputter();
                        Vector3 hoodPos = transform.TransformPoint(new Vector3(0f, 0.95f, 1.55f));
                        VisualEffectsManager.SpawnTireSmoke(hoodPos, Vector3.up * 1.4f, 1.25f);
                        if (_isPlayerDriving && PlayerModeController.Instance != null)
                        {
                            bool enW = LocalizationService.IsEnglish;
                            PlayerModeController.Instance.RaiseStatusMessage(enW
                                ? "🌊 Engine hydro-locked in deep water! Exit the car or wait for it to dry."
                                : "🌊 Motor su aldı ve stop etti! Sudan çık ya da kurumasını bekle.");
                        }
                    }
                }
            }
            else
            {
                _deepWaterSubmergeTime = Mathf.Max(0f, _deepWaterSubmergeTime - dt * 2f);
                if (_waterFloodTimer > 0f)
                {
                    _waterFloodTimer = Mathf.Max(0f, _waterFloodTimer - dt);
                    if (_waterFloodTimer <= 0f && _isPlayerDriving && PlayerModeController.Instance != null)
                    {
                        bool enDry = LocalizationService.IsEnglish;
                        PlayerModeController.Instance.RaiseStatusMessage(enDry
                            ? "🔧 Engine dried out and restarted!"
                            : "🔧 Motor kurudu, tekrar çalıştı!");
                    }
                }
            }

            if ((isRaining || inPuddle) && !inWater && _isPlayerDriving && speedKmh > (inPuddle ? 10f : 22f))
            {
                _wetSprayTimer -= dt;
                if (_wetSprayTimer <= 0f)
                {
                    _wetSprayTimer = inPuddle ? 0.09f : 0.14f;
                    Vector3 rearL = transform.TransformPoint(new Vector3(-0.82f, 0.14f, -1.45f));
                    Vector3 rearR = transform.TransformPoint(new Vector3( 0.82f, 0.14f, -1.45f));
                    VisualEffectsManager.SpawnWaterSplash(rearL, bigDive: inPuddle && speedKmh > 32f);
                    VisualEffectsManager.SpawnWaterSplash(rearR, bigDive: inPuddle && speedKmh > 32f);
                }
            }

            // Off-road dirt/sand wheel dust plumes
            if ((CurrentRoadSurface == VehicleRoadSurface.OffroadGrass || CurrentRoadSurface == VehicleRoadSurface.Sand) &&
                !inWater && _isPlayerDriving && speedKmh > 16f)
            {
                _offroadDustTimer -= dt;
                if (_offroadDustTimer <= 0f)
                {
                    _offroadDustTimer = 0.12f;
                    Color dustCol = CurrentRoadSurface == VehicleRoadSurface.Sand
                        ? new Color(0.92f, 0.82f, 0.58f, 1f)
                        : new Color(0.54f, 0.48f, 0.36f, 1f);
                    VisualEffectsManager.SpawnFootDust(transform.TransformPoint(new Vector3(-0.82f, 0.06f, -1.38f)), false, dustCol);
                    VisualEffectsManager.SpawnFootDust(transform.TransformPoint(new Vector3( 0.82f, 0.06f, -1.38f)), false, dustCol);
                }
            }

            float perDrivenWheelTorque = 0f;
            float liveFactor = _response.TorqueFactor(_tuningTurboMult, EngineRpm, effectiveThrottle,
                !parked && hasFuel && _shiftTimer <= 0f && _waterFloodTimer <= 0f && !handbrake, dt);
            float damageTorqueMult = _damageSystem != null ? _damageSystem.EngineTorqueMultiplier : 1f;
            if (!parked && hasFuel && _waterFloodTimer <= 0f && damageTorqueMult > 0.01f && !handbrake && _shiftTimer <= 0f && effectiveThrottle > 0.001f && drivenWheelCount > 0 && activeGearRatio > 0f)
            {
                if (_rb.IsSleeping() && !_rb.isKinematic) _rb.WakeUp();
                float engineTorque = EvaluateEngineTorque(EngineRpm) * DynTorque(EngineRpm, speedKmh) * damageTorqueMult * VehicleCare.EngineMultiplier(OwnedCare) * liveFactor * _dealershipTorqueMult;
                // Legacy Shop/Mall turbo kit is already folded into turboStage >= 1 in ApplyTuningFromSave;
                // never double-count it on top of Stage 1-3 turbo!
                if (SaveManager.Instance != null && SaveManager.Instance.Data != null &&
                    SaveManager.Instance.Data.hasTurboKit && SaveManager.Instance.Data.carTurboStage <= 0 &&
                    !SaveManager.Instance.Data.carHasTurboUpgrade)
                {
                    engineTorque *= 1.10f;
                }
                float totalWheelTorque = engineTorque * effectiveThrottle * activeGearRatio * driveRatio * drivetrainEfficiency * DynEfficiency;
                float sign = CurrentGear == -1 ? -1f : 1f;
                perDrivenWheelTorque = (totalWheelTorque / drivenWheelCount) * sign;
            }

            float engineBrakeTorque = 0f;
            if (!parked && !handbrake && serviceBrake <= 0.01f && effectiveThrottle <= 0.01f && CurrentGear != 0 && Mathf.Abs(forwardMs) > 0.4f)
            {
                float rpmNorm = Mathf.InverseLerp(idleRpm, redlineRpm, EngineRpm);
                engineBrakeTorque = 18f + rpmNorm * 130f;
            }

            float wetGrip = inPuddle ? 1f : Mathf.Max(isRaining ? 0.35f : 0f, roadWetness);
            float rainGripMult = Mathf.Lerp(1f, 0.80f * (Dynamics != null ? Dynamics.WetGrip : 1f), wetGrip);
            float offroadGripMult = CurrentRoadSurface switch
            {
                VehicleRoadSurface.Cobblestone => 0.92f,
                VehicleRoadSurface.OffroadGrass => 0.78f,
                VehicleRoadSurface.Sand => 0.68f,
                _ => 1f
            };
            if (Dynamics != null && (CurrentRoadSurface == VehicleRoadSurface.OffroadGrass || CurrentRoadSurface == VehicleRoadSurface.Sand)) offroadGripMult *= Dynamics.DirtGrip;
            float targetRearStiffness = ((!parked && handbrake) ? handbrakeRearSidewaysStiffness : baseRearSidewaysStiffness) * rainGripMult * offroadGripMult * CareGripMultiplier * (Dynamics != null ? Dynamics.RearGrip : 1f);
            float stiffnessRate = targetRearStiffness < _currentRearSidewaysStiffness ? 12f : 4.5f;
            _currentRearSidewaysStiffness = Mathf.MoveTowards(_currentRearSidewaysStiffness, targetRearStiffness, stiffnessRate * dt);

            float maxRearSlip = 0f;

            for (int i = 0; i < axleInfos.Count; i++)
            {
                AxleInfo axle = axleInfos[i];
                if (axle.leftWheel == null || axle.rightWheel == null) continue;

                bool isFront = axle.steering;
                bool isRear = !axle.steering;

                if (axle.steering)
                {
                    axle.leftWheel.steerAngle = leftSteerAngle;
                    axle.rightWheel.steerAngle = rightSteerAngle;
                }

                if (axle.motor)
                {
                    float axleTorque = perDrivenWheelTorque;
                    if (Dynamics != null) axleTorque *= drivenWheelCount * .5f * (isFront ? Dynamics.FrontTorque : 1f - Dynamics.FrontTorque);
                    // A locked differential hands torque to the slower wheel of the axle.
                    float share = Dynamics != null ? Mathf.Clamp((axle.leftWheel.rpm - axle.rightWheel.rpm) * .02f, -1f, 1f) * Dynamics.DiffLock * .8f * Mathf.Sign(axleTorque) : 0f;
                    axle.leftWheel.motorTorque = axleTorque * (1f - share);
                    axle.rightWheel.motorTorque = axleTorque * (1f + share);
                }
                else
                {
                    axle.leftWheel.motorTorque = 0f;
                    axle.rightWheel.motorTorque = 0f;
                }

                if (isRear)
                {
                    WheelFrictionCurve sideL = axle.leftWheel.sidewaysFriction;
                    sideL.stiffness = _currentRearSidewaysStiffness;
                    axle.leftWheel.sidewaysFriction = sideL;

                    WheelFrictionCurve sideR = axle.rightWheel.sidewaysFriction;
                    sideR.stiffness = _currentRearSidewaysStiffness;
                    axle.rightWheel.sidewaysFriction = sideR;
                }

                if (Dynamics != null) ApplyWheelGrip(axle, isFront, rainGripMult * offroadGripMult * CareGripMultiplier);

                float baseWheelBrake = 0f;
                bool applyAbs = false;
                if (parked)
                {
                    // Release parked brake briefly when rammed so parked cars physically shove & spin!
                    baseWheelBrake = _rammedCoastTimer > 0f ? 140f : parkedBrakeTorque;
                }
                else if (handbrake && isRear)
                {
                    baseWheelBrake = parkedBrakeTorque;
                }
                else if (serviceBrake > 0.01f)
                {
                    float bias = Dynamics != null ? Dynamics.BrakeBias : frontBrakeBias;
                    float biasMultiplier = isFront ? (bias * 2f) : ((1f - bias) * 2f);
                    baseWheelBrake = maxBrakeTorque * _tuningBrakeMult * DynBrake * CareBrakeMultiplier * serviceBrake * biasMultiplier;
                    applyAbs = true;
                }
                else if (axle.motor && engineBrakeTorque > 0f)
                {
                    baseWheelBrake = engineBrakeTorque;
                }

                axle.leftWheel.brakeTorque = ComputeAbsBrakeTorque(axle.leftWheel, baseWheelBrake, applyAbs, isRear, ref maxRearSlip, true, inWater, wetGrip);
                axle.rightWheel.brakeTorque = ComputeAbsBrakeTorque(axle.rightWheel, baseWheelBrake, applyAbs, isRear, ref maxRearSlip, false, inWater, wetGrip);

                ApplyAntiRoll(axle.leftWheel, axle.rightWheel, Dynamics == null ? 1f : (isFront ? Dynamics.AntiRollF : Dynamics.AntiRollR) * Condition.Roll);
            }

            MaxRearSidewaysSlip = maxRearSlip;

            // Check airborne state for GTA Mid-Air Pitch/Roll Control & Stunt Jump detection!
            bool anyWheelGrounded = false;
            for (int i = 0; i < axleInfos.Count; i++)
            {
                AxleInfo ax = axleInfos[i];
                if ((ax.leftWheel != null && ax.leftWheel.isGrounded) || (ax.rightWheel != null && ax.rightWheel.isGrounded))
                {
                    anyWheelGrounded = true;
                    break;
                }
            }
            IsAllWheelsAirborne = !anyWheelGrounded;

            // GTA 5/6 Mid-Air Chassis Control: W/S pitches nose, A/D rolls/steers smoothly while flying off stunt ramps!
            if (_isPlayerDriving && !_inputLocked && IsAllWheelsAirborne && speedKmh > 25f)
            {
                float pitchInput = throttleInput - brakeInput;
                _rb.AddRelativeTorque(new Vector3(pitchInput * _rb.mass * 1.15f, steerInput * _rb.mass * 0.45f, -steerInput * _rb.mass * 1.35f), ForceMode.Force);
            }

            // GTA Burnout Launch: hold Gas + Brake/Handbrake at standstill -> redline rubber smoke -> release for explosive launch!
            if (_isPlayerDriving && !_inputLocked && !IsAllWheelsAirborne && fuel > 0.01f && (_damageSystem == null || !_damageSystem.IsStalled))
            {
                bool burningOut = throttleInput > 0.65f && (brakeInput > 0.45f || handbrake) && speedKmh < 7.5f;
                if (burningOut)
                {
                    _burnoutCharge01 = Mathf.Min(1f, _burnoutCharge01 + dt * 0.85f);
                    EngineRpm = Mathf.Lerp(EngineRpm, redlineRpm * 0.90f, 1f - Mathf.Exp(-8f * dt));
                    _driftSmokeTimer -= dt;
                    if (_driftSmokeTimer <= 0f)
                    {
                        _driftSmokeTimer = 0.055f;
                        Vector3 rearL = transform.TransformPoint(new Vector3(-0.82f, 0.14f, -1.32f));
                        Vector3 rearR = transform.TransformPoint(new Vector3( 0.82f, 0.14f, -1.32f));
                        VisualEffectsManager.SpawnTireSmoke(rearL, -transform.forward * 2.2f, 1.30f);
                        VisualEffectsManager.SpawnTireSmoke(rearR, -transform.forward * 2.2f, 1.30f);
                    }
                }
                else if (_burnoutCharge01 >= 0.45f && throttleInput > 0.5f && brakeInput < 0.2f && !handbrake)
                {
                    float launchImpulse = Mathf.Lerp(5.5f, 10.5f, _burnoutCharge01) * (Dynamics != null ? Dynamics.Launch : 1f);
                    _rb.AddForce(transform.forward * (_rb.mass * launchImpulse), ForceMode.Impulse);
                    _burnoutCharge01 = 0f;
                    _cachedCamRig?.AddFovImpulse(4.8f);
                    _cachedCamRig?.AddShake(0.14f, 0.22f);
                    Vector3 rearL = transform.TransformPoint(new Vector3(-0.82f, 0.14f, -1.32f));
                    Vector3 rearR = transform.TransformPoint(new Vector3( 0.82f, 0.14f, -1.32f));
                    VisualEffectsManager.SpawnTireSmoke(rearL, -transform.forward * 3.5f, 1.45f);
                    VisualEffectsManager.SpawnTireSmoke(rearR, -transform.forward * 3.5f, 1.45f);
                }
                else
                {
                    _burnoutCharge01 = Mathf.MoveTowards(_burnoutCharge01, 0f, dt * 1.4f);
                }
            }

            // Gentle drift yaw-stabilization assist: keeps handbrake drifts sweeping & controllable instead of uncontrollable snap-spins
            if (_isPlayerDriving && !_inputLocked && maxRearSlip > 0.32f && speedKmh > 18f)
            {
                float yawVel = _rb.angularVelocity.y;
                float excessYaw = Mathf.Abs(yawVel) > 1.35f ? yawVel : yawVel * 0.55f;
                float stabStrength = Mathf.InverseLerp(0.32f, 1.15f, maxRearSlip) * 1.45f;
                _rb.AddTorque(Vector3.up * (-excessYaw * stabStrength * _rb.mass * 0.42f), ForceMode.Force);
            }

            // --- Rechargeable Nitro Boost (Left Shift / Boost while driving) + Drift-to-Charge & Drift Cash Bonus! ---
            bool nitroActiveNow = false;
            if (_isPlayerDriving && !_inputLocked && fuel > 0.01f && (_damageSystem == null || !_damageSystem.IsStalled))
            {
                bool isDriftingNow = maxRearSlip > 0.34f && speedKmh > 20f;
                // Rear contact FX are emitted from the existing ABS wheel samples.
                if (effectiveThrottle > 0.65f && speedKmh < 38f)
                {
                    _exhaustWispTimer -= dt;
                    if (_exhaustWispTimer <= 0f)
                    {
                        _exhaustWispTimer = 0.16f;
                        Vector3 exhaustPos = _rig ? _rig.Exhaust : transform.TransformPoint(new Vector3(-0.42f, 0.30f, -2.28f));
                        VisualEffectsManager.SpawnNitroExhaust(exhaustPos, -transform.forward, isNitro: false);
                    }
                }

                if (isDriftingNow)
                {
                    _driftStreakSeconds += dt;
                    _driftGraceTimer = 0.45f;
                    _nitroCharge = Mathf.Min(1f, _nitroCharge + dt * 0.42f);
                }
                else
                {
                    if (_driftGraceTimer > 0f)
                    {
                        _driftGraceTimer -= dt;
                    }
                    else if (_driftStreakSeconds >= 1.1f)
                    {
                        int driftBonus = Mathf.Clamp(Mathf.RoundToInt(_driftStreakSeconds * 16f), 15, 65);
                        if (SaveManager.Instance != null)
                        {
                            SaveManager.Instance.AddMoney(driftBonus);
                        }
                        GameFeelAudio.PlayCoinChime();
                        if (PlayerModeController.Instance != null)
                        {
                            bool enDrift = LocalizationService.IsEnglish;
                            int nitroPct = Mathf.RoundToInt(_nitroCharge * 100f);
                            PlayerModeController.Instance.RaiseStatusMessage(enDrift
                                ? $"Awesome Drift! (+{driftBonus} ₺ · Nitro: {nitroPct}%)"
                                : $"Harika Drift! (+{driftBonus} ₺ · Nitro: %{nitroPct})");
                        }
                        _driftStreakSeconds = 0f;
                    }
                    else
                    {
                        _driftStreakSeconds = 0f;
                    }
                }

                bool shiftHeld = (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) ||
                                 (InputHub.Instance != null && InputHub.Instance.SprintHeld);
                if (shiftHeld && throttleInput > 0.1f && _nitroCharge > 0.04f)
                {
                    nitroActiveNow = true;
                    _wasNitroEmptyWarned = false;
                    _nitroCharge = Mathf.Max(0f, _nitroCharge - dt * 0.40f);
                    _rb.AddForce(transform.forward * (_rb.mass * (10.5f + _nitroStage * 0.9f)), ForceMode.Force);
                    _nitroFxTimer -= dt;
                    if (_nitroFxTimer <= 0f)
                    {
                        _nitroFxTimer = 0.055f;
                        Vector3 exhaustPos = _rig ? _rig.Exhaust : transform.TransformPoint(new Vector3(-0.42f, 0.30f, -2.35f));
                        VisualEffectsManager.SpawnNitroExhaust(exhaustPos, -transform.forward, isNitro: true);
                        DayNightCycle.Instance?.PulseImpactChromatic(0.11f);
                    }
                }
                else
                {
                    if (shiftHeld && _nitroCharge <= 0.04f && !_wasNitroEmptyWarned)
                    {
                        _wasNitroEmptyWarned = true;
                        if (PlayerModeController.Instance != null)
                        {
                            bool isEnNitro = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
                            PlayerModeController.Instance.RaiseStatusMessage(isEnNitro ? "Nitro empty — drift to recharge quickly!" : "Nitro bitti — Drift yaparak hızla doldur!");
                        }
                    }
                    _nitroCharge = Mathf.Min(1f, _nitroCharge + dt * 0.11f);
                }
            }
            if (_isPlayerDriving && nitroActiveNow != _nitroVisualActive)
            {
                _nitroVisualActive = nitroActiveNow;
                if (_cachedCamRig == null) _cachedCamRig = FindAnyObjectByType<OurWorld.CameraSystem.ThirdPersonCameraRig>();
                _cachedCamRig?.SetNitroBoost(_nitroVisualActive);
            }

            Vector3 vel = _rb.linearVelocity;
            float speedMs = vel.magnitude;
            if (speedMs > 0.05f)
            {
                float aeroDrag = 0.5f * airDensity * (Dynamics != null ? Dynamics.DragCd * Condition.Drag * Dynamics.Area : dragCoefficient * frontalArea) * speedMs * speedMs;
                float rollingDrag = rollingResistanceFactor * speedMs;
                _rb.AddForce(-(vel / speedMs) * (aeroDrag + rollingDrag), ForceMode.Force);
            }

            if (Dynamics == null) _rb.AddForce(-transform.up * (downforceFactor * speedMs), ForceMode.Force);
            else ApplyAero(speedMs);
            UpdateBodyRollPitch(vel, dt);
        }

        private float _lastRecklessAlertTime = -10f;

        private void CheckPedestrianSweep(float speedKmh)
        {
            if (_isPlayerDriving && speedKmh >= 66f && Time.time - _lastRecklessAlertTime > 4.5f)
            {
                _lastRecklessAlertTime = Time.time;
                NpcWorldAwareness.NotifyRecklessDriving(transform.position, transform.forward, speedKmh);
            }

            Vector3 boxCenter = transform.TransformPoint(new Vector3(0f, 0.85f, 0.15f));
            Vector3 halfExtents = new Vector3(1.06f, 0.85f, 2.38f);
            // Whoever will be reached within the next steps is let through before the physics makes a wall of them
            float reach = speedKmh / 3.6f * .08f + .4f;
            Vector3 way = _rb.linearVelocity.normalized;
            int count = Physics.OverlapBoxNonAlloc(boxCenter + way * (reach * .5f), halfExtents + new Vector3(.15f, .1f, reach * .5f), _pedOverlapBuffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = _pedOverlapBuffer[i];
                if (col == null || !NpcSmartNavigation.IsPerson(col) || col.transform.IsChildOf(transform) || col.GetComponentInParent<PlayerFootController>() != null) continue;
                PassThrough(col);
            }

            count = Physics.OverlapBoxNonAlloc(boxCenter, halfExtents, _pedOverlapBuffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = _pedOverlapBuffer[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                TownPedestrian ped = col.GetComponentInParent<TownPedestrian>();
                if (ped != null)
                {
                    if (!ped.OnHitByVehicle(transform.position, _rb.linearVelocity, speedKmh)) continue;
                    LoseSpeedToPerson();
                    if (_damageSystem != null)
                    {
                        Vector3 hitPt = col.ClosestPoint(transform.position + transform.forward * 1.8f + Vector3.up * 0.75f);
                        _damageSystem.ApplyPedestrianHitFeedback(hitPt, -transform.forward, speedKmh, _isPlayerDriving);
                    }
                    continue;
                }

                LivingNpcColliderBridge living = col.GetComponentInParent<LivingNpcColliderBridge>();
                if (living != null)
                {
                    if (!living.NotifyHitByVehicle(transform.position, _rb.linearVelocity, speedKmh)) continue;
                    LoseSpeedToPerson();
                    if (_damageSystem != null)
                    {
                        Vector3 hitPt = col.ClosestPoint(transform.position + transform.forward * 1.8f + Vector3.up * 0.75f);
                        _damageSystem.ApplyPedestrianHitFeedback(hitPt, -transform.forward, speedKmh, _isPlayerDriving);
                    }
                    continue;
                }

                if (NpcSmartNavigation.IsPerson(col))
                {
                    if (col.GetComponentInParent<PlayerFootController>() != null || !StrikeAnybody(col, speedKmh)) continue;
                    LoseSpeedToPerson();
                    if (_damageSystem != null) _damageSystem.ApplyPedestrianHitFeedback(col.ClosestPoint(transform.position + transform.forward * 1.8f + Vector3.up * .75f), -transform.forward, speedKmh, _isPlayerDriving);
                    continue;
                }

                // Wake kinematic-until-hit DynamicWorldProps on car collision so parked props fly cleanly!
                DynamicWorldProp dynProp = col.GetComponentInParent<DynamicWorldProp>();
                if (dynProp != null && speedKmh >= 6f)
                {
                    Vector3 hitPt = col.ClosestPoint(transform.position + transform.forward * 1.8f + Vector3.up * 0.55f);
                    Vector3 impulse = (_rb.linearVelocity * 0.75f + Vector3.up * Mathf.Clamp(speedKmh * 0.08f, 1.2f, 4.5f)) *
                                      Mathf.Clamp(dynProp.MassKg * 0.55f, 8f, 32f);
                    dynProp.ApplyPunchOrCrashImpulse(impulse, hitPt, speedKmh >= 24f);
                }
            }
        }

        private void LateUpdate()
        {
            if (_isParkedSleeping && !_isPlayerDriving && _alarmTimer <= 0f && !IsAutoEmergencyHazards())
            {
                return;
            }
            UpdateLightVisuals();
            SyncWheelVisuals();

            if (steeringWheelTransform != null && _steeringWheelCached)
            {
                steeringWheelTransform.localRotation = _steeringWheelBaseRot * Quaternion.Euler(0f, -_currentSteerAngle * 4.5f, 0f);
            }

            if (_isPlayerDriving)
            {
                if (_cachedCamRig == null && UnityEngine.Camera.main != null)
                {
                    _cachedCamRig = UnityEngine.Camera.main.GetComponent<OurWorld.CameraSystem.ThirdPersonCameraRig>();
                }
                bool hideDriverForCockpit = _cachedCamRig != null && _cachedCamRig.IsFirstPerson && !_cachedCamRig.IsAimOrSportOverride;
                if (seatedDriverObject != null && seatedDriverObject.activeSelf == hideDriverForCockpit)
                {
                    seatedDriverObject.SetActive(!hideDriverForCockpit);
                }
                if (!hideDriverForCockpit && _seatedDriverHumanoid != null)
                {
                    _seatedDriverHumanoid.SetSteeringAngle(_currentSteerAngle);
                    _seatedDriverHumanoid.SetSteeringWheel(steeringWheelTransform);
                    float pedalHint = IsBraking ? -0.85f : CurrentThrottle;
                    _seatedDriverHumanoid.SetDrivingDynamics(pedalHint, -_bodyPitch * 4.0f);
                }
            }
        }

        private void ComputeAckermannAngles(float centerSteerDeg, out float leftDeg, out float rightDeg)
        {
            if (Mathf.Abs(centerSteerDeg) < 0.05f)
            {
                leftDeg = 0f;
                rightDeg = 0f;
                return;
            }

            float tanAngle = Mathf.Tan(Mathf.Abs(centerSteerDeg) * Mathf.Deg2Rad);
            float turnRadius = wheelbase / Mathf.Max(0.0001f, tanAngle);
            float halfTrack = trackWidth * 0.5f;

            float innerDeg = Mathf.Atan(wheelbase / Mathf.Max(0.5f, turnRadius - halfTrack)) * Mathf.Rad2Deg;
            float outerDeg = Mathf.Atan(wheelbase / (turnRadius + halfTrack)) * Mathf.Rad2Deg;
            innerDeg = Mathf.Clamp(innerDeg, 0f, 45f);
            outerDeg = Mathf.Clamp(outerDeg, 0f, 45f);

            if (centerSteerDeg > 0f)
            {
                leftDeg = outerDeg;
                rightDeg = innerDeg;
            }
            else
            {
                leftDeg = -innerDeg;
                rightDeg = -outerDeg;
            }
        }

        private float ComputeAbsBrakeTorque(
            WheelCollider wc,
            float requestedBrake,
            bool applyAbs,
            bool trackRearSlip,
            ref float maxRearSlip, bool left, bool submerged, float wet)
        {
            if (wc.GetGroundHit(out WheelHit hit))
            {
                if (trackRearSlip)
                {
                    if (_isPlayerDriving && !_inputLocked)
                        _response.Trace(left, in hit, _rb, CurrentRoadSurface, submerged, wet);
                    float sideSlip = Mathf.Abs(hit.sidewaysSlip);
                    if (sideSlip > maxRearSlip) maxRearSlip = sideSlip;
                }

                if (applyAbs && requestedBrake > 0f && Mathf.Abs(hit.forwardSlip) > absSlipThreshold)
                {
                    return requestedBrake * 0.5f;
                }
            }

            return requestedBrake;
        }

        private void UpdateBodyRollPitch(Vector3 currentVel, float dt)
        {
            if (bodyVisualRoot == null) return;

            Vector3 worldAccel = (currentVel - _prevVelocity) / Mathf.Max(0.001f, dt);
            _prevVelocity = currentVel;

            float longAccel = Vector3.Dot(worldAccel, transform.forward);
            float latAccel = Vector3.Dot(worldAccel, transform.right);

            _shiftPitchKick = Mathf.Lerp(_shiftPitchKick, 0f, 1f - Mathf.Exp(-9.5f * dt));
            float targetPitch = Mathf.Clamp(-longAccel * 0.28f + _shiftPitchKick, -3.2f, 3.2f);
            float targetRoll = Mathf.Clamp(latAccel * 0.32f, -3.8f, 3.8f);

            float blend = 1f - Mathf.Exp(-8.5f * dt);
            _bodyPitch = Mathf.Lerp(_bodyPitch, targetPitch, blend);
            _bodyRoll = Mathf.Lerp(_bodyRoll, targetRoll, blend);

            bodyVisualRoot.localRotation = Quaternion.Euler(_bodyPitch, 0f, _bodyRoll);
            if (_rig) _rig.EngineMotion(_isPlayerDriving && fuel > 0 ? EngineRpm : 0);

            if (_isPlayerDriving)
            {
                if (_cachedCamRig == null) _cachedCamRig = FindAnyObjectByType<OurWorld.CameraSystem.ThirdPersonCameraRig>();
                if (_cachedCamRig != null)
                {
                    float speedNorm = Mathf.InverseLerp(8f, 85f, currentVel.magnitude * 3.6f);
                    float latG = Mathf.Clamp(latAccel / 9.81f, -1.4f, 1.4f);
                    float roughness = CurrentRoadSurface switch
                    {
                        VehicleRoadSurface.OffroadGrass => 0.78f * speedNorm,
                        VehicleRoadSurface.Sand => 0.66f * speedNorm,
                        VehicleRoadSurface.Cobblestone => 0.44f * speedNorm,
                        _ => 0.08f * speedNorm
                    };
                    _cachedCamRig.SetDrivingDynamics(latG, roughness);
                }
            }
        }

        private void SampleVehicleRoadSurface()
        {
            if (axleInfos != null)
            {
                for (int i = 0; i < axleInfos.Count; i++)
                {
                    WheelCollider wc = axleInfos[i].leftWheel != null ? axleInfos[i].leftWheel : axleInfos[i].rightWheel;
                    if (wc != null && wc.GetGroundHit(out WheelHit hit) && hit.collider != null)
                    {
                        CurrentRoadSurface = SurfacePalette.Road(hit.collider);
                        return;
                    }
                }
            }
            CurrentRoadSurface = VehicleRoadSurface.Asphalt;
        }

        private void ApplyPaintDirtinessVisual()
        {
            float gloss = Mathf.Lerp(0.84f, 0.32f, _dirtiness01);
            for (int i = 0; i < _paintBodyRenderers.Count; i++)
            {
                Renderer r = _paintBodyRenderers[i];
                if (r == null) continue;
                Material m = r.material;
                if (m != null && m.HasProperty("_Smoothness"))
                {
                    if (m.HasProperty("_RoadDust")) m.SetFloat("_RoadDust", _dirtiness01);
                    else m.SetFloat("_Smoothness", gloss);
                }
            }
        }

        private void ApplyCachedLightEmission(Renderer r, Color emission, bool enableEmission)
        {
            if (r == null) return;
            if (!_lightOriginalMaterials.TryGetValue(r, out Material[] origMats) || origMats == null)
            {
                origMats = r.sharedMaterials;
                _lightOriginalMaterials[r] = origMats;
            }
            if (origMats == null || origMats.Length == 0) return;
            if (r.HasPropertyBlock()) r.SetPropertyBlock(null);

            if (origMats.Length == 1)
            {
                if (origMats[0] != null)
                {
                    r.sharedMaterial = RuntimeMaterialCache.GetEmissiveVariant(
                        origMats[0],
                        enableEmission ? emission : Color.black,
                        enableEmissionKeyword: enableEmission);
                }
                return;
            }

            Material[] swapped = new Material[origMats.Length];
            for (int m = 0; m < origMats.Length; m++)
            {
                swapped[m] = origMats[m] != null
                    ? RuntimeMaterialCache.GetEmissiveVariant(origMats[m], enableEmission ? emission : Color.black, enableEmissionKeyword: enableEmission)
                    : null;
            }
            r.sharedMaterials = swapped;
        }

        private void UpdateLightVisuals()
        {
            if (!_lightsCached) CacheVisualReferences();

            if (_alarmTimer > 0f)
            {
                return;
            }

            UpdateHeadlightState();

            if (IsBraking != _lastBrakingVisual)
            {
                _lastBrakingVisual = IsBraking;
                float mult = IsBraking ? 4f : 1f;
                for (int i = 0; i < _taillightRenderers.Count; i++)
                {
                    Color em = _taillightBaseEmissions[i] * mult;
                    ApplyCachedLightEmission(_taillightRenderers[i], em, enableEmission: em != Color.black);
                }
            }

            if (IsReversing != _lastReversingVisual)
            {
                _lastReversingVisual = IsReversing;
                Color revColor = IsReversing ? new Color(1.0f, 0.98f, 0.92f) * 3.5f : Color.black;
                for (int i = 0; i < _reverseRenderers.Count; i++)
                {
                    ApplyCachedLightEmission(_reverseRenderers[i], revColor, IsReversing);
                }
            }

            UpdateTurnAndHazardFlashers();
        }

        private void UpdateTurnAndHazardFlashers()
        {
            // Auto-cancel manual left/right signal once driver completes turn & straightens steering wheel
            if ((_manualSignalState == -1 || _manualSignalState == 1) && _isPlayerDriving)
            {
                float steerSign = _manualSignalState;
                if (_currentSteerAngle * steerSign > 13f) _signalTurnEngaged = true;
                else if (_signalTurnEngaged && Mathf.Abs(_currentSteerAngle) < 4.5f)
                {
                    _manualSignalState = 0;
                    _signalTurnEngaged = false;
                    RestoreLightsAfterBlinker();
                }
            }

            int activeSignal = IsAutoEmergencyHazards() ? 2 : _manualSignalState;
            if (activeSignal == 0)
            {
                if (_blinkerWasActive)
                {
                    _blinkerWasActive = false;
                    _blinkerPhaseOn = false;
                    RestoreLightsAfterBlinker();
                }
                return;
            }

            _blinkerWasActive = true;
            _blinkerTimer -= Time.deltaTime;
            if (_blinkerTimer <= 0f)
            {
                _blinkerTimer = 0.42f;
                _blinkerPhaseOn = !_blinkerPhaseOn;
                if (_isPlayerDriving)
                {
                    IslandLivingSoundscape.PlayBlinkerClick(_blinkerPhaseOn);
                }

                Color amberCol = _blinkerPhaseOn ? new Color(1.0f, 0.58f, 0.04f) * 4.4f : Color.black;
                if (activeSignal == -1 || activeSignal == 2)
                {
                    ApplySignalGroup(_leftSignalRenderers, _blinkerPhaseOn, amberCol);
                }
                if (activeSignal == 1 || activeSignal == 2)
                {
                    ApplySignalGroup(_rightSignalRenderers, _blinkerPhaseOn, amberCol);
                }
            }
        }

        private void ApplySignalGroup(List<Renderer> group, bool on, Color amberEmission)
        {
            if (group == null || group.Count == 0) return;
            for (int i = 0; i < group.Count; i++)
            {
                Renderer r = group[i];
                if (r == null) continue;
                if (on)
                {
                    ApplyCachedLightEmission(r, amberEmission, enableEmission: true);
                }
                else
                {
                    bool isHead = _headlightRenderers.Contains(r);
                    int tailIdx = _taillightRenderers.IndexOf(r);
                    if (isHead)
                    {
                        Color em = _lastHeadlightOnVisual ? new Color(1.0f, 0.92f, 0.70f) * 4.5f : Color.black;
                        ApplyCachedLightEmission(r, em, _lastHeadlightOnVisual);
                    }
                    else if (tailIdx >= 0 && tailIdx < _taillightBaseEmissions.Count)
                    {
                        Color em = _taillightBaseEmissions[tailIdx] * (IsBraking ? 4f : 1f);
                        ApplyCachedLightEmission(r, em, enableEmission: em != Color.black);
                    }
                    else
                    {
                        ApplyCachedLightEmission(r, Color.black, enableEmission: false);
                    }
                }
            }
        }

        private void ApplyAntiRoll(WheelCollider leftWheel, WheelCollider rightWheel, float strength = 1f)
        {
            float travelL = 1f;
            float travelR = 1f;

            bool groundedL = leftWheel.GetGroundHit(out WheelHit hitL);
            if (groundedL)
            {
                travelL = (-leftWheel.transform.InverseTransformPoint(hitL.point).y - leftWheel.radius) /
                          Mathf.Max(0.01f, leftWheel.suspensionDistance);
            }

            bool groundedR = rightWheel.GetGroundHit(out WheelHit hitR);
            if (groundedR)
            {
                travelR = (-rightWheel.transform.InverseTransformPoint(hitR.point).y - rightWheel.radius) /
                          Mathf.Max(0.01f, rightWheel.suspensionDistance);
            }

            float antiRoll = (travelL - travelR) * antiRollForce * strength;
            if (groundedL)
            {
                _rb.AddForceAtPosition(leftWheel.transform.up * -antiRoll, leftWheel.transform.position);
            }
            if (groundedR)
            {
                _rb.AddForceAtPosition(rightWheel.transform.up * antiRoll, rightWheel.transform.position);
            }
        }

        /// <summary>
        /// Wheel meshes follow the WheelColliders every rendered frame. The body Rigidbody is interpolated, so
        /// sampling GetWorldPose here (instead of in FixedUpdate) keeps tyres glued to the interpolated chassis
        /// and removes the per-physics-step wheel jitter/stutter visible at speed and at high frame rates.
        /// </summary>
        private void SyncWheelVisuals()
        {
            if (axleInfos == null) return;
            if (_rb != null && _rb.IsSleeping() && _wheelVisualsSynced) return;
            for (int i = 0; i < axleInfos.Count; i++)
            {
                AxleInfo axle = axleInfos[i];
                if (axle.leftWheel != null) ApplyLocalPositionToVisuals(axle.leftWheel, axle.leftWheelVisual);
                if (axle.rightWheel != null) ApplyLocalPositionToVisuals(axle.rightWheel, axle.rightWheelVisual);
                if (_rig)
                {
                    _rig.SyncBrake(i * 2, axle.leftWheel, axle.leftWheelVisual);
                    _rig.SyncBrake(i * 2 + 1, axle.rightWheel, axle.rightWheelVisual);
                }
            }
            _wheelVisualsSynced = true;
        }

        private static void ApplyLocalPositionToVisuals(WheelCollider collider, Transform visualWheel)
        {
            if (visualWheel == null)
            {
                return;
            }

            collider.GetWorldPose(out Vector3 position, out Quaternion rotation);
            visualWheel.position = position;
            visualWheel.rotation = rotation;
        }
    }
}
