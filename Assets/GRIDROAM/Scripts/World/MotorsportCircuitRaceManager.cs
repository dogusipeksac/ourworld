using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Full Closed-Circuit Motorsport Simulation for BOTH:
    ///   - Kuzeyyaka GT Araba Yarış Pisti  (4 Cars on Grid: Player + 3 Racing-Line AI GT Bots)
    ///   - Kuzeyyaka MotoGP Motor Pisti    (4 Superbikes on Grid: Player + 3 Leaning 3D AI MotoGP Riders)
    /// Includes 3 League Tiers, 5-Red-Light F1/MotoGP Gantry Countdown + Perfect Launch Boost,
    /// signed lap progress that shortcuts and reversing cannot fool, rivals that brake for bends, follow, overtake with room
    /// (CircuitRaceMath), live standings with gaps, Slipstream ("Rüzgâr Tüneli") & Nitro/Aero-Tuck Boost, Off-Track Gravel Drag, 1-Tap Track Reset,
    /// and Post-Race Podium Standings with persistent Best Lap & Career Win records.
    /// </summary>
    public sealed class MotorsportCircuitRaceManager : MonoBehaviour
    {
        public static MotorsportCircuitRaceManager Instance { get; private set; }

        private enum RacePhase
        {
            Idle = 0,
            Countdown = 1,
            Racing = 2,
            Podium = 3
        }

        private sealed class AiBotRacer
        {
            public string Name;
            public Color LiveryColor;
            public GameObject Root;
            public Transform LeaningVisual;
            public Transform FrontFork;
            public ProceduralHumanoid RiderHumanoid;
            public readonly List<Transform> Wheels = new List<Transform>(4);
            public readonly List<Quaternion> WheelRest = new List<Quaternion>(4);
            public Rigidbody Body;
            public float[] SpeedProfile;
            public bool Braking;
            public Vector3 Position;
            public float RideHeight; // root height at which the tyres touch the asphalt
            public Quaternion Rotation;
            public float TurnRate;
            public Renderer BrakeLampRenderer;
            public AudioSource EngineAudio;

            public float TotalDistance;
            public float CurrentSpeedMs;
            public float BaseMaxSpeedMs;
            public float PreferredLaneOffset;
            public float CurrentLaneOffset;
            public float WheelAngleDeg;
            public float CurrentLeanDeg;
            public float Aggression;
            public float SideBumpCooldown;
            public int CompletedLaps;
            public bool Finished;
            public float FinishTimeSeconds;
        }

        private struct StandingEntry
        {
            public string Name;
            public bool IsPlayer;
            public float ProgressScore;
            public bool Finished;
            public float TimeSeconds;
        }

        private readonly List<AiBotRacer> _bots = new List<AiBotRacer>(3);
        private readonly StandingEntry[] _standings = new StandingEntry[4];
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>(32);

        private RacePhase _phase = RacePhase.Idle;
        private MotorsportDiscipline _discipline;
        private MotorsportTrackSpline _activeSpline;
        private int _leagueTier; // 0 = Amateur, 1 = Pro, 2 = Championship
        private int _targetLaps = 3;

        // Countdown & Launch state
        private float _countdownElapsed;
        private int _lastLitRedLights = -1;
        private float _goBannerTimer;

        // Player race telemetry
        private int _playerLap; // 0-based completed laps
        private CircuitProgress _progress;
        private float _playerLateral;
        private float _playerSpeedMs;
        private float _slipstreamTime;
        private float _awayTimer;
        private float _raceGrip = 1f;
        private float[] _racingLine;
        private bool _throttleBeforeStart;
        private bool _launchPending;
        private int _shownRank;
        private float _rankMessageCooldown;
        private SedanVehicleController _raceCar;
        private float _raceElapsed;
        private float _currentLapStartTime;
        private float _bestLapThisRace = float.MaxValue;
        private float _lastLapSeconds;
        private float _nitroCharge = 0.45f; // 0..1
        private float _nitroBurnTimer;
        private bool _isSlipstreaming;
        private bool _isOffTrack;
        private float _hudRefreshTimer;
        private Rigidbody _playerCarRb;

        // Materials for AI brake lights
        private Material _brakeOffMat;
        private Material _brakeOnMat;

        // UI Elements
        private GameObject _canvasGo;
        private GameObject _menuModal;
        private Text _menuTitleText;
        private Text _menuRecordText;
        private Text _proKitTitleText;
        private Text _proKitSubText;
        private Button _proKitBuyBtn;
        private Image _proKitBuyBg;
        private Text _proKitBuyLabel;
        private readonly Text[] _tierCardTitles = new Text[3];
        private readonly Text[] _tierCardSubs = new Text[3];

        private GameObject _hudRoot;
        private Text _hudPosText;
        private Text _hudLapText;
        private Text _hudTimeText;
        private Text _hudCenterBanner;
        private Text _hudCountText;
        private readonly Text[] _rowTexts = new Text[4];
        private readonly Image[] _rowBacks = new Image[4];
        private readonly Text[] _startButtonLabels = new Text[3];
        private Text _switchLabel, _resetLabel, _quitLabel, _rematchLabel, _paddockLabel;
        private Image _nitroFillImg;
        private Text _nitroBtnLabel;
        private Button _nitroBtn;

        private GameObject _podiumModal;
        private Text _podiumTitleText;
        private Text _podiumRowsText;
        private Text _podiumRewardText;

        public bool IsRaceActive => _phase == RacePhase.Countdown || _phase == RacePhase.Racing;
        public MotorsportDiscipline ActiveDiscipline => _discipline;
        public int CurrentPlayerRank { get; private set; } = 1;
        public int TargetLaps => _targetLaps;
        public int CompletedPlayerLaps => _playerLap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static MotorsportCircuitRaceManager EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("OurWorld_MotorsportCircuitRaceManager");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<MotorsportCircuitRaceManager>();
            }
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitSharedMaterials();
        }

        private void OnDestroy()
        {
            ClearBots();
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Destroy(_owned[i]);
            }
            _owned.Clear();
            if (Instance == this) Instance = null;
        }

        private void InitSharedMaterials()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _brakeOffMat = new Material(sh) { color = new Color(0.28f, 0.04f, 0.05f) };
            if (_brakeOffMat.HasProperty("_BaseColor")) _brakeOffMat.SetColor("_BaseColor", _brakeOffMat.color);
            _owned.Add(_brakeOffMat);

            _brakeOnMat = new Material(sh) { color = new Color(1.0f, 0.12f, 0.12f) };
            if (_brakeOnMat.HasProperty("_BaseColor")) _brakeOnMat.SetColor("_BaseColor", _brakeOnMat.color);
            if (_brakeOnMat.HasProperty("_EmissionColor"))
            {
                _brakeOnMat.EnableKeyword("_EMISSION");
                _brakeOnMat.SetColor("_EmissionColor", new Color(2.4f, 0.18f, 0.14f));
            }
            _owned.Add(_brakeOnMat);
        }

        // =====================================================================
        // PUBLIC ENTRY POINTS
        // =====================================================================
        public void OpenTrackMenu(MotorsportDiscipline discipline)
        {
            if (MainMenuController.IsMenuActive) return;
            if (IsRaceActive) return;

            EnsureUiBuilt();
            RefreshButtonLabels();
            _discipline = discipline;
            RefreshMenuTexts();
            _menuModal.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
        }

        public void CloseTrackMenu()
        {
            if (_menuModal != null) _menuModal.SetActive(false);
            if (_phase == RacePhase.Idle)
            {
                PlayerModeController.Instance?.SetModalLock(this, false);
            }
            GameFeelAudio.PlayUiClick();
        }

        public static bool HasTrackProPack(MotorsportDiscipline discipline) =>
            discipline == MotorsportDiscipline.CarGtCircuit
                ? OurWorldIapManager.HasSimCarRaceNitro
                : OurWorldIapManager.HasSimMotoRaceGp;

        public static string TrackProProductId(MotorsportDiscipline discipline) =>
            discipline == MotorsportDiscipline.CarGtCircuit
                ? OurWorldIapCatalog.SimCarRaceNitroId
                : OurWorldIapCatalog.SimMotoRaceGpId;

        public static int GetEffectiveEntryFee(MotorsportDiscipline discipline, int tier) =>
            HasTrackProPack(discipline) ? 0 : GetEntryFee(tier);

        public static int GetEffectiveFirstPlacePrize(MotorsportDiscipline discipline, int tier) =>
            HasTrackProPack(discipline) ? Mathf.RoundToInt(GetFirstPlacePrize(tier) * 1.50f) : GetFirstPlacePrize(tier);

        public bool StartRace(MotorsportDiscipline discipline, int leagueTier)
        {
            KuzeyyakaMotorsportCircuitsBuilder builder = KuzeyyakaMotorsportCircuitsBuilder.Instance;
            PlayerModeController mode = PlayerModeController.Instance;
            if (builder == null || mode == null) return false;

            MotorsportTrackSpline spline = discipline == MotorsportDiscipline.CarGtCircuit
                ? builder.CarSpline
                : builder.MotoSpline;
            if (spline == null) return false;

            leagueTier = Mathf.Clamp(leagueTier, 0, 2);
            if (discipline == MotorsportDiscipline.CarGtCircuit && !OurWorld.Automotive.RaceRules.Check("circuit_" + leagueTier)) return false;
            // Everything that can fail comes before the entry fee is taken.
            SedanVehicleController sedan = mode.CurrentVehicle != null ? mode.CurrentVehicle : mode.PlayerSedan;
            BicycleController raceBike = (mode.CurrentMode == ControlMode.Cycling && mode.CurrentBicycle != null && mode.CurrentBicycle.IsMotorcycle)
                ? mode.CurrentBicycle
                : builder.TrackRaceMotorcycle;
            if (discipline == MotorsportDiscipline.CarGtCircuit ? sedan == null : raceBike == null) return false;
            int entryFee = GetEffectiveEntryFee(discipline, leagueTier);
            if (entryFee > 0 && SaveManager.Instance != null && !SaveManager.Instance.TrySpend(entryFee))
            {
                bool en = LocalizationService.IsEnglish;
                mode.RaiseStatusMessage(en
                    ? $"Need {entryFee} ₺ entry fee for this league!"
                    : $"Bu klasman için {entryFee} ₺ katılım ücreti gerekiyor!");
                return false;
            }

            EnsureUiBuilt();
            RefreshButtonLabels();
            if (_menuModal != null) _menuModal.SetActive(false);
            if (_podiumModal != null) _podiumModal.SetActive(false);
            mode.SetModalLock(this, false);

            // Clear any wanted stars so police never interrupt closed-circuit motorsport!
            PoliceWantedSystem.Instance?.ClearWantedQuietly();

            _discipline = discipline;
            _activeSpline = spline;
            _leagueTier = leagueTier;
            _targetLaps = leagueTier == 2 ? 4 : 3;
            _playerLap = 0;
            _progress = new CircuitProgress(spline.TotalLength, 6.2f + 3 * 4.8f);
            _playerLateral = 0f;
            _playerSpeedMs = 0f;
            _slipstreamTime = 0f;
            _awayTimer = 0f;
            _throttleBeforeStart = false;
            _launchPending = false;
            _rankMessageCooldown = 4f;
            _racingLine = CircuitRaceMath.RacingLine(spline.Tangents, spline.TotalLength, spline.HalfWidth * 0.5f);
            _raceElapsed = 0f;
            _currentLapStartTime = 0f;
            _bestLapThisRace = float.MaxValue;
            _lastLapSeconds = 0f;
            _nitroCharge = HasTrackProPack(discipline) ? 1.00f : 0.50f;
            _nitroBurnTimer = 0f;
            _isSlipstreaming = false;
            _isOffTrack = false;
            _countdownElapsed = 0f;
            _lastLitRedLights = -1;
            _goBannerTimer = 0f;
            CurrentPlayerRank = _shownRank = 4;

            // Stage 3 AI Bot Racers on Grid Slots P1, P2, P3
            SpawnBotsOnGrid(discipline, spline, leagueTier);

            // Stage Player on Grid Slot P4 (car or superbike automatically ready!)
            spline.GetStartingGridSlot(3, out Vector3 p4Pos, out Quaternion p4Rot);

            if (discipline == MotorsportDiscipline.CarGtCircuit)
            {
                if (SaveManager.Instance != null && !SaveManager.Instance.Data.hasVehicleKeys)
                {
                    SaveManager.Instance.SetVehicleKeysUnlocked(true);
                }
                sedan.CachedDamageSystem?.RepairFull();
                sedan.RepairVehicleCareVisuals();
                if (sedan.Fuel < 0.75f) sedan.SetFuel(1.0f);
                sedan.TeleportAndReset(p4Pos + Vector3.up * 0.16f, p4Rot);
                if (!mode.IsDriving || mode.CurrentVehicle != sedan)
                {
                    mode.ForceVehicleMode(snapCamera: true);
                }
                sedan.SetInputLocked(true);
                _playerCarRb = sedan.GetComponent<Rigidbody>();
                _raceCar = sedan;
            }
            else
            {
                float superbikeCap = leagueTier == 2 ? 128f : (leagueTier == 1 ? 116f : 106f);
                raceBike.SetTrackSuperbikeMode(true, superbikeCap);
                raceBike.HoldStartGridLock = true;
                mode.ForceMountBicycle(raceBike, p4Pos, p4Rot);
                _playerCarRb = null;
                _raceCar = null;
            }

            _phase = RacePhase.Countdown;
            builder.SetStartingGantryLights(discipline, 0, allGreen: false);
            _hudRoot.SetActive(true);
            _hudCenterBanner.text = string.Empty;
            ComputeLiveStandings();
            UpdateHudImmediate();
            return true;
        }

        public void AbortRaceAndReturnToPaddock(bool showToast = true)
        {
            KuzeyyakaMotorsportCircuitsBuilder builder = KuzeyyakaMotorsportCircuitsBuilder.Instance;
            if (builder != null)
            {
                builder.SetStartingGantryLights(_discipline, 0, allGreen: false);
            }

            _phase = RacePhase.Idle;
            if (_hudRoot != null) _hudRoot.SetActive(false);
            if (_podiumModal != null) _podiumModal.SetActive(false);
            // Unlock modal BEFORE dismounting so ForceDismountBicycleImmediate enables foot movement cleanly!
            PlayerModeController.Instance?.SetModalLock(this, false);

            ReleasePlayerLocksAndResetPaddock(returnToPaddockFoot: !PlayerIsAway());
            ClearBots();

            if (showToast)
            {
                bool en = LocalizationService.IsEnglish;
                PlayerModeController.Instance?.RaiseStatusMessage(en ? "Exited circuit race." : "Pist yarışından çıkıldı.");
            }
        }

        // =====================================================================
        // UPDATE LOOP: COUNTDOWN -> LIVE WHEEL-TO-WHEEL RACING -> PODIUM
        // =====================================================================
        private void Update()
        {
            if (MainMenuController.IsMenuActive)
            {
                if (_hudRoot != null && _hudRoot.activeSelf) _hudRoot.SetActive(false);
                return;
            }
            if (IsRaceActive && _hudRoot != null && !_hudRoot.activeSelf) _hudRoot.SetActive(true); // back from the main menu

            if (_phase == RacePhase.Idle || _phase == RacePhase.Podium)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    if (_menuModal != null && _menuModal.activeSelf) CloseTrackMenu();
                    else if (_podiumModal != null && _podiumModal.activeSelf) ClosePodiumToPaddock();
                }
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_phase == RacePhase.Countdown)
            {
                UpdateCountdown(dt);
                return;
            }

            if (_phase == RacePhase.Racing)
            {
                UpdateActiveRace(dt);
            }
        }

        /// <summary>The player left the circuit for good (fast travel, mission): then nobody is pulled back to the paddock.</summary>
        private bool PlayerIsAway()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || _activeSpline == null) return false;
            Vector3 d = mode.ActiveWorldPosition - _activeSpline.Center;
            d.y = 0f;
            return d.magnitude > _activeSpline.TotalLength * 0.5f + 60f;
        }

        /// <summary>A race needs its driver: out of the car for a while, or far away, ends it.</summary>
        private bool EndIfPlayerLeft(PlayerModeController mode, float dt)
        {
            bool seated = _discipline == MotorsportDiscipline.CarGtCircuit
                ? mode.IsDriving && mode.CurrentVehicle == _raceCar
                : mode.CurrentMode == ControlMode.Cycling;
            _awayTimer = seated ? 0f : _awayTimer + dt;
            float patience = _discipline == MotorsportDiscipline.CarGtCircuit ? 12f : 0f;
            if (!PlayerIsAway() && _awayTimer <= patience) return false;
            AbortRaceAndReturnToPaddock(true);
            return true;
        }

        private void UpdateCountdown(float dt)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || EndIfPlayerLeft(mode, dt)) return;
            _countdownElapsed += dt;
            UpdateBotVisuals(dt);

            // 5 red lights illuminate at 0.55s intervals (0.55, 1.10, 1.65, 2.20, 2.75), LIGHTS OUT at 3.4s!
            int litCount = Mathf.Clamp(Mathf.FloorToInt(_countdownElapsed / 0.55f), 0, 5);
            if (litCount != _lastLitRedLights)
            {
                _lastLitRedLights = litCount;
                KuzeyyakaMotorsportCircuitsBuilder.Instance?.SetStartingGantryLights(_discipline, litCount, allGreen: false);
                if (litCount > 0) GameFeelAudio.PlayUiClick();
            }

            bool en = LocalizationService.IsEnglish;
            float left = StartDelay - _countdownElapsed;
            float beat = left / 0.9f;
            int count = Mathf.CeilToInt(beat);
            _hudCountText.text = count > 3 || count < 1 ? string.Empty : count.ToString();
            _hudCountText.color = new Color(1f, 0.30f, 0.26f, 1f);
            _hudCountText.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1.15f, Mathf.Repeat(beat, 1f));
            _hudCenterBanner.color = OurWorldUiKit.TextPrimary;
            _hudCenterBanner.text = en ? "Hit the throttle the moment the lights go out" : "Işıklar söndüğü anda gaza bas";

            float throttle = InputHub.Instance != null ? InputHub.Instance.DriveThrottle : 0f;
            _throttleBeforeStart = throttle >= 0.25f;
            if (left > 0f) return;

            // LIGHTS OUT AND AWAY WE GO!
            KuzeyyakaMotorsportCircuitsBuilder.Instance?.SetStartingGantryLights(_discipline, 0, allGreen: true);
            GameFeelAudio.PlayMilestoneFanfare();
            if (_discipline == MotorsportDiscipline.CarGtCircuit) mode.CurrentVehicle?.SetInputLocked(false);
            else if (mode.CurrentBicycle != null) mode.CurrentBicycle.HoldStartGridLock = false;

            _hudCountText.color = new Color(0.24f, 0.98f, 0.52f, 1f);
            _hudCountText.transform.localScale = Vector3.one;
            _hudCountText.text = en ? "GO!" : "BAŞLA!";
            _hudCenterBanner.text = string.Empty;
            _goBannerTimer = 1.6f;
            _launchPending = true;
            _phase = RacePhase.Racing;
            _raceElapsed = 0f;
            _currentLapStartTime = 0f;
        }

        private const float StartDelay = 3.4f;

        /// <summary>The quicker the throttle follows the lights, the better the car gets away; whoever stood on it before spins the wheels.</summary>
        private void UpdateLaunch(PlayerModeController mode)
        {
            if (!_launchPending) return;
            float throttle = InputHub.Instance != null ? InputHub.Instance.DriveThrottle : 0f;
            if (!_throttleBeforeStart && throttle < 0.25f && _raceElapsed < 1.5f) return;
            _launchPending = false;
            int grade = CircuitRaceMath.LaunchGrade(_throttleBeforeStart, _raceElapsed);
            bool en = LocalizationService.IsEnglish;
            if (grade == 2) Say(en ? "PERFECT START!" : "MÜKEMMEL KALKIŞ!", OurWorldUiKit.AccentGold, 1.8f);
            else if (grade == 1) Say(en ? "Good start" : "İyi kalkış", OurWorldUiKit.AccentTeal, 1.4f);
            else if (grade < 0) Say(en ? "Too early: wheelspin" : "Erken gaz: tekerlekler patinaj yaptı", new Color(1f, 0.72f, 0.22f), 1.8f);
            if (grade <= 0) return;
            float push = grade == 2 ? 8.5f : 4.5f;
            if (_discipline == MotorsportDiscipline.CarGtCircuit)
            {
                if (_playerCarRb != null) _playerCarRb.linearVelocity += mode.CurrentVehicle != null ? mode.CurrentVehicle.transform.forward * push : Vector3.zero;
            }
            else if (mode.CurrentBicycle != null) mode.CurrentBicycle.ApplyRaceSpeedBoost(push * 3f, mode.CurrentBicycle.MaxSpeedKmh);
        }

        private void Say(string text, Color color, float seconds)
        {
            _hudCenterBanner.color = color;
            _hudCenterBanner.text = text;
            _goBannerTimer = seconds;
        }

        private void UpdateActiveRace(float dt)
        {
            _raceElapsed += dt;
            if (_goBannerTimer > 0f) _goBannerTimer -= dt;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || _activeSpline == null)
            {
                AbortRaceAndReturnToPaddock(false);
                return;
            }

            if (EndIfPlayerLeft(mode, dt)) return;
            UpdateLaunch(mode);
            if (_raceElapsed > 1.1f && _hudCountText.text.Length > 0) _hudCountText.text = string.Empty;

            // If player accidentally exited their race car/motorcycle mid-race, keep HUD alive or let them re-seat via Reset
            Vector3 playerPos = mode.ActiveWorldPosition;
            Vector3 playerFwd = mode.IsDriving && mode.CurrentVehicle != null
                ? mode.CurrentVehicle.transform.forward
                : (mode.CurrentMode == ControlMode.Cycling && mode.CurrentBicycle != null
                    ? mode.CurrentBicycle.transform.forward
                    : mode.transform.forward);

            float splineDist = _activeSpline.ProjectClosestDistance(playerPos, out float lateralOffset, out Vector3 trackFwd);
            _playerLateral = lateralOffset;
            _playerSpeedMs = mode.IsDriving && mode.CurrentVehicle != null ? mode.CurrentVehicle.SpeedKmh / 3.6f
                : mode.CurrentMode == ControlMode.Cycling && mode.CurrentBicycle != null ? mode.CurrentBicycle.SpeedKmh / 3.6f : 0f;
            bool raceSeat = mode.IsDriving || mode.CurrentMode == ControlMode.Cycling;

            // Off-track gravel runoff drag if cutting outside rumble kerbs
            _isOffTrack = Mathf.Abs(lateralOffset) > (_activeSpline.HalfWidth + 1.35f);
            if (_discipline == MotorsportDiscipline.MotoGpCircuit && mode.CurrentBicycle != null)
            {
                mode.CurrentBicycle.SetOffTrackDrag(_isOffTrack ? (HasTrackProPack(_discipline) ? 0.84f : 0.64f) : 1f);
            }
            else if (_discipline == MotorsportDiscipline.CarGtCircuit && _isOffTrack && _playerCarRb != null)
            {
                if (_playerCarRb.linearVelocity.sqrMagnitude > 10f * 10f)
                {
                    _playerCarRb.AddForce(-_playerCarRb.linearVelocity * (HasTrackProPack(_discipline) ? 0.75f : 1.65f), ForceMode.Acceleration);
                }
            }

            // Laps: whole track lengths driven forward (shortcuts and reversing over the line do not count)
            _progress.Update(splineDist, raceSeat && Mathf.Abs(lateralOffset) < _activeSpline.HalfWidth + 9f);
            if (_progress.Laps > _playerLap)
            {
                bool first = _playerLap == 0;
                _playerLap = _progress.Laps;
                _lastLapSeconds = _raceElapsed - _currentLapStartTime;
                _currentLapStartTime = _raceElapsed;
                float before = _bestLapThisRace;
                if (_lastLapSeconds < _bestLapThisRace) _bestLapThisRace = _lastLapSeconds;

                GameFeelAudio.PlayCoinChime();
                if (_playerLap >= _targetLaps)
                {
                    CompleteRaceForPlayer();
                    return;
                }

                bool en = LocalizationService.IsEnglish;
                string time = CircuitRaceMath.Clock(_lastLapSeconds);
                if (!first) time += _lastLapSeconds < before ? (en ? "  best lap" : "  en iyi tur") : $"  +{_lastLapSeconds - before:0.00}";
                Say((_playerLap == _targetLaps - 1 ? (en ? "FINAL LAP" : "SON TUR") : (en ? $"LAP {_playerLap + 1}/{_targetLaps}" : $"TUR {_playerLap + 1}/{_targetLaps}")) + $"\n{time}",
                    _playerLap == _targetLaps - 1 ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentTeal, 2.4f);
            }

            UpdateBotVisuals(dt);
            UpdateSlipstream(dt, mode, playerPos, playerFwd);

            // Keyboard Nitro shortcut (LeftShift or N) + Active Nitro Burn Physics
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.nKey.wasPressedThisFrame))
            {
                TriggerNitroBoost();
            }
            if (kb != null && kb.rKey.wasPressedThisFrame)
            {
                ResetPlayerOntoTrack();
            }

            bool proKit = HasTrackProPack(_discipline);
            if (_nitroBurnTimer > 0f)
            {
                _nitroBurnTimer -= dt;
                if (_discipline == MotorsportDiscipline.CarGtCircuit && mode.IsDriving && mode.CurrentVehicle != null && _playerCarRb != null)
                {
                    float maxNitroKmh = proKit ? 158f : 138f;
                    if (mode.CurrentVehicle.SpeedKmh < maxNitroKmh)
                    {
                        _playerCarRb.AddForce(mode.CurrentVehicle.transform.forward * (proKit ? 19.5f : 14.5f), ForceMode.Acceleration);
                    }
                }
                else if (_discipline == MotorsportDiscipline.MotoGpCircuit && mode.CurrentBicycle != null)
                {
                    mode.CurrentBicycle.ApplyRaceSpeedBoost((proKit ? 32f : 24f) * dt, mode.CurrentBicycle.MaxSpeedKmh + (proKit ? 26f : 16f));
                }
            }
            else
            {
                // Passive slow trickle + slipstream / clean cornering charge (2x faster with Pro Track Kit!)
                float passiveRate = _playerSpeedMs < 4f ? 0f : _isSlipstreaming ? 0.24f : (!_isOffTrack ? 0.045f : 0f);
                if (proKit) passiveRate *= 2.0f;
                _nitroCharge = Mathf.Clamp01(_nitroCharge + passiveRate * dt);
            }

            // Wrong-way indicator check
            bool wrongWay = Vector3.Dot(playerFwd, trackFwd) < -0.45f;
            if (_goBannerTimer <= 0f && _hudCenterBanner != null)
            {
                bool en = LocalizationService.IsEnglish;
                if (wrongWay)
                {
                    _hudCenterBanner.color = new Color(1f, 0.28f, 0.28f, 1f);
                    _hudCenterBanner.text = en ? "WRONG WAY!" : "TERS YÖN!";
                }
                else if (_progress.Cut)
                {
                    _hudCenterBanner.color = new Color(1f, 0.28f, 0.28f, 1f);
                    _hudCenterBanner.text = en ? "Shortcut does not count: press Back to track" : "Kestirme sayılmaz: Piste Dön'e bas";
                }
                else if (_isOffTrack)
                {
                    _hudCenterBanner.color = new Color(1f, 0.72f, 0.22f, 1f);
                    _hudCenterBanner.text = en ? "OFF TRACK: gravel slows you down" : "PİST DIŞI: çakıl yavaşlatıyor";
                }
                else if (_isSlipstreaming)
                {
                    _hudCenterBanner.color = OurWorldUiKit.AccentTeal;
                    _hudCenterBanner.text = en ? "Slipstream: nitro is charging" : "Rüzgâr tüneli: nitro doluyor";
                }
                else
                {
                    _hudCenterBanner.text = string.Empty;
                }
            }

            ComputeLiveStandings();
            _rankMessageCooldown -= dt;
            if (_shownRank != CurrentPlayerRank && _rankMessageCooldown <= 0f && _goBannerTimer <= 0.2f)
            {
                bool en = LocalizationService.IsEnglish, up = CurrentPlayerRank < _shownRank;
                _shownRank = CurrentPlayerRank;
                _rankMessageCooldown = 2.5f;
                Say(up ? (en ? $"UP TO P{CurrentPlayerRank}" : $"{CurrentPlayerRank}. SIRAYA ÇIKTIN") : (en ? $"DOWN TO P{CurrentPlayerRank}" : $"{CurrentPlayerRank}. sıraya düştün"),
                    up ? OurWorldUiKit.AccentGold : new Color(1f, 0.72f, 0.22f), 1.3f);
            }

            _hudRefreshTimer -= dt;
            if (_hudRefreshTimer <= 0f)
            {
                _hudRefreshTimer = 0.10f;
                UpdateHudImmediate();
            }
        }

        // =====================================================================
        // SMART AI BOT RACERS (CAR GT & LEANING MOTOGP RIDERS)
        // =====================================================================
        private void SpawnBotsOnGrid(MotorsportDiscipline discipline, MotorsportTrackSpline spline, int tier)
        {
            ClearBots();
            KuzeyyakaMotorsportCircuitsBuilder builder = KuzeyyakaMotorsportCircuitsBuilder.Instance;
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;

            string[] carNames = { "Rüzgâr Berk", "Asfalt Kaan", "Turbo Selin" };
            string[] motoNames = { "Apex Emre", "Viraj Denizhan", "Şimşek Ece" };
            Color[] liveries =
            {
                new Color(0.14f, 0.78f, 0.96f), // Electric Cyan
                new Color(0.98f, 0.68f, 0.12f), // Sunburst Gold
                new Color(0.72f, 0.24f, 0.94f)  // Ultraviolet Racing
            };

            // Tuned competitive speeds per tier so races stay neck-and-neck and thrilling!
            float baseSpeedMs = discipline == MotorsportDiscipline.CarGtCircuit
                ? (tier == 2 ? 24.5f : (tier == 1 ? 21.2f : 18.2f))
                : (tier == 2 ? 27.2f : (tier == 1 ? 23.8f : 20.6f));

            AudioClip sharedMotoClip = (discipline == MotorsportDiscipline.MotoGpCircuit && builder != null)
                ? builder.CreateSuperbikeEngineClip()
                : null;

            for (int i = 0; i < 3; i++)
            {
                spline.GetStartingGridSlot(i, out Vector3 slotPos, out Quaternion slotRot);
                float startDist = spline.TotalLength - (6.2f + i * 4.8f);

                GameObject root = new GameObject($"MotorsportBot_{i}_{discipline}");
                root.transform.SetParent(transform, false);
                root.transform.SetPositionAndRotation(slotPos, slotRot);

                AiBotRacer bot = new AiBotRacer
                {
                    Name = discipline == MotorsportDiscipline.CarGtCircuit ? carNames[i] : motoNames[i],
                    LiveryColor = liveries[i],
                    Root = root,
                    TotalDistance = startDist - spline.TotalLength, // Negative distance behind Start line -> Lap 0 begins at 0m!
                    CurrentSpeedMs = 0f,
                    BaseMaxSpeedMs = baseSpeedMs * (1.03f - i * 0.035f),
                    PreferredLaneOffset = (i - 1) * (spline.HalfWidth * 0.34f),
                    CurrentLaneOffset = ((i % 2 == 0) ? -1f : 1f) * (spline.HalfWidth * 0.36f),
                    Position = slotPos,
                    Rotation = slotRot,
                    Aggression = Mathf.Clamp01(0.62f + tier * 0.14f + (i == 0 ? 0.10f : (i == 1 ? 0.04f : -0.04f)))
                };

                if (discipline == MotorsportDiscipline.CarGtCircuit)
                {
                    BuildCarBotVisual(bot);
                }
                else
                {
                    BuildMotoBotVisual(bot, template, sharedMotoClip);
                }

                float tyre = float.MaxValue;
                foreach (Transform w in bot.Wheels)
                    foreach (Renderer part in w.GetComponentsInChildren<Renderer>()) tyre = Mathf.Min(tyre, part.bounds.min.y);
                bot.RideHeight = tyre < float.MaxValue ? slotPos.y + KuzeyyakaMotorsportCircuitsBuilder.AsphaltTop - tyre : slotPos.y;
                bot.Position.y = bot.RideHeight;
                root.transform.position = bot.Position;

                // Corner grip decides the lap time: the same top speed as before, but real braking zones and quicker bends.
                // These grips give the lap times the leagues had before (car 31/26/23 s, motorcycle 26/23/21 s).
                float grip = discipline == MotorsportDiscipline.CarGtCircuit ? 4.9f + tier * 2.2f : 7.4f + tier * 2.8f;
                bot.SpeedProfile = CircuitRaceMath.SpeedProfile(spline.Curvature, spline.TotalLength, bot.BaseMaxSpeedMs * 1.12f, grip * (1.03f - i * 0.03f), 7.5f);
                bot.Body = root.GetComponent<Rigidbody>();
                bot.Body.interpolation = RigidbodyInterpolation.Interpolate;
                bot.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                _bots.Add(bot);
            }
        }

        private void BuildCarBotVisual(AiBotRacer bot)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material bodyMat = new Material(sh) { color = bot.LiveryColor };
            if (bodyMat.HasProperty("_BaseColor")) bodyMat.SetColor("_BaseColor", bot.LiveryColor);
            if (bodyMat.HasProperty("_Smoothness")) bodyMat.SetFloat("_Smoothness", 0.88f);
            if (bodyMat.HasProperty("_Metallic")) bodyMat.SetFloat("_Metallic", 0.44f);
            _owned.Add(bodyMat);

            GameObject visual = new GameObject("BotCarVisual");
            visual.transform.SetParent(bot.Root.transform, false);
            bot.LeaningVisual = visual.transform;

            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_CustomerCar", visual.transform, Vector3.zero, Quaternion.identity, new Vector3(1.04f, 0.94f, 1.04f), removeColliders: true);
            if (fbx != null)
            {
                KuzeyyakaMotorsportCircuitsBuilder.TintCarBodyRenderers(fbx, bodyMat);
                Transform[] all = fbx.GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < all.Length; t++)
                {
                    string tn = all[t].name;
                    if (tn.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0 && !bot.Wheels.Contains(all[t].parent))
                    {
                        bot.Wheels.Add(all[t]);
                        bot.WheelRest.Add(all[t].localRotation);
                    }
                }
            }

            // Rear glowing brake-light bar so players see bots braking into hairpins!
            GameObject brakeBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            brakeBar.name = "BotBrakeLamp";
            brakeBar.transform.SetParent(visual.transform, false);
            brakeBar.transform.localPosition = new Vector3(0f, 0.72f, -2.06f);
            brakeBar.transform.localScale = new Vector3(1.24f, 0.10f, 0.08f);
            Collider c = brakeBar.GetComponent<Collider>();
            if (c != null) Destroy(c);
            bot.BrakeLampRenderer = brakeBar.GetComponent<Renderer>();
            bot.BrakeLampRenderer.sharedMaterial = _brakeOffMat;
            bot.BrakeLampRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // Physical bumper collider so wheel-to-wheel rubbing feels tangible
            BoxCollider bc = bot.Root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.68f, 0f);
            bc.size = new Vector3(1.78f, 1.15f, 4.10f);
            Rigidbody rb = bot.Root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
        }

        private void BuildMotoBotVisual(AiBotRacer bot, ProceduralHumanoid template, AudioClip engineClip)
        {
            GameObject leanRoot = new GameObject("BotMotoLeaningFrame");
            leanRoot.transform.SetParent(bot.Root.transform, false);
            bot.LeaningVisual = leanRoot.transform;

            GameObject motoFbx = OurWorldModelLibrary.InstantiateModel("OW_Motorcycle", leanRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (motoFbx != null)
            {
                OurWorldModelLibrary.TintMaterialByKeyword(motoFbx, "BikePaint", bot.LiveryColor);
                bot.FrontFork = OurWorldModelLibrary.FindPart(motoFbx.transform, "Fork");
                Transform fw = OurWorldModelLibrary.FindPart(motoFbx.transform, "Wheel_Front");
                Transform rw = OurWorldModelLibrary.FindPart(motoFbx.transform, "Wheel_Rear");
                if (fw != null && bot.FrontFork != null) fw.SetParent(bot.FrontFork, true); // the front wheel turns with the handlebar
                if (fw != null) { bot.Wheels.Add(fw); bot.WheelRest.Add(fw.localRotation); }
                if (rw != null) { bot.Wheels.Add(rw); bot.WheelRest.Add(rw.localRotation); }
            }

            BoxCollider bc = bot.Root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.72f, 0f);
            bc.size = new Vector3(0.62f, 1.3f, 2.0f);
            bot.Root.AddComponent<Rigidbody>().isKinematic = true;

            // Seated 3D Mixamo MotoGP Rider using exact SetMotorcyclePose (hands on handlebars, feet on pegs!)
            if (template != null)
            {
                GameObject riderHost = new GameObject("MotoGpRider");
                riderHost.transform.SetParent(leanRoot.transform, false);
                riderHost.transform.localPosition = Vector3.zero;
                riderHost.transform.localRotation = Quaternion.identity;

                ProceduralHumanoid rider = RealisticCharacterFactory.BuildCharacter(
                    riderHost.transform,
                    CharacterArchetype.SportyYouth,
                    template,
                    bot.LiveryColor,
                    new Color(0.10f, 0.12f, 0.16f),
                    RealisticCharacterFactory.DiverseHairPalette[(_bots.Count * 2) % RealisticCharacterFactory.DiverseHairPalette.Length],
                    RealisticCharacterFactory.DiverseSkinPalette[_bots.Count % RealisticCharacterFactory.DiverseSkinPalette.Length],
                    height: 1.76f,
                    leatherCoat: true);
                if (rider != null)
                {
                    rider.transform.localPosition = Vector3.zero;
                    rider.transform.localRotation = Quaternion.identity;
                    Collider[] cols = rider.GetComponentsInChildren<Collider>(true);
                    for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
                    bot.RiderHumanoid = rider;
                    ApplyBotMotorcycleRiderPose(bot, steerNorm: 0f, accelLean: 0f, speedMs: 0f);
                }
            }

            if (engineClip != null)
            {
                AudioSource src = bot.Root.AddComponent<AudioSource>();
                src.clip = engineClip;
                src.loop = true;
                src.spatialBlend = 0.88f;
                src.minDistance = 2.0f;
                src.maxDistance = 28f;
                src.volume = 0.18f;
                src.Play();
                bot.EngineAudio = src;
            }
        }

        private void FixedUpdate()
        {
            if (_phase != RacePhase.Racing || _activeSpline == null || MainMenuController.IsMenuActive) return;
            float wet = NeighborhoodWeatherSystem.Instance != null ? NeighborhoodWeatherSystem.Instance.Wetness01 : 0f;
            _raceGrip = 1f - 0.07f * wet;
            for (int i = 0; i < _bots.Count; i++) DriveBot(i, Time.fixedDeltaTime);
        }

        /// <summary>One step of a rival: racing line, brakes before bends, a gap to whoever is in front, and overtaking where there is room.</summary>
        private void DriveBot(int index, float dt)
        {
            AiBotRacer bot = _bots[index];
            if (bot == null || bot.Root == null) return;
            bool cars = _discipline == MotorsportDiscipline.CarGtCircuit;
            float length = _activeSpline.TotalLength;
            float bodyLength = cars ? 4.6f : 2.3f, bodyWidth = cars ? 2.05f : 0.95f;
            float maxLane = Mathf.Max(1.8f, _activeSpline.HalfWidth - (cars ? 1.30f : 0.8f));

            // Subtle competitive rubber-banding so races stay exciting without unfair teleporting
            float gapToPlayer = bot.TotalDistance - _progress.Total;
            float pace = gapToPlayer > 55f ? 0.92f : gapToPlayer < -48f ? 1.07f : 1f;
            float target = CircuitRaceMath.Sample(bot.SpeedProfile, length, bot.TotalDistance + bot.CurrentSpeedMs * 0.12f) * _raceGrip * pace;
            if (bot.Finished) target = Mathf.Min(target, bot.BaseMaxSpeedMs * 0.6f);

            float line = CircuitRaceMath.Sample(_racingLine, length, bot.TotalDistance + 7f);
            float desired = Mathf.Clamp(line + bot.PreferredLaneOffset * 0.45f, -maxLane, maxLane);

            // Everyone else on the track, the player last
            float nearestAhead = float.MaxValue, aheadLane = 0f, aheadSpeed = 0f, yieldTo = float.MaxValue;
            for (int k = 0; k <= _bots.Count; k++)
            {
                if (k == index) continue;
                float along, lane, speed;
                bool isPlayer = k == _bots.Count;
                if (isPlayer)
                {
                    if (Mathf.Abs(_playerLateral) > _activeSpline.HalfWidth + 2.5f) continue;
                    along = _playerTrackDistance - bot.TotalDistance;
                    lane = _playerLateral;
                    speed = _playerSpeedMs;
                }
                else
                {
                    along = _bots[k].TotalDistance - bot.TotalDistance;
                    lane = _bots[k].CurrentLaneOffset;
                    speed = _bots[k].CurrentSpeedMs;
                }
                along = Mathf.Repeat(along + length * 0.5f, length) - length * 0.5f;

                if (Mathf.Abs(along) < bodyLength + 0.8f)
                {
                    // side by side: leave each other a car's width
                    float side = bot.CurrentLaneOffset >= lane ? 1f : -1f;
                    float room = lane + side * (bodyWidth + 0.35f);
                    desired = side > 0f ? Mathf.Max(desired, room) : Mathf.Min(desired, room);
                    // too close and half a car behind: lift until there is room
                    if (along > 0f && Mathf.Abs(lane - bot.CurrentLaneOffset) < bodyWidth) yieldTo = Mathf.Min(yieldTo, CircuitRaceMath.FollowSpeed(target, along, speed, bodyLength + 0.9f));
                }
                else if (along > 0f && along < 26f && Mathf.Abs(lane - bot.CurrentLaneOffset) < bodyWidth + 0.15f && along < nearestAhead)
                {
                    nearestAhead = along;
                    aheadLane = lane;
                    aheadSpeed = speed;
                }
                else if (isPlayer && along < 0f && along > -13f && bot.Aggression > 0.7f)
                {
                    // one gentle move to cover the line, never into a car alongside
                    desired = Mathf.Lerp(desired, Mathf.Clamp(lane, -maxLane, maxLane), (bot.Aggression - 0.6f) * 0.9f);
                }
            }

            if (nearestAhead < float.MaxValue)
            {
                if (aheadSpeed < target - 0.4f)
                {
                    // pull out to the side with more room
                    float pass = bodyWidth + 0.6f;
                    float side = aheadLane + pass > maxLane ? -1f : aheadLane - pass < -maxLane ? 1f : bot.CurrentLaneOffset >= aheadLane ? 1f : -1f;
                    desired = aheadLane + side * pass;
                }
                target = CircuitRaceMath.FollowSpeed(target, nearestAhead, aheadSpeed, bodyLength + 0.9f);
            }

            target = Mathf.Min(target, yieldTo);

            bot.Braking = target < bot.CurrentSpeedMs - 0.8f;
            float accel = bot.Braking ? 12f : ((cars ? 4.6f : 7.4f) + _leagueTier * 0.8f) * Mathf.Lerp(1.15f, 0.55f, bot.CurrentSpeedMs / bot.BaseMaxSpeedMs);
            bot.CurrentSpeedMs = Mathf.MoveTowards(bot.CurrentSpeedMs, target, accel * dt);
            bot.TotalDistance += bot.CurrentSpeedMs * dt;
            bot.CompletedLaps = bot.TotalDistance >= 0f ? Mathf.Min(_targetLaps, Mathf.FloorToInt(bot.TotalDistance / length)) : 0;
            if (!bot.Finished && bot.CompletedLaps >= _targetLaps)
            {
                bot.Finished = true;
                bot.FinishTimeSeconds = _raceElapsed;
            }

            if (bot.SideBumpCooldown > 0f) bot.SideBumpCooldown -= dt;

            // nobody slides sideways while standing still
            float lateralSpeed = Mathf.Min(cars ? 3.4f : 4.2f, bot.CurrentSpeedMs * 0.30f);
            float laneBefore = bot.CurrentLaneOffset;
            bot.CurrentLaneOffset = Mathf.MoveTowards(bot.CurrentLaneOffset, Mathf.Clamp(desired, -maxLane, maxLane), lateralSpeed * dt);
            float drift = (bot.CurrentLaneOffset - laneBefore) / Mathf.Max(1e-4f, dt);

            _activeSpline.EvaluateAtDistance(bot.TotalDistance, out Vector3 pos, out Vector3 fwd, out Vector3 right, out _);
            Vector3 heading = fwd * Mathf.Max(4f, bot.CurrentSpeedMs) + right * drift;
            Quaternion before = bot.Rotation;
            bot.Rotation = Quaternion.Slerp(before, Quaternion.LookRotation(heading, Vector3.up), 1f - Mathf.Exp(-9f * dt));
            bot.TurnRate = Mathf.Lerp(bot.TurnRate, Vector3.SignedAngle(before * Vector3.forward, bot.Rotation * Vector3.forward, Vector3.up) / dt, 0.2f);
            bot.Position = pos + right * bot.CurrentLaneOffset;
            bot.Position.y = bot.RideHeight;
            bot.Body.MovePosition(bot.Position);
            bot.Body.MoveRotation(bot.Rotation);

            RubWithPlayer(bot, fwd, right, cars);
        }

        private float _playerTrackDistance => _progress.LastValidDistance;

        /// <summary>Contact costs both a little speed and makes sparks; the bodies themselves keep them apart.</summary>
        private void RubWithPlayer(AiBotRacer bot, Vector3 fwd, Vector3 right, bool cars)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            Vector3 at = mode.ActiveWorldPosition;
            Vector3 rel = at - bot.Position;
            rel.y = 0f;
            float along = Vector3.Dot(rel, fwd), side = Vector3.Dot(rel, right);
            if (Mathf.Abs(along) > (cars ? 4.4f : 2.1f) || Mathf.Abs(side) > (cars ? 2.0f : 0.85f)) return;

            float away = side >= 0f ? 1f : -1f;
            BicycleController bike = mode.CurrentBicycle;
            if (!cars && bike != null) bike.PushAside(right * (away * (0.85f - Mathf.Abs(side)) * 0.25f));
            if (bot.SideBumpCooldown > 0f || Mathf.Max(_playerSpeedMs, bot.CurrentSpeedMs) < 3f) return;
            bot.SideBumpCooldown = 0.7f;
            bot.CurrentSpeedMs *= along < 0f ? 1f : 0.90f; // hit from behind: only the one behind loses speed
            if (along < 0f)
            {
                if (cars && _playerCarRb != null) _playerCarRb.linearVelocity *= 0.94f;
                else if (bike != null) bike.ApplyRaceSpeedBoost(-_playerSpeedMs * 0.25f, bike.MaxSpeedKmh);
            }
            if (cars && _playerCarRb != null && _playerSpeedMs > 5f && Mathf.Abs(along) < 3f)
                _playerCarRb.AddForce(right * (away * 0.7f), ForceMode.VelocityChange);
            Vector3 mid = (at + bot.Position) * 0.5f + Vector3.up * 0.55f;
            GameFeelAudio.SpawnBurst(mid, new Color(1f, 0.78f, 0.25f), count: 8, spread: 0.45f);
            GameFeelAudio.PlayUiClick();
        }

        /// <summary>Wheels, lean, brake lights and riders: once per drawn frame, from the smoothed position of the body.</summary>
        private void UpdateBotVisuals(float dt)
        {
            bool moto = _discipline == MotorsportDiscipline.MotoGpCircuit;
            for (int i = 0; i < _bots.Count; i++)
            {
                AiBotRacer bot = _bots[i];
                if (bot == null || bot.Root == null) continue;
                bot.WheelAngleDeg = Mathf.Repeat(bot.WheelAngleDeg + (bot.CurrentSpeedMs * dt / 0.35f) * Mathf.Rad2Deg, 360f);
                for (int w = 0; w < bot.Wheels.Count; w++)
                    if (bot.Wheels[w] != null) bot.Wheels[w].localRotation = Quaternion.Euler(bot.WheelAngleDeg, 0f, 0f) * bot.WheelRest[w];
                if (bot.BrakeLampRenderer != null) bot.BrakeLampRenderer.sharedMaterial = bot.Braking ? _brakeOnMat : _brakeOffMat;
                if (bot.LeaningVisual == null) continue;

                if (!moto)
                {
                    float roll = Mathf.Clamp(bot.TurnRate * 0.045f, -3.2f, 3.2f);
                    bot.LeaningVisual.localRotation = Quaternion.Slerp(bot.LeaningVisual.localRotation,
                        Quaternion.Euler(bot.Braking ? 1.6f : bot.CurrentSpeedMs > 1f ? -0.6f : 0f, 0f, roll), 1f - Mathf.Exp(-7f * dt));
                    continue;
                }

                // a rider leans as far as speed and bend ask for
                float wanted = Mathf.Clamp(-Mathf.Atan(bot.TurnRate * Mathf.Deg2Rad * bot.CurrentSpeedMs / 9.81f) * Mathf.Rad2Deg * 1.15f, -44f, 44f);
                bot.CurrentLeanDeg = Mathf.Lerp(bot.CurrentLeanDeg, wanted, 1f - Mathf.Exp(-7f * dt));
                bot.LeaningVisual.localRotation = Quaternion.Euler(bot.Braking ? 3.2f : bot.CurrentSpeedMs > 1f ? -1.4f : 0f, 0f, bot.CurrentLeanDeg);
                float steer = Mathf.Clamp(-bot.CurrentLeanDeg / 44f, -1f, 1f);
                if (bot.FrontFork != null) bot.FrontFork.localRotation = Quaternion.Euler(0f, steer * 10f, 0f);
                ApplyBotMotorcycleRiderPose(bot, steer, bot.Braking ? 0.55f : -0.25f, bot.CurrentSpeedMs);
                if (bot.EngineAudio != null)
                    bot.EngineAudio.pitch = Mathf.Lerp(0.85f, 2.20f, Mathf.Clamp01(bot.CurrentSpeedMs / Mathf.Max(1f, bot.BaseMaxSpeedMs)));
            }
        }

        /// <summary>Close behind a rival at speed: less air in the face, a little pull and nitro.</summary>
        private void UpdateSlipstream(float dt, PlayerModeController mode, Vector3 playerPos, Vector3 playerFwd)
        {
            bool inWake = false;
            if (_playerSpeedMs > 8f)
                for (int i = 0; i < _bots.Count && !inWake; i++)
                {
                    AiBotRacer bot = _bots[i];
                    if (bot == null || bot.Root == null || bot.CurrentSpeedMs < 8f) continue;
                    Vector3 ahead = bot.Position - playerPos;
                    ahead.y = 0f;
                    float dist = ahead.magnitude;
                    Vector3 way = bot.Rotation * Vector3.forward;
                    inWake = dist >= 2.4f && dist <= 15.5f && Vector3.Dot(ahead / dist, way) >= 0.9f && Vector3.Dot(playerFwd, way) >= 0.82f;
                }
            _slipstreamTime = Mathf.Clamp(_slipstreamTime + (inWake ? dt : -dt * 2f), 0f, 0.6f);
            _isSlipstreaming = _slipstreamTime > 0.3f;
            if (!_isSlipstreaming) return;
            if (_discipline == MotorsportDiscipline.CarGtCircuit)
            {
                if (_playerCarRb != null) _playerCarRb.AddForce(playerFwd * (1.6f * dt), ForceMode.VelocityChange);
            }
            else if (mode.CurrentBicycle != null && mode.CurrentBicycle.SpeedKmh < mode.CurrentBicycle.MaxSpeedKmh)
                mode.CurrentBicycle.ApplyRaceSpeedBoost(5f * dt, mode.CurrentBicycle.MaxSpeedKmh + 5f);
        }

        private static void ApplyBotMotorcycleRiderPose(AiBotRacer bot, float steerNorm, float accelLean, float speedMs)
        {
            if (bot == null || bot.RiderHumanoid == null || bot.LeaningVisual == null) return;
            Transform vis = bot.LeaningVisual;
            Transform fork = bot.FrontFork != null ? bot.FrontFork : vis;

            float footPeg = Mathf.SmoothStep(0f, 1f, speedMs / 2.2f);
            Vector3 leftStand = bot.Root.transform.TransformPoint(new Vector3(-0.40f, 0.02f, -0.14f));
            Vector3 leftPeg = vis.TransformPoint(new Vector3(-0.235f, 0.355f, -0.12f));
            Vector3 rightPeg = vis.TransformPoint(new Vector3(0.235f, 0.355f, -0.12f));
            Vector3 leftGrip = fork.TransformPoint(new Vector3(-0.35f, 0.695f, -0.345f));
            Vector3 rightGrip = fork.TransformPoint(new Vector3(0.35f, 0.695f, -0.345f));

            bot.RiderHumanoid.SetMotorcyclePose(
                Vector3.Lerp(leftStand, leftPeg, footPeg),
                rightPeg,
                leftGrip,
                rightGrip,
                1f,
                footPeg,
                steerNorm,
                accelLean);
        }

        private void TriggerNitroBoost()
        {
            if (_phase != RacePhase.Racing || _nitroCharge < 0.30f || _nitroBurnTimer > 0.1f) return;
            _nitroBurnTimer = Mathf.Lerp(1.2f, 2.6f, _nitroCharge) * (HasTrackProPack(_discipline) ? 1.35f : 1f);
            _nitroCharge = 0f;
            GameFeelAudio.PlayUiClick();

            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null)
            {
                GameFeelAudio.SpawnBurst(pm.ActiveWorldPosition + Vector3.up * 0.6f, OurWorldUiKit.AccentTeal, count: 14, spread: 0.7f);
            }
        }

        private void ResetPlayerOntoTrack()
        {
            if (_phase != RacePhase.Racing || _activeSpline == null) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            // back where the track was left, in a lane without a rival
            float at = _progress.LastValidDistance;
            _activeSpline.EvaluateAtDistance(at, out Vector3 centerPos, out Vector3 fwd, out Vector3 right, out _);
            float freeLane = 0f, freest = -1f;
            for (int l = -1; l <= 1; l++)
            {
                Vector3 spot = centerPos + right * (l * _activeSpline.HalfWidth * 0.5f);
                float room = 12f - Mathf.Abs(l) * 0.5f;
                for (int i = 0; i < _bots.Count; i++)
                    if (_bots[i]?.Root != null) room = Mathf.Min(room, Vector3.Distance(spot, _bots[i].Position));
                if (room > freest) { freest = room; freeLane = l * _activeSpline.HalfWidth * 0.5f; }
            }
            centerPos += right * freeLane;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

            if (_discipline == MotorsportDiscipline.CarGtCircuit)
            {
                SedanVehicleController car = mode.CurrentVehicle != null ? mode.CurrentVehicle : mode.PlayerSedan;
                if (car != null)
                {
                    car.TeleportAndReset(centerPos + Vector3.up * 0.22f, rot);
                    if (!mode.IsDriving) mode.ForceVehicleMode(snapCamera: true);
                }
            }
            else
            {
                BicycleController bike = mode.CurrentBicycle != null
                    ? mode.CurrentBicycle
                    : KuzeyyakaMotorsportCircuitsBuilder.Instance?.TrackRaceMotorcycle;
                if (bike != null)
                {
                    if (mode.CurrentMode != ControlMode.Cycling) mode.ForceMountBicycle(bike, centerPos + Vector3.up * 0.10f, rot);
                    else bike.TeleportBike(centerPos + Vector3.up * 0.10f, rot, zeroSpeed: true);
                }
            }
            GameFeelAudio.PlayUiClick();
        }

        private void ComputeLiveStandings()
        {
            float playerProgress = _progress.Total;
            _standings[0] = new StandingEntry
            {
                Name = LocalizationService.IsEnglish ? "YOU" : "SEN",
                IsPlayer = true,
                ProgressScore = playerProgress,
                Finished = _playerLap >= _targetLaps,
                TimeSeconds = _raceElapsed
            };

            for (int i = 0; i < 3; i++)
            {
                AiBotRacer b = i < _bots.Count ? _bots[i] : null;
                _standings[i + 1] = new StandingEntry
                {
                    Name = b != null ? b.Name : $"Bot {i + 1}",
                    IsPlayer = false,
                    ProgressScore = b != null ? b.TotalDistance : 0f,
                    Finished = b != null && b.Finished,
                    TimeSeconds = b != null && b.Finished ? b.FinishTimeSeconds : _raceElapsed
                };
            }

            Array.Sort(_standings, (a, b) =>
            {
                if (a.Finished && b.Finished) return a.TimeSeconds.CompareTo(b.TimeSeconds);
                if (a.Finished != b.Finished) return a.Finished ? -1 : 1;
                return b.ProgressScore.CompareTo(a.ProgressScore);
            });

            for (int i = 0; i < _standings.Length; i++)
            {
                if (_standings[i].IsPlayer)
                {
                    CurrentPlayerRank = i + 1;
                    break;
                }
            }
        }

        private void CompleteRaceForPlayer()
        {
            ComputeLiveStandings();
            int rank = CurrentPlayerRank;
            float raceLength = _targetLaps * _activeSpline.TotalLength;
            for (int i = 0; i < _standings.Length; i++)
                if (!_standings[i].Finished) _standings[i].TimeSeconds = CircuitRaceMath.EstimateFinish(_raceElapsed, _standings[i].ProgressScore, raceLength);

            int firstPrize = GetEffectiveFirstPlacePrize(_discipline, _leagueTier);
            int payout = rank == 1 ? firstPrize
                : (rank == 2 ? Mathf.RoundToInt(firstPrize * 0.55f)
                : (rank == 3 ? Mathf.RoundToInt(firstPrize * 0.30f) : (HasTrackProPack(_discipline) ? 60 : 40)));

            bool newBestLap = false;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d != null)
            {
                SaveManager.Instance.AddMoney(payout);
                if (_discipline == MotorsportDiscipline.CarGtCircuit)
                {
                    OurWorld.Automotive.RaceRules.Record("circuit_" + _leagueTier, rank, payout);
                    if (rank == 1) d.gtCarRacesWon++;
                    if (_bestLapThisRace < 999f && (d.bestGtCarLapSeconds <= 0.1f || _bestLapThisRace < d.bestGtCarLapSeconds))
                    {
                        d.bestGtCarLapSeconds = _bestLapThisRace;
                        newBestLap = true;
                    }
                }
                else
                {
                    if (rank == 1) d.motoGpRacesWon++;
                    if (_bestLapThisRace < 999f && (d.bestMotoGpLapSeconds <= 0.1f || _bestLapThisRace < d.bestMotoGpLapSeconds))
                    {
                        d.bestMotoGpLapSeconds = _bestLapThisRace;
                        newBestLap = true;
                    }
                }
                SaveManager.Instance.Save();
            }

            NeighborhoodReputation.AddReputation(rank == 1 ? 65 : 30);
            if (rank == 1) GameFeelAudio.PlayMilestoneFanfare();
            else GameFeelAudio.PlayCoinChime();

            KuzeyyakaMotorsportCircuitsBuilder.Instance?.SetStartingGantryLights(_discipline, 0, allGreen: false);
            ReleasePlayerLocksAndResetPaddock(returnToPaddockFoot: true);
            ClearBots();

            _phase = RacePhase.Podium;
            if (_hudRoot != null) _hudRoot.SetActive(false);
            ShowPodiumModal(rank, payout, newBestLap);
        }

        private void ReleasePlayerLocksAndResetPaddock(bool returnToPaddockFoot)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (mode.CurrentVehicle != null)
            {
                mode.CurrentVehicle.SetInputLocked(false);
            }
            if (mode.CurrentBicycle != null)
            {
                mode.CurrentBicycle.HoldStartGridLock = false;
                mode.CurrentBicycle.SetOffTrackDrag(1f);
                mode.CurrentBicycle.SetTrackSuperbikeMode(false);
            }

            // The circuit is closed by barriers: the car goes back to the paddock, with or without its driver.
            if (_raceCar != null)
            {
                _raceCar.SetInputLocked(false);
                if (!PlayerIsAway() || !mode.IsDriving)
                {
                    Quaternion facing = Quaternion.Euler(0f, 90f, 0f);
                    bool driving = mode.IsDriving && mode.CurrentVehicle == _raceCar;
                    Vector3 spot = SedanVehicleController.FindClearSpot(_raceCar, KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn, facing);
                    _raceCar.TeleportAndReset(spot + Vector3.up * 0.16f, facing);
                    if (!driving && returnToPaddockFoot && mode.CurrentMode == ControlMode.OnFoot)
                        mode.FootController?.TeleportTo(spot + new Vector3(0f, 0.1f, -3f), Quaternion.identity);
                }
                _raceCar = null;
            }

            if (returnToPaddockFoot && _discipline == MotorsportDiscipline.MotoGpCircuit)
            {
                BicycleController trackBike = KuzeyyakaMotorsportCircuitsBuilder.Instance?.TrackRaceMotorcycle;
                if (mode.CurrentMode == ControlMode.Cycling || mode.CurrentBicycle != null)
                {
                    mode.ForceDismountBicycleImmediate(KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn, Quaternion.Euler(0f, 180f, 0f));
                }
                else
                {
                    mode.SetOnFootMode(snapCamera: true);
                }
                if (trackBike != null)
                {
                    trackBike.HoldStartGridLock = false;
                    trackBike.SetOffTrackDrag(1f);
                    trackBike.SetTrackSuperbikeMode(false);
                    trackBike.TeleportBike(KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockBikePark, Quaternion.Euler(0f, 18f, 0f), zeroSpeed: true);
                }
            }
        }

        private void ClearBots()
        {
            for (int i = 0; i < _bots.Count; i++)
            {
                if (_bots[i] != null && _bots[i].Root != null)
                {
                    Destroy(_bots[i].Root);
                }
            }
            _bots.Clear();
        }

        private static int GetEntryFee(int tier) => tier == 0 ? 0 : (tier == 1 ? 60 : 120);
        private static int GetFirstPlacePrize(int tier) => tier == 0 ? 260 : (tier == 1 ? 480 : 850);

        // =====================================================================
        // DARK-GLASS UI: PRE-RACE MENU, LIVE RACE HUD & POST-RACE PODIUM
        // =====================================================================
        private void EnsureUiBuilt()
        {
            if (_canvasGo != null) return;
            OurWorldUiKit.EnsureInitialized();

            _canvasGo = new GameObject("Canvas_MotorsportCircuits", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasGo.transform.SetParent(transform, false);
            Canvas c = _canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 158;
            OurWorldUiKit.ApplyResponsiveScaler(_canvasGo.GetComponent<CanvasScaler>());

            BuildMenuModal(_canvasGo.transform);
            BuildLiveRaceHud(_canvasGo.transform);
            BuildPodiumModal(_canvasGo.transform);
            RefreshButtonLabels();
        }

        /// <summary>The language may change between two races.</summary>
        private void RefreshButtonLabels()
        {
            bool en = LocalizationService.IsEnglish;
            for (int i = 0; i < 3; i++) _startButtonLabels[i].text = en ? "RACE NOW" : "YARIŞA BAŞLA";
            _switchLabel.text = en ? "Go to the other track (car / bike)" : "Diğer Piste Geç (Araba / Motor)";
            _resetLabel.text = en ? "Back to track" : "Piste Dön";
            _quitLabel.text = en ? "Quit race" : "Yarıştan Çık";
            _rematchLabel.text = en ? "Race again" : "Tekrar Yarış";
            _paddockLabel.text = en ? "To the paddock" : "Paddock'a Dön";
        }

        private void BuildMenuModal(Transform parent)
        {
            _menuModal = new GameObject("MotorsportMenuScrim", typeof(RectTransform), typeof(Image));
            _menuModal.transform.SetParent(parent, false);
            RectTransform srt = (RectTransform)_menuModal.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            _menuModal.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(_menuModal.transform);
            GameObject card = new GameObject("MenuCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safe, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(1020f, 718f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform, 26f, -10f, 0.6f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentGold, 130f, 0.16f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(0.98f, 0.78f, 0.24f, 0.45f));

            _menuTitleText = OurWorldUiKit.CreateText("Title", card.transform, string.Empty, 27, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            RectTransform trt = _menuTitleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(30f, -20f);
            trt.sizeDelta = new Vector2(-120f, 44f);

            _menuRecordText = OurWorldUiKit.CreateText("Records", card.transform, string.Empty, 17, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.MiddleLeft);
            RectTransform rrt = _menuRecordText.rectTransform;
            rrt.anchorMin = new Vector2(0f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(0f, 1f);
            rrt.anchoredPosition = new Vector2(30f, -66f);
            rrt.sizeDelta = new Vector2(-120f, 28f);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton("BtnClose", card.transform, OurWorldUiKit.IconClose, 50f, 18f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, CloseTrackMenu);
            RectTransform clrt = (RectTransform)closeBtn.transform;
            clrt.anchorMin = clrt.anchorMax = clrt.pivot = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-22f, -18f);

            for (int i = 0; i < 3; i++)
            {
                int tier = i;
                GameObject row = new GameObject($"TierCard_{i}", typeof(RectTransform), typeof(Image));
                row.transform.SetParent(card.transform, false);
                RectTransform rowRt = (RectTransform)row.transform;
                rowRt.anchorMin = new Vector2(0f, 1f);
                rowRt.anchorMax = new Vector2(1f, 1f);
                rowRt.pivot = new Vector2(0.5f, 1f);
                rowRt.anchoredPosition = new Vector2(0f, -112f - i * 136f);
                rowRt.sizeDelta = new Vector2(-60f, 122f);

                OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg);
                OurWorldUiKit.AddHairlineBorder(row.transform, OurWorldUiKit.SubCardOutlineSprite,
                    i == 2 ? OurWorldUiKit.AccentGold : OurWorldUiKit.BorderSubtle);

                _tierCardTitles[i] = OurWorldUiKit.CreateText("TierTitle", row.transform, string.Empty, 22, FontStyle.Bold,
                    i == 2 ? OurWorldUiKit.AccentGold : OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
                RectTransform ttRt = _tierCardTitles[i].rectTransform;
                ttRt.anchorMin = new Vector2(0f, 0.50f);
                ttRt.anchorMax = new Vector2(1f, 0.94f);
                ttRt.offsetMin = new Vector2(24f, 0f);
                ttRt.offsetMax = new Vector2(-240f, 0f);

                _tierCardSubs[i] = OurWorldUiKit.CreateText("TierSub", row.transform, string.Empty, 16, FontStyle.Normal,
                    OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
                RectTransform tsRt = _tierCardSubs[i].rectTransform;
                tsRt.anchorMin = new Vector2(0f, 0.08f);
                tsRt.anchorMax = new Vector2(1f, 0.52f);
                tsRt.offsetMin = new Vector2(24f, 0f);
                tsRt.offsetMax = new Vector2(-240f, 0f);

                Button startBtn = OurWorldUiKit.CreatePillButton("BtnStartLeague", row.transform,
                    string.Empty, 18,
                    i == 2 ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentTeal,
                    OurWorldUiKit.InkDark, Color.clear, out _startButtonLabels[i], () => StartRace(_discipline, tier));
                RectTransform sbRt = (RectTransform)startBtn.transform;
                sbRt.anchorMin = sbRt.anchorMax = sbRt.pivot = new Vector2(1f, 0.5f);
                sbRt.anchoredPosition = new Vector2(-22f, 0f);
                sbRt.sizeDelta = new Vector2(196f, 58f);
            }

            // Dedicated Special Pro Track Kit IAP banner (Car GT Nitro / MotoGP Pro Kit)
            GameObject proRow = new GameObject("ProKitBanner", typeof(RectTransform), typeof(Image));
            proRow.transform.SetParent(card.transform, false);
            RectTransform proRt = (RectTransform)proRow.transform;
            proRt.anchorMin = new Vector2(0f, 1f);
            proRt.anchorMax = new Vector2(1f, 1f);
            proRt.pivot = new Vector2(0.5f, 1f);
            proRt.anchoredPosition = new Vector2(0f, -522f);
            proRt.sizeDelta = new Vector2(-60f, 108f);
            OurWorldUiKit.ApplyRounded(proRow.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceActive);
            OurWorldUiKit.AddHairlineBorder(proRow.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.AccentGold);

            _proKitTitleText = OurWorldUiKit.CreateText("ProKitTitle", proRow.transform, string.Empty, 20, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            RectTransform ptRt = _proKitTitleText.rectTransform;
            ptRt.anchorMin = new Vector2(0f, 0.54f);
            ptRt.anchorMax = new Vector2(1f, 0.94f);
            ptRt.offsetMin = new Vector2(24f, 0f);
            ptRt.offsetMax = new Vector2(-240f, 0f);

            _proKitSubText = OurWorldUiKit.CreateText("ProKitSub", proRow.transform, string.Empty, 15, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            RectTransform psRt = _proKitSubText.rectTransform;
            psRt.anchorMin = new Vector2(0f, 0.08f);
            psRt.anchorMax = new Vector2(1f, 0.54f);
            psRt.offsetMin = new Vector2(24f, 0f);
            psRt.offsetMax = new Vector2(-240f, 0f);

            _proKitBuyBtn = OurWorldUiKit.CreatePillButton("BtnBuyProKit", proRow.transform,
                string.Empty, 18, OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _proKitBuyLabel, () =>
                {
                    string pid = TrackProProductId(_discipline);
                    OurWorldIapManager mgr = OurWorldIapManager.EnsureInstance();
                    mgr.Buy(pid);
                    if (!string.IsNullOrEmpty(mgr.LastStatusMessage))
                        PlayerModeController.Instance?.RaiseStatusMessage(mgr.LastStatusMessage);
                    RefreshMenuTexts();
                });
            _proKitBuyBg = (Image)_proKitBuyBtn.targetGraphic;
            RectTransform pbRt = (RectTransform)_proKitBuyBtn.transform;
            pbRt.anchorMin = pbRt.anchorMax = pbRt.pivot = new Vector2(1f, 0.5f);
            pbRt.anchoredPosition = new Vector2(-22f, 0f);
            pbRt.sizeDelta = new Vector2(196f, 56f);

            // Quick switch between Car GT Circuit & MotoGP Circuit right from the paddock modal!
            Button switchBtn = OurWorldUiKit.CreatePillButton("BtnSwitchTrack", card.transform,
                string.Empty, 17,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentTeal, out _switchLabel, () =>
                {
                    MotorsportDiscipline other = _discipline == MotorsportDiscipline.CarGtCircuit
                        ? MotorsportDiscipline.MotoGpCircuit
                        : MotorsportDiscipline.CarGtCircuit;
                    CloseTrackMenu();
                    Vector3 dest = other == MotorsportDiscipline.CarGtCircuit
                        ? KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn
                        : KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn;
                    PlayerModeController pm = PlayerModeController.Instance;
                    if (pm != null)
                    {
                        if (pm.CurrentMode == ControlMode.Cycling) pm.ForceDismountBicycleImmediate(dest, Quaternion.identity);
                        else if (pm.IsDriving && pm.CurrentVehicle != null) pm.CurrentVehicle.TeleportAndReset(dest + Vector3.up * 0.2f, Quaternion.identity);
                        else pm.FootController?.TeleportTo(dest, Quaternion.identity);
                    }
                    OpenTrackMenu(other);
                });
            RectTransform swRt = (RectTransform)switchBtn.transform;
            swRt.anchorMin = swRt.anchorMax = swRt.pivot = new Vector2(0.5f, 0f);
            swRt.anchoredPosition = new Vector2(0f, 18f);
            swRt.sizeDelta = new Vector2(360f, 48f);

            _menuModal.SetActive(false);
        }

        private void BuildLiveRaceHud(Transform parent)
        {
            _hudRoot = new GameObject("MotorsportLiveHud", typeof(RectTransform));
            _hudRoot.transform.SetParent(parent, false);
            RectTransform hrt = (RectTransform)_hudRoot.transform;
            hrt.anchorMin = Vector2.zero;
            hrt.anchorMax = Vector2.one;
            hrt.offsetMin = Vector2.zero;
            hrt.offsetMax = Vector2.zero;

            // Top-Center Telemetry Bar (positioned cleanly below the top distance pill, blocking nothing!)
            GameObject topBar = new GameObject("TelemetryCard", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_hudRoot.transform, false);
            RectTransform tbrt = (RectTransform)topBar.transform;
            tbrt.anchorMin = tbrt.anchorMax = new Vector2(0.5f, 1f);
            tbrt.pivot = new Vector2(0.5f, 1f);
            tbrt.anchoredPosition = new Vector2(0f, -72f);
            tbrt.sizeDelta = new Vector2(440f, 88f); // between the mission card and the buttons on the right
            Image tbImg = topBar.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(tbImg, OurWorldUiKit.SubCardSprite, new Color(0.05f, 0.08f, 0.14f, 1f)); // covers the odometer line behind it
            tbImg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(topBar.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.AccentGold);

            _hudPosText = OurWorldUiKit.CreateText("Pos", topBar.transform, "1 / 4", 28, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            _hudPosText.raycastTarget = false;
            RectTransform prt = _hudPosText.rectTransform;
            prt.anchorMin = new Vector2(0f, 0.18f);
            prt.anchorMax = new Vector2(0.28f, 0.95f);
            prt.offsetMin = new Vector2(18f, 0f);
            prt.offsetMax = Vector2.zero;

            _hudLapText = OurWorldUiKit.CreateText("Lap", topBar.transform, "TUR 1/3", 20, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _hudLapText.raycastTarget = false;
            RectTransform lrt = _hudLapText.rectTransform;
            lrt.anchorMin = new Vector2(0.28f, 0.18f);
            lrt.anchorMax = new Vector2(0.62f, 0.95f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;

            _hudTimeText = OurWorldUiKit.CreateText("Times", topBar.transform, "00:00.0", 16, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.MiddleRight);
            _hudTimeText.raycastTarget = false;
            RectTransform tmrt = _hudTimeText.rectTransform;
            tmrt.anchorMin = new Vector2(0.62f, 0.18f);
            tmrt.anchorMax = new Vector2(1f, 0.95f);
            tmrt.offsetMin = Vector2.zero;
            tmrt.offsetMax = new Vector2(-18f, 0f);

            // Nitro / Slipstream bar along bottom edge of Telemetry Card
            GameObject nBg = new GameObject("NitroTrack", typeof(RectTransform), typeof(Image));
            nBg.transform.SetParent(topBar.transform, false);
            RectTransform nbrt = (RectTransform)nBg.transform;
            nbrt.anchorMin = new Vector2(0.04f, 0f);
            nbrt.anchorMax = new Vector2(0.96f, 0f);
            nbrt.pivot = new Vector2(0.5f, 0f);
            nbrt.anchoredPosition = new Vector2(0f, 6f);
            nbrt.sizeDelta = new Vector2(0f, 7f);
            nBg.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);

            GameObject nFill = new GameObject("NitroFill", typeof(RectTransform), typeof(Image));
            nFill.transform.SetParent(nBg.transform, false);
            RectTransform nfrt = (RectTransform)nFill.transform;
            nfrt.anchorMin = Vector2.zero;
            nfrt.anchorMax = Vector2.one;
            nfrt.offsetMin = nfrt.offsetMax = Vector2.zero;
            _nitroFillImg = nFill.GetComponent<Image>();
            _nitroFillImg.color = OurWorldUiKit.AccentTeal;

            // Center Countdown / Slipstream / Lap Banner
            _hudCenterBanner = OurWorldUiKit.CreateText("CenterBanner", _hudRoot.transform, string.Empty, 26, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            _hudCenterBanner.raycastTarget = false;
            RectTransform cbrt = _hudCenterBanner.rectTransform;
            cbrt.anchorMin = cbrt.anchorMax = new Vector2(0.5f, 1f);
            cbrt.pivot = new Vector2(0.5f, 1f);
            cbrt.anchoredPosition = new Vector2(0f, -170f);
            cbrt.sizeDelta = new Vector2(760f, 76f);

            _hudCountText = OurWorldUiKit.CreateText("CountText", _hudRoot.transform, string.Empty, 92, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            _hudCountText.raycastTarget = false;
            RectTransform cnrt = _hudCountText.rectTransform;
            cnrt.anchorMin = cnrt.anchorMax = cnrt.pivot = new Vector2(0.5f, 0.5f);
            cnrt.anchoredPosition = new Vector2(0f, 70f);
            cnrt.sizeDelta = new Vector2(700f, 130f);

            // Standings with gaps, under the quit button
            GameObject board = new GameObject("Standings", typeof(RectTransform));
            board.transform.SetParent(_hudRoot.transform, false);
            RectTransform bdrt = (RectTransform)board.transform;
            bdrt.anchorMin = bdrt.anchorMax = bdrt.pivot = new Vector2(0f, 1f);
            bdrt.anchoredPosition = new Vector2(68f, -356f);
            bdrt.sizeDelta = new Vector2(268f, 128f);
            for (int i = 0; i < 4; i++)
            {
                GameObject row = new GameObject("Row" + i, typeof(RectTransform), typeof(Image));
                row.transform.SetParent(board.transform, false);
                RectTransform rwrt = (RectTransform)row.transform;
                rwrt.anchorMin = new Vector2(0f, 1f);
                rwrt.anchorMax = Vector2.one;
                rwrt.pivot = new Vector2(0.5f, 1f);
                rwrt.anchoredPosition = new Vector2(0f, -i * 32f);
                rwrt.sizeDelta = new Vector2(0f, 30f);
                _rowBacks[i] = row.GetComponent<Image>();
                _rowBacks[i].raycastTarget = false;
                _rowTexts[i] = OurWorldUiKit.CreateText("Text", row.transform, string.Empty, 16, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
                _rowTexts[i].raycastTarget = false;
                RectTransform rtrt = _rowTexts[i].rectTransform;
                rtrt.anchorMin = Vector2.zero;
                rtrt.anchorMax = Vector2.one;
                rtrt.offsetMin = new Vector2(10f, 0f);
                rtrt.offsetMax = new Vector2(-8f, 0f);
            }

            // Non-overlapping Race Action Pills (placed cleanly below top-center telemetry / left-mid, well clear of GAZ/FREN/İn/Steer!)
            _nitroBtn = OurWorldUiKit.CreatePillButton("BtnRaceNitro", _hudRoot.transform,
                "NİTRO", 17, OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _nitroBtnLabel, TriggerNitroBoost);
            RectTransform nbtnRt = (RectTransform)_nitroBtn.transform;
            nbtnRt.anchorMin = nbtnRt.anchorMax = new Vector2(0.5f, 0f);
            nbtnRt.pivot = new Vector2(0.5f, 0f);
            nbtnRt.anchoredPosition = new Vector2(185f, 154f);
            nbtnRt.sizeDelta = new Vector2(152f, 52f);

            Button resetBtn = OurWorldUiKit.CreatePillButton("BtnTrackReset", _hudRoot.transform,
                string.Empty, 15, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _resetLabel, ResetPlayerOntoTrack);
            RectTransform rbtnRt = (RectTransform)resetBtn.transform;
            rbtnRt.anchorMin = rbtnRt.anchorMax = new Vector2(0.5f, 0f);
            rbtnRt.pivot = new Vector2(0.5f, 0f);
            rbtnRt.anchoredPosition = new Vector2(-185f, 154f);
            rbtnRt.sizeDelta = new Vector2(142f, 46f);

            Button quitBtn = OurWorldUiKit.CreatePillButton("BtnQuitRace", _hudRoot.transform,
                string.Empty, 15, new Color(0.52f, 0.14f, 0.18f, 0.92f), OurWorldUiKit.TextPrimary, Color.clear, out _quitLabel, () => AbortRaceAndReturnToPaddock(true));
            RectTransform qbtnRt = (RectTransform)quitBtn.transform;
            qbtnRt.anchorMin = qbtnRt.anchorMax = new Vector2(0f, 1f);
            qbtnRt.pivot = new Vector2(0f, 1f);
            qbtnRt.anchoredPosition = new Vector2(68f, -304f);
            qbtnRt.sizeDelta = new Vector2(158f, 44f);

            _hudRoot.SetActive(false);
        }

        private void BuildPodiumModal(Transform parent)
        {
            _podiumModal = new GameObject("MotorsportPodiumScrim", typeof(RectTransform), typeof(Image));
            _podiumModal.transform.SetParent(parent, false);
            RectTransform srt = (RectTransform)_podiumModal.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = srt.offsetMax = Vector2.zero;
            _podiumModal.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(_podiumModal.transform);
            GameObject card = new GameObject("PodiumCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safe, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(780f, 520f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentGold, 130f, 0.18f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.AccentGold);

            _podiumTitleText = OurWorldUiKit.CreateText("PodiumTitle", card.transform, string.Empty, 30, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            RectTransform ptrt = _podiumTitleText.rectTransform;
            ptrt.anchorMin = new Vector2(0f, 1f);
            ptrt.anchorMax = new Vector2(1f, 1f);
            ptrt.pivot = new Vector2(0.5f, 1f);
            ptrt.anchoredPosition = new Vector2(0f, -24f);
            ptrt.sizeDelta = new Vector2(-48f, 52f);

            _podiumRowsText = OurWorldUiKit.CreateText("StandingsList", card.transform, string.Empty, 24, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _podiumRowsText.lineSpacing = 1.4f;
            RectTransform prrt = _podiumRowsText.rectTransform;
            prrt.anchorMin = new Vector2(0f, 0.28f);
            prrt.anchorMax = new Vector2(1f, 0.80f);
            prrt.offsetMin = new Vector2(36f, 0f);
            prrt.offsetMax = new Vector2(-36f, 0f);

            _podiumRewardText = OurWorldUiKit.CreateText("RewardSummary", card.transform, string.Empty, 20, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.MiddleCenter);
            RectTransform rwrt = _podiumRewardText.rectTransform;
            rwrt.anchorMin = new Vector2(0f, 0.16f);
            rwrt.anchorMax = new Vector2(1f, 0.28f);
            rwrt.offsetMin = rwrt.offsetMax = Vector2.zero;

            Button rematchBtn = OurWorldUiKit.CreatePillButton("BtnRematch", card.transform,
                string.Empty, 19, OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _rematchLabel, () =>
                {
                    // stays on the result when the race cannot start (fee, car class)
                    StartRace(_discipline, _leagueTier);
                });
            RectTransform rmRt = (RectTransform)rematchBtn.transform;
            rmRt.anchorMin = rmRt.anchorMax = rmRt.pivot = new Vector2(0.5f, 0f);
            rmRt.anchoredPosition = new Vector2(-120f, 22f);
            rmRt.sizeDelta = new Vector2(210f, 56f);

            Button exitBtn = OurWorldUiKit.CreatePillButton("BtnPaddockExit", card.transform,
                string.Empty, 19, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _paddockLabel, ClosePodiumToPaddock);
            RectTransform exRt = (RectTransform)exitBtn.transform;
            exRt.anchorMin = exRt.anchorMax = exRt.pivot = new Vector2(0.5f, 0f);
            exRt.anchoredPosition = new Vector2(120f, 22f);
            exRt.sizeDelta = new Vector2(210f, 56f);

            _podiumModal.SetActive(false);
        }

        private void ClosePodiumToPaddock()
        {
            if (_podiumModal != null) _podiumModal.SetActive(false);
            _phase = RacePhase.Idle;
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void RefreshMenuTexts()
        {
            bool en = LocalizationService.IsEnglish;
            bool isCar = _discipline == MotorsportDiscipline.CarGtCircuit;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;

            _menuTitleText.text = isCar
                ? (en ? "KUZEYYAKA CAR AUTODROME" : "KUZEYYAKA ARABA YARIŞ PİSTİ")
                : (en ? "KUZEYYAKA SUPERBIKE & SUPERMOTO CIRCUIT" : "KUZEYYAKA MOTOR YARIŞ PİSTİ");

            int wins = d != null ? (isCar ? d.gtCarRacesWon : d.motoGpRacesWon) : 0;
            float best = d != null ? (isCar ? d.bestGtCarLapSeconds : d.bestMotoGpLapSeconds) : 0f;
            string bestStr = best > 0.1f ? CircuitRaceMath.Clock(best) : "-";
            _menuRecordText.text = en
                ? $"Wins: {wins}   ·   Personal best lap: {bestStr}   ·   3 rivals, slipstream and nitro"
                : $"Birincilik: {wins}   ·   En iyi turun: {bestStr}   ·   3 rakip, rüzgâr tüneli ve nitro";

            bool proOwned = HasTrackProPack(_discipline);
            string[] carTiersTr =
            {
                "Sokak Yarışı Kupası (3 Tur · Ücretsiz Katılım)",
                proOwned ? "Pro Touring Şampiyonası (3 Tur · Ücretsiz · Pro)" : "Pro Touring Şampiyonası (3 Tur · Katılım 60 ₺)",
                proOwned ? "Kuzeyyaka Grand Prix (4 Tur · Ücretsiz · Pro)" : "Kuzeyyaka Grand Prix (4 Tur · Katılım 120 ₺)"
            };
            string[] motoTiersTr =
            {
                "Supermoto 450cc Kupası (3 Tur · Ücretsiz Katılım)",
                proOwned ? "Supersport 600cc Ligi (3 Tur · Ücretsiz · Pro)" : "Supersport 600cc Ligi (3 Tur · Katılım 60 ₺)",
                proOwned ? "Superbike 1000cc Şampiyonlar Kupası (4 Tur · Ücretsiz · Pro)" : "Superbike 1000cc Şampiyonlar Kupası (4 Tur · Katılım 120 ₺)"
            };

            string[] carTiersEn =
            {
                "Street Racing Cup (3 laps · free entry)",
                proOwned ? "Pro Touring Championship (3 laps · free · Pro)" : "Pro Touring Championship (3 laps · entry 60 ₺)",
                proOwned ? "Kuzeyyaka Grand Prix (4 laps · free · Pro)" : "Kuzeyyaka Grand Prix (4 laps · entry 120 ₺)"
            };
            string[] motoTiersEn =
            {
                "Supermoto 450cc Cup (3 laps · free entry)",
                proOwned ? "Supersport 600cc League (3 laps · free · Pro)" : "Supersport 600cc League (3 laps · entry 60 ₺)",
                proOwned ? "Superbike 1000cc Champions Cup (4 laps · free · Pro)" : "Superbike 1000cc Champions Cup (4 laps · entry 120 ₺)"
            };

            for (int i = 0; i < 3; i++)
            {
                int prize = GetEffectiveFirstPlacePrize(_discipline, i);
                _tierCardTitles[i].text = isCar ? (en ? carTiersEn : carTiersTr)[i] : (en ? motoTiersEn : motoTiersTr)[i];
                if (en)
                {
                    _tierCardSubs[i].text = $"Rivals: {(isCar ? "Rüzgâr Berk, Asfalt Kaan, Turbo Selin" : "Apex Emre, Viraj Denizhan, Şimşek Ece")}  ·  First prize: +{prize} ₺";
                    continue;
                }
                _tierCardSubs[i].text = isCar
                    ? $"Rakipler: Rüzgâr Berk, Asfalt Kaan, Turbo Selin  ·  1.'lik Ödülü: +{prize} ₺"
                    : $"Rakipler: Apex Emre, Viraj Denizhan, Şimşek Ece  ·  1.'lik Ödülü: +{prize} ₺";
            }

            string proPid = TrackProProductId(_discipline);
            OurWorldIapProductSpec proSpec = OurWorldIapCatalog.Find(proPid);
            if (_proKitTitleText != null && proSpec != null)
            {
                string price = OurWorldIapManager.Instance != null
                    ? OurWorldIapManager.Instance.GetLocalizedPrice(proPid)
                    : (en ? proSpec.FallbackPriceEn : proSpec.FallbackPriceTr);
                _proKitTitleText.text = (proOwned ? "✓ " : "★ ") + (en ? proSpec.TitleEn : proSpec.TitleTr) + (proOwned ? (en ? " (Active)" : " (Aktif)") : (en ? " · Pro Store Pack" : " · Özel Pist Paketi"));
                _proKitSubText.text = en ? proSpec.DetailEn : proSpec.DetailTr;
                _proKitBuyLabel.text = proOwned ? (en ? "✓ Active" : "✓ Aktif") : (en ? $"Buy · {price}" : $"Al · {price}");
                _proKitBuyBtn.interactable = !proOwned;
                if (_proKitBuyBg != null) _proKitBuyBg.color = proOwned ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentGold;
            }
        }

        private void UpdateHudImmediate()
        {
            if (_hudRoot == null || !_hudRoot.activeSelf) return;
            bool en = LocalizationService.IsEnglish;

            if (_hudPosText != null) _hudPosText.text = $"{CurrentPlayerRank}. / 4";
            if (_hudLapText != null)
            {
                int dispLap = Mathf.Clamp(_playerLap + 1, 1, _targetLaps);
                _hudLapText.text = en ? $"LAP {dispLap}/{_targetLaps}" : $"TUR {dispLap}/{_targetLaps}";
            }
            if (_hudTimeText != null)
            {
                string text = (en ? "Total " : "Toplam ") + CircuitRaceMath.Clock(_raceElapsed) + (en ? "\nLap " : "\nTur ") + CircuitRaceMath.Clock(_raceElapsed - _currentLapStartTime);
                if (_bestLapThisRace < 999f) text += (en ? "\nBest " : "\nEn iyi ") + CircuitRaceMath.Clock(_bestLapThisRace);
                _hudTimeText.text = text;
            }
            for (int i = 0; i < 4 && _rowTexts[i] != null; i++)
            {
                StandingEntry s = _standings[i];
                float behind = Mathf.Max(0f, _standings[0].ProgressScore - s.ProgressScore);
                string gap = i == 0 ? (en ? "leader" : "lider") : s.Finished ? CircuitRaceMath.Clock(s.TimeSeconds)
                    : _phase == RacePhase.Racing ? $"+{behind / Mathf.Max(9f, _bots.Count > 0 ? _bots[0].BaseMaxSpeedMs * 0.8f : 14f):0.0}" : string.Empty;
                _rowTexts[i].text = $"{i + 1}  {s.Name}  <color=#9FB4C8>{gap}</color>";
                _rowTexts[i].color = s.IsPlayer ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary;
                if (s.IsPlayer) _rowTexts[i].text = $"{i + 1}  {s.Name}  {gap}";
                _rowBacks[i].color = s.IsPlayer ? OurWorldUiKit.AccentGold : new Color(0.05f, 0.08f, 0.14f, 0.78f);
            }
            if (_nitroFillImg != null)
            {
                // by width: an image without a sprite ignores fillAmount and always looked full
                _nitroFillImg.rectTransform.anchorMax = new Vector2(_nitroBurnTimer > 0f ? Mathf.Clamp01(_nitroBurnTimer / 2.6f) : _nitroCharge, 1f);
                _nitroFillImg.color = _nitroBurnTimer > 0f
                    ? OurWorldUiKit.AccentGold
                    : (_nitroCharge >= 0.30f ? OurWorldUiKit.AccentTeal : new Color(0.45f, 0.55f, 0.65f, 0.8f));
            }
            if (_nitroBtn != null)
            {
                bool ready = _phase == RacePhase.Racing && _nitroCharge >= 0.30f && _nitroBurnTimer <= 0.05f;
                _nitroBtn.interactable = ready;
                if (_nitroBtnLabel != null)
                {
                    _nitroBtnLabel.text = _nitroBurnTimer > 0.05f
                        ? "BOOST!"
                        : (_discipline == MotorsportDiscipline.MotoGpCircuit ? "AERO BOOST" : (en ? "NITRO" : "NİTRO"));
                }
            }
        }

        private void ShowPodiumModal(int rank, int payout, bool newBestLap)
        {
            bool en = LocalizationService.IsEnglish;
            _podiumTitleText.text = rank == 1
                ? (en ? "1ST PLACE: CHAMPION!" : "1. SIRA: PİST ŞAMPİYONU!")
                : (en ? $"FINISHED {rank} / 4" : $"YARIŞ SONUCU: {rank}. / 4");

            var sb = new System.Text.StringBuilder(256);
            for (int i = 0; i < _standings.Length; i++)
            {
                StandingEntry s = _standings[i];
                string time = i == 0 ? CircuitRaceMath.Clock(s.TimeSeconds) : $"+{Mathf.Max(0f, s.TimeSeconds - _standings[0].TimeSeconds):0.00}";
                string row = $"{i + 1}.   {s.Name}    {time}";
                sb.AppendLine(s.IsPlayer ? $"<color=#F5C542>{row}</color>" : row);
            }
            _podiumRowsText.text = sb.ToString();

            string best = _bestLapThisRace < 999f ? CircuitRaceMath.Clock(_bestLapThisRace) : "-";
            string bestTag = newBestLap ? (en ? $"NEW LAP RECORD {best}" : $"YENİ TUR REKORU {best}") : (en ? $"Best lap {best}" : $"En iyi tur {best}");
            _podiumRewardText.text = (en ? $"Prize +{payout} ₺" : $"Ödül +{payout} ₺") + "   ·   " + bestTag;

            _podiumModal.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
        }
    }
}
