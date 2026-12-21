using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.Missions
{
    /// <summary>
    /// Live Moment-to-Moment Mission Fun Director:
    /// - Tracks real-time driving & combat stunts during active missions (Makas / Near-Miss, Drift, Top-Speed,
    ///   Stealth Shadow Step, and Hostile Knockout Adrenaline Combos) with zero per-frame GC allocations.
    /// - Emits reactive radio / passenger callouts and displays a sleek dark-glass Action Combo strip.
    /// - Evaluates Bronze / Silver / Gold medals on mission completion, awards skill cash bonuses, and
    ///   persists each mission's best medal in SaveData.
    /// </summary>
    public sealed class MissionGameplayDirector : MonoBehaviour
    {
        public static MissionGameplayDirector Instance { get; private set; }

        public const int MedalNone = 0;
        public const int MedalBronze = 1;
        public const int MedalSilver = 2;
        public const int MedalGold = 3;

        private readonly Collider[] _nearMissBuffer = new Collider[16];

        private GameObject _canvasGo;
        private GameObject _stripRoot;
        private CanvasGroup _stripGroup;
        private Image _stripBorder;
        private Image _comboTimerFill;
        private Text _comboHeadlineText;
        private Text _radioSubText;

        private bool _boundToMissionManager;
        private SedanVehicleController _hookedVehicle;

        // Per-mission live telemetry
        private string _trackedMissionId;
        private int _stuntActionsThisMission;
        private int _stuntCashThisMission;
        private int _currentCombo;
        private float _comboDecayTimer;
        private const float ComboWindowSeconds = 8.5f;

        // Driving stunt detectors
        private float _nearMissScanTimer;
        private float _nearMissCooldown;
        private float _driftHoldTimer;
        private float _driftCooldown;
        private float _topSpeedHoldTimer;
        private float _topSpeedCooldown;
        private float _timeSinceCarCollision = 10f;
        private int _lastNearMissVehicleId;

        // Radio / strip presentation timers
        private float _stripVisibleTimer;
        private bool _warnedLowTimeThisStep;
        private MissionStepType _previousStepType;
        private int _previousStepIndex = -1;

        public int CurrentCombo => _currentCombo;
        public int StuntActionsThisMission => _stuntActionsThisMission;
        public int StuntCashThisMission => _stuntCashThisMission;
        public int LastAwardedMedal { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<MissionManager>() == null) return;
            GameObject go = new GameObject("OurWorld_MissionGameplayDirector");
            DontDestroyOnLoad(go);
            go.AddComponent<MissionGameplayDirector>();
        }

        public static MissionGameplayDirector EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("OurWorld_MissionGameplayDirector");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<MissionGameplayDirector>();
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
        }

        private void Start()
        {
            TryBindMissionManager();
        }

        private void OnDestroy()
        {
            UnbindMissionManager();
            UnhookVehicle();
            if (Instance == this) Instance = null;
        }

        private void TryBindMissionManager()
        {
            if (_boundToMissionManager) return;
            MissionManager mm = MissionManager.Instance;
            if (mm == null) return;

            mm.OnObjectiveChanged += HandleObjectiveChanged;
            mm.OnMissionCompleted += HandleMissionCompleted;
            mm.OnMissionFailed += HandleMissionFailed;
            mm.OnMissionCancelled += HandleMissionCancelled;
            mm.OnMissionRetried += HandleMissionRetried;
            mm.OnEnteredFreeRoam += HandleEnteredFreeRoam;
            _boundToMissionManager = true;
        }

        private void UnbindMissionManager()
        {
            if (!_boundToMissionManager) return;
            MissionManager mm = MissionManager.Instance;
            if (mm != null)
            {
                mm.OnObjectiveChanged -= HandleObjectiveChanged;
                mm.OnMissionCompleted -= HandleMissionCompleted;
                mm.OnMissionFailed -= HandleMissionFailed;
                mm.OnMissionCancelled -= HandleMissionCancelled;
                mm.OnMissionRetried -= HandleMissionRetried;
                mm.OnEnteredFreeRoam -= HandleEnteredFreeRoam;
            }
            _boundToMissionManager = false;
        }

        private void EnsureHudBuilt()
        {
            if (_canvasGo != null) return;
            OurWorldUiKit.EnsureInitialized();

            _canvasGo = new GameObject("Canvas_MissionFunHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasGo.transform.SetParent(transform, false);
            Canvas c = _canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 42; // Above world HUD elements, well below modals (150+) & Main Menu
            GraphicRaycaster gr = _canvasGo.GetComponent<GraphicRaycaster>();
            gr.enabled = false; // Pure non-blocking HUD feedback strip!
            OurWorldUiKit.ApplyResponsiveScaler(_canvasGo.GetComponent<CanvasScaler>());

            _stripRoot = new GameObject("MissionActionStrip", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            _stripRoot.transform.SetParent(_canvasGo.transform, false);
            RectTransform rt = (RectTransform)_stripRoot.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -86f);
            rt.sizeDelta = new Vector2(500f, 68f);

            _stripGroup = _stripRoot.GetComponent<CanvasGroup>();
            _stripGroup.blocksRaycasts = false;
            _stripGroup.interactable = false;

            Image bg = _stripRoot.GetComponent<Image>();
            bg.sprite = OurWorldUiKit.SubCardSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.05f, 0.09f, 0.14f, 0.90f);
            bg.raycastTarget = false;

            GameObject borderGo = new GameObject("Border", typeof(RectTransform), typeof(Image));
            borderGo.transform.SetParent(_stripRoot.transform, false);
            RectTransform brt = (RectTransform)borderGo.transform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            _stripBorder = borderGo.GetComponent<Image>();
            _stripBorder.sprite = OurWorldUiKit.SubCardOutlineSprite;
            _stripBorder.type = Image.Type.Sliced;
            _stripBorder.color = OurWorldUiKit.AccentTeal;
            _stripBorder.raycastTarget = false;

            _comboHeadlineText = OurWorldUiKit.CreateText("Headline", _stripRoot.transform,
                string.Empty, 19, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            RectTransform hrt = _comboHeadlineText.rectTransform;
            hrt.anchorMin = new Vector2(0f, 0.44f);
            hrt.anchorMax = new Vector2(1f, 0.95f);
            hrt.offsetMin = new Vector2(14f, 0f);
            hrt.offsetMax = new Vector2(-14f, 0f);
            _comboHeadlineText.resizeTextForBestFit = true;
            _comboHeadlineText.resizeTextMinSize = 13;
            _comboHeadlineText.resizeTextMaxSize = 19;

            _radioSubText = OurWorldUiKit.CreateText("RadioLine", _stripRoot.transform,
                string.Empty, 15, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            RectTransform srt = _radioSubText.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.10f);
            srt.anchorMax = new Vector2(1f, 0.46f);
            srt.offsetMin = new Vector2(14f, 0f);
            srt.offsetMax = new Vector2(-14f, 0f);
            _radioSubText.resizeTextForBestFit = true;
            _radioSubText.resizeTextMinSize = 12;
            _radioSubText.resizeTextMaxSize = 15;

            GameObject barBg = new GameObject("ComboBarBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(_stripRoot.transform, false);
            RectTransform bbrt = (RectTransform)barBg.transform;
            bbrt.anchorMin = new Vector2(0.05f, 0f);
            bbrt.anchorMax = new Vector2(0.95f, 0f);
            bbrt.pivot = new Vector2(0.5f, 0f);
            bbrt.anchoredPosition = new Vector2(0f, 4f);
            bbrt.sizeDelta = new Vector2(0f, 4f);
            Image bbImg = barBg.GetComponent<Image>();
            bbImg.color = new Color(1f, 1f, 1f, 0.12f);
            bbImg.raycastTarget = false;

            GameObject fillGo = new GameObject("ComboBarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBg.transform, false);
            RectTransform frt = (RectTransform)fillGo.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            _comboTimerFill = fillGo.GetComponent<Image>();
            _comboTimerFill.color = OurWorldUiKit.AccentTeal;
            _comboTimerFill.raycastTarget = false;

            _stripRoot.SetActive(false);
        }

        private void Update()
        {
            if (!_boundToMissionManager) TryBindMissionManager();

            MissionManager mm = MissionManager.Instance;
            PlayerModeController pm = PlayerModeController.Instance;
            bool allowStrip = mm != null && mm.ActiveMission != null && !mm.IsFailed &&
                              !mm.IsDialoguePlaying && !MainMenuController.IsMenuActive &&
                              (pm == null || !pm.IsModalLocked);

            if (!allowStrip)
            {
                if (_stripRoot != null && _stripRoot.activeSelf) _stripRoot.SetActive(false);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _timeSinceCarCollision += dt;
            if (_nearMissCooldown > 0f) _nearMissCooldown -= dt;
            if (_driftCooldown > 0f) _driftCooldown -= dt;
            if (_topSpeedCooldown > 0f) _topSpeedCooldown -= dt;

            if (_comboDecayTimer > 0f)
            {
                _comboDecayTimer -= dt;
                if (_comboDecayTimer <= 0f)
                {
                    _comboDecayTimer = 0f;
                    _currentCombo = 0;
                }
            }

            if (_stripVisibleTimer > 0f)
            {
                _stripVisibleTimer -= dt;
            }

            // Low-time urgent radio callout once per timed step
            if (mm.HasActiveTimer && !_warnedLowTimeThisStep && mm.RemainingTime <= 25f && mm.RemainingTime > 5f)
            {
                _warnedLowTimeThisStep = true;
                bool en = LocalizationService.IsEnglish;
                ShowRadioStrip(
                    en ? "⏱ FINAL 25 SECONDS!" : "⏱ SON 25 SANİYE!",
                    en ? "Radio: Floor it! Cut through the cleanest lane!" : "📻 Telsiz: Vakit daralıyor, en açık şeritten yüklen!",
                    new Color(0.98f, 0.56f, 0.20f, 1f),
                    3.2f);
            }

            if (pm != null && pm.IsDriving && pm.CurrentVehicle != null)
            {
                SyncHookedVehicle(pm.CurrentVehicle);
                EvaluateDrivingStunts(pm.CurrentVehicle, dt);
            }
            else
            {
                UnhookVehicle();
                _driftHoldTimer = 0f;
                _topSpeedHoldTimer = 0f;
            }

            UpdateStripPresentation();
        }

        private void SyncHookedVehicle(SedanVehicleController car)
        {
            if (_hookedVehicle == car) return;
            UnhookVehicle();
            _hookedVehicle = car;
            if (_hookedVehicle != null)
            {
                _hookedVehicle.OnCollisionImpulse += HandleVehicleCollision;
            }
        }

        private void UnhookVehicle()
        {
            if (_hookedVehicle != null)
            {
                _hookedVehicle.OnCollisionImpulse -= HandleVehicleCollision;
                _hookedVehicle = null;
            }
        }

        private void HandleVehicleCollision(SedanVehicleController car, float impulse)
        {
            if (impulse < 6.5f) return;
            _timeSinceCarCollision = 0f;
            _driftHoldTimer = 0f;
            _topSpeedHoldTimer = 0f;

            if (impulse >= 11.5f && _currentCombo >= 2)
            {
                _currentCombo = 0;
                _comboDecayTimer = 0f;
                bool en = LocalizationService.IsEnglish;
                ShowRadioStrip(
                    en ? "💥 COMBO BROKEN" : "💥 KOMBO BOZULDU",
                    en ? "Keep it clean for the Gold Medal bonus!" : "Altın Madalya bonusu için temiz sürüşü koru!",
                    new Color(0.92f, 0.30f, 0.32f, 1f),
                    2.0f);
            }
        }

        private void EvaluateDrivingStunts(SedanVehicleController car, float dt)
        {
            float speed = car.SpeedKmh;
            if (speed < 28f || _timeSinceCarCollision < 0.75f)
            {
                _driftHoldTimer = 0f;
                _topSpeedHoldTimer = 0f;
                return;
            }

            bool en = LocalizationService.IsEnglish;

            // 1. Drift Show
            if (car.MaxRearSidewaysSlip >= 0.36f && speed >= 31f)
            {
                _driftHoldTimer += dt;
                if (_driftHoldTimer >= 0.68f && _driftCooldown <= 0f)
                {
                    _driftHoldTimer = 0f;
                    _driftCooldown = 3.2f;
                    RegisterActionStunt(
                        baseCash: 30,
                        label: en ? "🔥 DRIFT SHOW!" : "🔥 DRİFT ŞOV!",
                        radioLine: en ? "Passenger: Razor-sharp cornering!" : "🎙️ Virajı jilet gibi aldın, devam!",
                        accent: OurWorldUiKit.AccentGold,
                        worldPos: car.transform.position + Vector3.up * 1.8f);
                }
            }
            else
            {
                _driftHoldTimer = Mathf.Max(0f, _driftHoldTimer - dt * 2f);
            }

            // 2. Full Throttle Sustained Top Speed
            if (speed >= 76f)
            {
                _topSpeedHoldTimer += dt;
                if (_topSpeedHoldTimer >= 2.35f && _topSpeedCooldown <= 0f)
                {
                    _topSpeedHoldTimer = 0f;
                    _topSpeedCooldown = 5.5f;
                    RegisterActionStunt(
                        baseCash: 25,
                        label: en ? "🚀 FULL THROTTLE!" : "🚀 TAM GAZ!",
                        radioLine: en ? "Radio: Asphalt is burning, hold the line!" : "📻 Telsiz: Asfalt ağlıyor, çizgini bozma!",
                        accent: OurWorldUiKit.AccentTeal,
                        worldPos: car.transform.position + Vector3.up * 1.8f);
                }
            }
            else
            {
                _topSpeedHoldTimer = Mathf.Max(0f, _topSpeedHoldTimer - dt);
            }

            // 3. Near-Miss ("Makas") against traffic / parked cars without colliding
            _nearMissScanTimer -= dt;
            if (speed >= 42f && _nearMissCooldown <= 0f && _nearMissScanTimer <= 0f)
            {
                _nearMissScanTimer = 0.16f;
                int hits = Physics.OverlapSphereNonAlloc(
                    car.transform.position + Vector3.up * 0.8f,
                    4.25f,
                    _nearMissBuffer,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);

                for (int i = 0; i < hits; i++)
                {
                    Collider col = _nearMissBuffer[i];
                    if (col == null || col.transform.IsChildOf(car.transform)) continue;

                    SedanVehicleController otherSedan = col.GetComponentInParent<SedanVehicleController>();
                    bool isTrafficVehicle = otherSedan != null && otherSedan != car;
                    if (!isTrafficVehicle)
                    {
                        string rootName = col.transform.root != null ? col.transform.root.name : string.Empty;
                        isTrafficVehicle = rootName.IndexOf("Traffic", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           rootName.IndexOf("AmbientCar", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           rootName.IndexOf("Dolmus", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    }

                    if (!isTrafficVehicle) continue;
                    int otherId = col.transform.root.GetInstanceID();
                    if (otherId == _lastNearMissVehicleId) continue;

                    _lastNearMissVehicleId = otherId;
                    _nearMissCooldown = 2.1f;
                    RegisterActionStunt(
                        baseCash: 25,
                        label: en ? "⚡ NEAR MISS!" : "⚡ MAKAS ŞOV!",
                        radioLine: en ? "Passenger: Threading the needle!!" : "🎙️ İğne deliğinden geçtin, helal!",
                        accent: new Color(0.24f, 0.90f, 0.80f, 1f),
                        worldPos: car.transform.position + Vector3.up * 1.9f);
                    break;
                }
            }
        }

        /// <summary>
        /// Called by ChapterSevenEightStoryExpansion whenever a mission hostile is knocked out.
        /// Restores adrenaline HP + Energy and triggers a live combat combo!
        /// </summary>
        public void NotifyHostileKnockedOut(Vector3 worldPos, bool isBoss)
        {
            PlayerNeedsController needs = PlayerNeedsController.Instance;
            if (needs != null)
            {
                needs.RestoreHealth(isBoss ? 45f : 25f);
                needs.RestoreEnergy(isBoss ? 30f : 18f);
            }

            MissionManager mm = MissionManager.Instance;
            if (mm == null || mm.ActiveMission == null || mm.IsFailed) return;

            bool en = LocalizationService.IsEnglish;
            RegisterActionStunt(
                baseCash: isBoss ? 90 : 35,
                label: isBoss
                    ? (en ? "👑 BOSS TAKEDOWN! (+45 HP)" : "👑 LİDER NAKAVT! (+45 Can)")
                    : (en ? "💥 KO ADRENALINE! (+25 HP)" : "💥 NAKAVT ADRENALİNİ! (+25 Can)"),
                radioLine: isBoss
                    ? (en ? "The whole syndicate felt that blow!" : "🎙️ Bütün çete bu yumruğu hissetti!")
                    : (en ? "Health & stamina surged — press the attack!" : "⚡ Can ve enerji tazelendi, baskıyı sürdür!"),
                accent: new Color(1.0f, 0.78f, 0.22f, 1f),
                worldPos: worldPos + Vector3.up * 2.15f);
        }

        private void RegisterActionStunt(int baseCash, string label, string radioLine, Color accent, Vector3 worldPos)
        {
            _currentCombo = Mathf.Clamp(_currentCombo + 1, 1, 5);
            _comboDecayTimer = ComboWindowSeconds;
            _stuntActionsThisMission++;

            int mult = _currentCombo >= 5 ? 3 : (_currentCombo >= 3 ? 2 : 1);
            int cash = baseCash * mult;
            _stuntCashThisMission += cash;

            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.AddMoney(cash);
                SaveManager.Instance.Data.totalMissionStuntCashEarned += cash;
                if (_currentCombo > SaveManager.Instance.Data.bestMissionActionCombo)
                {
                    SaveManager.Instance.Data.bestMissionActionCombo = _currentCombo;
                }
            }

            string comboPrefix = _currentCombo > 1 ? $"x{_currentCombo} " : string.Empty;
            string headline = $"{comboPrefix}{label}  +{cash} ₺";
            ShowRadioStrip(headline, radioLine, accent, 3.4f);

            VisualEffectsManager.SpawnFloatingText(worldPos, $"{comboPrefix}+{cash} ₺", accent, scale: 1.08f, duration: 1.15f);
            GameFeelAudio.PlayCoinChime();
        }

        private void ShowRadioStrip(string headline, string subLine, Color accent, float duration)
        {
            EnsureHudBuilt();
            if (_comboHeadlineText != null)
            {
                _comboHeadlineText.text = headline;
                _comboHeadlineText.color = accent;
            }
            if (_radioSubText != null)
            {
                _radioSubText.text = subLine;
            }
            if (_stripBorder != null)
            {
                _stripBorder.color = new Color(accent.r, accent.g, accent.b, 0.85f);
            }
            if (_comboTimerFill != null)
            {
                _comboTimerFill.color = accent;
            }
            _stripVisibleTimer = Mathf.Max(_stripVisibleTimer, duration);
            if (_stripRoot != null && !_stripRoot.activeSelf)
            {
                _stripRoot.SetActive(true);
            }
        }

        private void UpdateStripPresentation()
        {
            if (_stripRoot == null) return;
            bool visible = _stripVisibleTimer > 0f || _comboDecayTimer > 0f;
            if (_stripRoot.activeSelf != visible)
            {
                _stripRoot.SetActive(visible);
            }
            if (!visible) return;

            if (_stripGroup != null)
            {
                float remain = Mathf.Max(_stripVisibleTimer, _comboDecayTimer);
                _stripGroup.alpha = Mathf.Clamp01(remain / 0.35f);
            }

            if (_comboTimerFill != null)
            {
                float barRatio = _comboDecayTimer > 0f
                    ? Mathf.Clamp01(_comboDecayTimer / ComboWindowSeconds)
                    : Mathf.Clamp01(_stripVisibleTimer / 3.2f);
                _comboTimerFill.rectTransform.anchorMax = new Vector2(barRatio, 1f);
            }
        }

        private void HandleObjectiveChanged(MissionData mission, MissionStepData step)
        {
            if (mission == null || step == null) return;

            bool isNewMission = _trackedMissionId != mission.missionId;
            if (isNewMission)
            {
                _trackedMissionId = mission.missionId;
                _stuntActionsThisMission = 0;
                _stuntCashThisMission = 0;
                _currentCombo = 0;
                _comboDecayTimer = 0f;
                _previousStepIndex = -1;
            }

            bool en = LocalizationService.IsEnglish;

            // Reward completing a StealthReach step cleanly!
            if (!isNewMission && _previousStepIndex >= 0 && _previousStepType == MissionStepType.StealthReach)
            {
                RegisterActionStunt(
                    baseCash: 40,
                    label: en ? "🤫 SHADOW STEP!" : "🤫 GÖLGE ADIM!",
                    radioLine: en ? "Radio: Clean infiltration — nobody saw a thing!" : "📻 Telsiz: Kusursuz sızma, kimse ruhunu duymadı!",
                    accent: new Color(0.72f, 0.48f, 1.0f, 1f),
                    worldPos: (PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero) + Vector3.up * 1.9f);
            }

            _warnedLowTimeThisStep = false;
            _previousStepType = step.stepType;
            _previousStepIndex = MissionManager.Instance != null ? MissionManager.Instance.CurrentStepNumber : 0;

            // Brief tactical callout when an exciting action step begins
            switch (step.stepType)
            {
                case MissionStepType.DefeatHostiles:
                    ShowRadioStrip(
                        en ? "⚔️ COMBAT ZONE ACTIVE" : "⚔️ ÇATIŞMA BÖLGESİ",
                        en ? "Every knockout restores +25 HP & +18 Energy!" : "💡 Her nakavt +25 Can ve +18 Enerji kazandırır!",
                        new Color(0.96f, 0.30f, 0.34f, 1f),
                        3.6f);
                    break;
                case MissionStepType.EvadePolice:
                    ShowRadioStrip(
                        en ? "🚓 POLICE PURSUIT — LOSE LINE OF SIGHT!" : "🚓 POLİS TAKİBİ — GÖRÜŞTEN ÇIK!",
                        en ? "Cut into side alleys & keep near-miss combos rolling!" : "📻 Ara sokaklara kır, polis görüşünden çıkıp izini kaybettir!",
                        new Color(0.96f, 0.34f, 0.34f, 1f),
                        3.6f);
                    break;
                case MissionStepType.StealthReach:
                    ShowRadioStrip(
                        en ? "🤫 STEALTH APPROACH" : "🤫 GİZLİ SIZMA",
                        en ? "Stay crouched (Eğil / C) for the Shadow Step bonus!" : "💡 Eğilerek (C / Eğil) ilerle, Gölge Adım bonusunu kap!",
                        new Color(0.72f, 0.48f, 1.0f, 1f),
                        3.4f);
                    break;
                case MissionStepType.DeliverToZone:
                case MissionStepType.ReachLocation:
                    if (step.requiresVehicle || step.timeLimitSeconds > 0f)
                    {
                        ShowRadioStrip(
                            en ? "🏎️ STUNT BONUSES LIVE" : "🏎️ SÜRÜŞ BONUSLARI AKTİF",
                            en ? "Drift, Near-Miss & Full Throttle award live cash + Gold Medal!" : "💡 Makas, Drift ve Tam Gaz anlık para + Altın Madalya puanı verir!",
                            OurWorldUiKit.AccentTeal,
                            3.0f);
                    }
                    break;
            }
        }

        private void HandleMissionCompleted(MissionData finished)
        {
            if (finished == null) return;
            MissionManager mm = MissionManager.Instance;

            int score = 82;
            score += Mathf.Min(28, _stuntActionsThisMission * 10);
            if (mm != null)
            {
                score -= mm.MissionHardCollisions * 12;
                score -= mm.MissionRetryCount * 16;
                if (mm.WorstTimedStepRemainingRatio >= 0.35f) score += 8;
                else if (mm.WorstTimedStepRemainingRatio < 0.12f) score -= 10;
            }

            int medal = score >= 80 ? MedalGold : (score >= 55 ? MedalSilver : MedalBronze);
            LastAwardedMedal = medal;

            float bonusPct = medal == MedalGold ? 0.40f : (medal == MedalSilver ? 0.20f : 0.10f);
            int minBonus = medal == MedalGold ? 60 : (medal == MedalSilver ? 35 : 20);
            int baseRef = Mathf.Max(150, finished.rewardMoney);
            int medalBonus = Mathf.Max(minBonus, Mathf.RoundToInt(baseRef * bonusPct));

            bool isNewRecord = RecordMedal(finished.missionId, medal);
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.AddMoney(medalBonus);
                SaveManager.Instance.Save();
            }

            bool en = LocalizationService.IsEnglish;
            string medalName = GetMedalTitle(medal, en);
            string recTag = isNewRecord ? (en ? " · NEW BEST!" : " · YENİ REKOR!") : string.Empty;
            if (mm != null)
            {
                mm.CustomCompletionSubtitle = en
                    ? $"{medalName} (+{medalBonus} ₺ Skill Bonus){recTag}"
                    : $"{medalName} (+{medalBonus} ₺ Yetenek Bonusu){recTag}";
            }

            if (medal == MedalGold)
            {
                GameFeelAudio.PlayMilestoneFanfare();
            }

            ResetLiveStrip();
        }

        private void HandleMissionFailed(string _) => ResetLiveStrip();
        private void HandleMissionCancelled(MissionData _) => ResetLiveStrip();
        private void HandleEnteredFreeRoam() => ResetLiveStrip();

        private void HandleMissionRetried(MissionData _)
        {
            _currentCombo = 0;
            _comboDecayTimer = 0f;
            _stripVisibleTimer = 0f;
            if (_stripRoot != null) _stripRoot.SetActive(false);
        }

        private void ResetLiveStrip()
        {
            _currentCombo = 0;
            _comboDecayTimer = 0f;
            _stripVisibleTimer = 0f;
            _trackedMissionId = null;
            if (_stripRoot != null) _stripRoot.SetActive(false);
        }

        // --- Persistent Medal Registry Helpers ---
        public static int GetBestMedal(string missionId)
        {
            if (string.IsNullOrEmpty(missionId) || SaveManager.Instance == null || SaveManager.Instance.Data == null)
                return MedalNone;

            List<string> list = SaveManager.Instance.Data.missionMedalEntries;
            if (list == null) return MedalNone;

            string prefix = missionId + ":";
            for (int i = 0; i < list.Count; i++)
            {
                string entry = list[i];
                if (!string.IsNullOrEmpty(entry) && entry.StartsWith(prefix, System.StringComparison.Ordinal))
                {
                    if (int.TryParse(entry.Substring(prefix.Length), out int m))
                    {
                        return Mathf.Clamp(m, MedalNone, MedalGold);
                    }
                }
            }
            return MedalNone;
        }

        public static bool RecordMedal(string missionId, int medal)
        {
            if (string.IsNullOrEmpty(missionId) || medal <= MedalNone ||
                SaveManager.Instance == null || SaveManager.Instance.Data == null)
                return false;

            if (SaveManager.Instance.Data.missionMedalEntries == null)
            {
                SaveManager.Instance.Data.missionMedalEntries = new List<string>();
            }

            List<string> list = SaveManager.Instance.Data.missionMedalEntries;
            string prefix = missionId + ":";
            for (int i = 0; i < list.Count; i++)
            {
                string entry = list[i];
                if (!string.IsNullOrEmpty(entry) && entry.StartsWith(prefix, System.StringComparison.Ordinal))
                {
                    int prev = 0;
                    int.TryParse(entry.Substring(prefix.Length), out prev);
                    if (medal > prev)
                    {
                        list[i] = prefix + medal;
                        return true;
                    }
                    return false;
                }
            }

            list.Add(prefix + medal);
            return true;
        }

        public static string GetMedalTitle(int medal, bool english)
        {
            switch (medal)
            {
                case MedalGold: return english ? "🥇 GOLD MEDAL" : "🥇 ALTIN MADALYA";
                case MedalSilver: return english ? "🥈 SILVER MEDAL" : "🥈 GÜMÜŞ MADALYA";
                case MedalBronze: return english ? "🥉 BRONZE MEDAL" : "🥉 BRONZ MADALYA";
                default: return string.Empty;
            }
        }

        public static string GetMedalShortBadge(int medal)
        {
            switch (medal)
            {
                case MedalGold: return "🥇 ALTIN";
                case MedalSilver: return "🥈 GÜMÜŞ";
                case MedalBronze: return "🥉 BRONZ";
                default: return string.Empty;
            }
        }
    }
}
