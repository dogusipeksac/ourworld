using System.Collections;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Full-screen minimal Phone / Town Guide overlay (HUD button or M key):
    /// - MAP tab: TownMap.png with live Player arrow, Car icons, Job icons, Gas Station icon, and tap-to-pin Waypoint
    /// - JOBS tab: 4 open-world Side Jobs with Turkish titles/locations (tap -> sets waypoint) + Cancel Active Job
    /// - STATS tab: Money, Energy, Pizza Deliveries, Taxi Fares, Houses Painted, Litter Collected, Play Time
    /// Locks player movement while open and animates open/close with 0.2 s CanvasGroup fade + scale (unscaled time).
    /// </summary>
    public partial class PhonePanelController : MonoBehaviour
    {
        public static PhonePanelController Instance { get; private set; }

        public const float ViewWorldMinX = OurWorldCartographicMap.WorldMinX;
        public const float ViewWorldMinZ = OurWorldCartographicMap.WorldMinZ;
        public const float ViewWorldSpan = OurWorldCartographicMap.WorldSpan;

        [Header("Root & Tabs")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Text headerTitleText;
        [SerializeField] private Button tabMapButton;
        [SerializeField] private Text tabMapLabel;
        [SerializeField] private Button tabJobsButton;
        [SerializeField] private Text tabJobsLabel;
        [SerializeField] private Button tabStatsButton;
        [SerializeField] private Text tabStatsLabel;
        [SerializeField] private Button languageButton;
        [SerializeField] private Text languageLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;

        [Header("Tab Content Roots")]
        [SerializeField] private GameObject mapTabRoot;
        [SerializeField] private GameObject jobsTabRoot;
        [SerializeField] private GameObject statsTabRoot;

        [Header("Map Tab Elements")]
        [SerializeField] private RawImage townMapRawImage;
        [SerializeField] private RectTransform mapViewportRect;
        [SerializeField] private RectTransform mapPlayerArrow;
        [SerializeField] private RectTransform mapWaypointMarker;
        [SerializeField] private RectTransform mapGasStationMarker;
        [SerializeField] private RectTransform[] mapJobMarkers = new RectTransform[4];
        [SerializeField] private RectTransform[] mapCarMarkers = new RectTransform[8];
        [SerializeField] private Button clearWaypointButton;
        [SerializeField] private Text clearWaypointLabel;
        [SerializeField] private Text mapHintLabel;
        [SerializeField] private Text mapLegendText;

        [Header("Jobs Tab Elements")]
        [SerializeField] private Button[] jobSelectButtons = new Button[4];
        [SerializeField] private Text[] jobRowTitleTexts = new Text[4];
        [SerializeField] private Text[] jobRowDescTexts = new Text[4];
        [SerializeField] private Text[] jobRowPinBtnLabels = new Text[4];
        [SerializeField] private Button cancelActiveJobButton;
        [SerializeField] private Text cancelActiveJobLabel;

        [Header("Stats Tab Elements")]
        [SerializeField] private Text[] statNameTexts = new Text[7];
        [SerializeField] private Text[] statValueTexts = new Text[7];

        // Runtime-built "Öneri / Ideas" tab (player feedback -> Firebase)
        private FeedbackTabView _feedbackView;
        private Button _tabFeedbackButton;
        private Text _tabFeedbackLabel;

        // Runtime-built Map Landmark Pins + Fast Travel / Car Valet bar
        private readonly System.Collections.Generic.List<(RectTransform rt, Text lbl, string tr, string en, Vector3 pos)> _mapLandmarkPins
            = new System.Collections.Generic.List<(RectTransform, Text, string, string, Vector3)>();
        private Button _fastTravelBtn;
        private Text _fastTravelLabel;
        private Button _callCarBtn;
        private Text _callCarLabel;
        private RectTransform _mapChainMissionPin;
        private Text _mapChainMissionPinLabel;
        private Text _statsDailyBtnLabel;
        private Text _statsStyleBtnLabel;
        private Text _statsCh78BtnLabel;
        private Text _statsCloudBtnLabel;

        private static readonly Color ActiveTabColor = OurWorldUiKit.AccentTeal;
        private static readonly Color InactiveTabColor = OurWorldUiKit.SurfaceBg;
        private static readonly Vector3 DefaultGasStationWorldPos = new Vector3(-84.5f, 0.04f, 12.0f);
        private Vector3 _resolvedGasStationPos = DefaultGasStationWorldPos;

        private SedanVehicleController[] _cachedVehicles;
        private int _activeTabIndex;
        private int _openedFrame = -1;
        private Coroutine _animRoutine;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;
        public bool HasCustomWaypoint { get; private set; }
        public Vector3 CustomWaypointPosition { get; private set; }
        public string CustomWaypointLabel => _customWaypointLabel;
        public Color CustomWaypointColor { get; private set; } = OurWorldUiKit.AccentTeal;

        public static event System.Action<Vector3, string> OnCustomWaypointSet;
        public static event System.Action OnCustomWaypointCleared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPhoneEvents()
        {
            OnCustomWaypointSet = null;
            OnCustomWaypointCleared = null;
        }

        public void WireReferences(
            GameObject root,
            CanvasGroup group,
            Text headerTitle,
            Button btnMap, Text lblMap,
            Button btnJobs, Text lblJobs,
            Button btnStats, Text lblStats,
            Button btnLang, Text lblLang,
            Button btnClose, Text lblClose,
            GameObject mapRoot, GameObject jobsRoot, GameObject statsRoot,
            RawImage mapRaw, RectTransform viewportRect,
            RectTransform playerIcon, RectTransform waypointIcon, RectTransform gasIcon,
            RectTransform[] jobIcons, RectTransform[] carIcons,
            Button btnClearWp, Text lblClearWp, Text mapHint, Text mapLegend,
            Button[] jobBtns, Text[] jobTitles, Text[] jobDescs, Text[] jobPinLbls,
            Button btnCancelJob, Text lblCancelJob,
            Text[] statNames, Text[] statValues)
        {
            panelRoot = root;
            canvasGroup = group;
            headerTitleText = headerTitle;
            tabMapButton = btnMap; tabMapLabel = lblMap;
            tabJobsButton = btnJobs; tabJobsLabel = lblJobs;
            tabStatsButton = btnStats; tabStatsLabel = lblStats;
            languageButton = btnLang; languageLabel = lblLang;
            closeButton = btnClose; closeLabel = lblClose;
            mapTabRoot = mapRoot; jobsTabRoot = jobsRoot; statsTabRoot = statsRoot;
            townMapRawImage = mapRaw; mapViewportRect = viewportRect;
            mapPlayerArrow = playerIcon; mapWaypointMarker = waypointIcon; mapGasStationMarker = gasIcon;
            mapJobMarkers = jobIcons; mapCarMarkers = carIcons;
            clearWaypointButton = btnClearWp; clearWaypointLabel = lblClearWp;
            mapHintLabel = mapHint; mapLegendText = mapLegend;
            jobSelectButtons = jobBtns; jobRowTitleTexts = jobTitles; jobRowDescTexts = jobDescs; jobRowPinBtnLabels = jobPinLbls;
            cancelActiveJobButton = btnCancelJob; cancelActiveJobLabel = lblCancelJob;
            statNameTexts = statNames; statValueTexts = statValues;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            _cachedVehicles = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Include);

            // Resolve real FuelPump world position from the active Sultanbeyli scene
            InteractableTrigger[] allTriggers = FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include);
            for (int i = 0; i < allTriggers.Length; i++)
            {
                if (allTriggers[i] != null && allTriggers[i].Kind == InteractableKind.FuelPump)
                {
                    _resolvedGasStationPos = allTriggers[i].transform.position;
                    break;
                }
            }

            if (townMapRawImage != null)
            {
                float u0 = (ViewWorldMinX - MinimapController.MapWorldMinX) / MinimapController.MapWorldSpan;
                float v0 = (ViewWorldMinZ - MinimapController.MapWorldMinZ) / MinimapController.MapWorldSpan;
                float uvSpan = ViewWorldSpan / MinimapController.MapWorldSpan;
                townMapRawImage.uvRect = new Rect(u0, v0, uvSpan, uvSpan);

                // Allow clicking directly on the map to place a waypoint
                EventTrigger trigger = townMapRawImage.GetComponent<EventTrigger>();
                if (trigger == null)
                {
                    trigger = townMapRawImage.gameObject.AddComponent<EventTrigger>();
                }
                EventTrigger.Entry clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                clickEntry.callback.AddListener(data => HandleMapClicked((PointerEventData)data));
                trigger.triggers.Add(clickEntry);
            }

            if (tabMapButton != null) tabMapButton.onClick.AddListener(() => SelectTab(0));
            if (tabJobsButton != null) tabJobsButton.onClick.AddListener(() => SelectTab(1));
            if (tabStatsButton != null) tabStatsButton.onClick.AddListener(() => SelectTab(2));
            BuildFeedbackTab();
            BuildMapLandmarkPinsAndFastTravel();
            InitMapProSystem();
            BuildActivityLayer();
            BuildStatsQuickActions();
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (languageButton != null)
            {
                languageButton.onClick.AddListener(() =>
                {
                    if (LocalizationService.Instance != null)
                    {
                        LocalizationService.Instance.ToggleLanguage();
                    }
                });
            }
            if (clearWaypointButton != null)
            {
                clearWaypointButton.onClick.AddListener(ClearCustomWaypoint);
            }
            if (cancelActiveJobButton != null)
            {
                cancelActiveJobButton.onClick.AddListener(() =>
                {
                    if (JobManager.Instance != null)
                    {
                        JobManager.Instance.CancelActiveJob(silent: false);
                        RefreshJobsTab();
                    }
                });
            }

            if (jobSelectButtons != null)
            {
                JobType[] types = { JobType.PizzaDelivery, JobType.Taxi, JobType.StreetCleanup, JobType.HousePainting };
                for (int i = 0; i < jobSelectButtons.Length && i < types.Length; i++)
                {
                    JobType captured = types[i];
                    if (jobSelectButtons[i] != null)
                    {
                        jobSelectButtons[i].onClick.AddListener(() => PinJobLocation(captured));
                    }
                }
            }

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnTogglePhonePressed += TogglePhone;
            }

            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            }

            SelectTab(0);
            RefreshAllTexts();

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnTogglePhonePressed -= TogglePhone;
            }
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleLanguageChanged(string _)
        {
            RefreshAllTexts();
        }

        public void TogglePhone()
        {
            if (IsOpen)
            {
                Close();
                return;
            }

            // Do not open phone over Main Menu, Pause Menu, active story dialogue, mission failure, or any other open modal
            if (MainMenuController.IsMenuActive) return;
            if (PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked) return;
            MissionManager mm = MissionManager.Instance;
            if (mm != null && (mm.IsDialoguePlaying || mm.IsFailed))
            {
                return;
            }

            Open();
        }

        public void OpenFeedbackTab(int board = FeedbackTabView.BoardIdeas)
        {
            if (!IsOpen) Open();
            SelectTab(3);
            _feedbackView?.SelectBoard(board);
        }

        public void OpenBugBoardTab() => OpenFeedbackTab(FeedbackTabView.BoardBugs);

        public void Open()
        {
            if (panelRoot == null) return;

            _cachedVehicles = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Include);
            _openedFrame = Time.frameCount;
            _isDraggingMap = false;
            _secondPointer = null;
            SortDestinations();
            RefreshAllTexts();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, true);
            }

            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(AnimateRoutine(opening: true));
        }

        public void Close()
        {
            if (panelRoot == null || !panelRoot.activeSelf) return;
            if (_activitySheet != null) _activitySheet.SetActive(false);
            if (_goalsSheet != null) _goalsSheet.SetActive(false);

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }

            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(AnimateRoutine(opening: false));
        }

        /// <summary>
        /// Adds a 4th "Öneri" tab next to the existing ones by cloning the Stats tab button,
        /// and re-spaces the tab row so it fits between the title and the language button.
        /// </summary>
        private void BuildFeedbackTab()
        {
            if (_feedbackView != null || panelRoot == null || tabStatsButton == null) return;

            GameObject clone = Instantiate(tabStatsButton.gameObject, tabStatsButton.transform.parent);
            clone.name = "Btn_Tab_Feedback";
            _tabFeedbackButton = clone.GetComponent<Button>();
            _tabFeedbackButton.onClick = new Button.ButtonClickedEvent();
            _tabFeedbackButton.onClick.AddListener(() => SelectTab(3));
            _tabFeedbackLabel = clone.GetComponentInChildren<Text>(true);

            Button[] row = { tabMapButton, tabJobsButton, tabStatsButton, _tabFeedbackButton };
            const float width = 138f;
            const float spacing = 146f;
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i] == null) continue;
                RectTransform rt = (RectTransform)row[i].transform;
                rt.sizeDelta = new Vector2(width, Mathf.Max(54f, rt.sizeDelta.y));
                rt.anchoredPosition = new Vector2((i - 1.5f) * spacing - 16f, rt.anchoredPosition.y);
                Text t = row[i].GetComponentInChildren<Text>(true);
                if (t != null)
                {
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 15;
                    t.resizeTextMaxSize = Mathf.Max(20, t.fontSize);
                }
            }

            if (languageButton != null)
            {
                RectTransform lrt = (RectTransform)languageButton.transform;
                lrt.sizeDelta = new Vector2(142f, Mathf.Max(54f, lrt.sizeDelta.y));
                lrt.anchoredPosition = new Vector2(-182f, lrt.anchoredPosition.y);
            }
            if (closeButton != null)
            {
                RectTransform crt = (RectTransform)closeButton.transform;
                crt.sizeDelta = new Vector2(146f, Mathf.Max(54f, crt.sizeDelta.y));
                crt.anchoredPosition = new Vector2(-24f, crt.anchoredPosition.y);
            }

            if (headerTitleText != null)
            {
                RectTransform hrt = headerTitleText.rectTransform;
                // Too low for two lines, so best fit keeps the title on one line under the awning.
                hrt.sizeDelta = new Vector2(Mathf.Min(hrt.sizeDelta.x, 260f), 34f);
                hrt.anchoredPosition = new Vector2(hrt.anchoredPosition.x, -30f);
                headerTitleText.verticalOverflow = VerticalWrapMode.Truncate;
                headerTitleText.resizeTextForBestFit = true;
                headerTitleText.resizeTextMinSize = 18;
                headerTitleText.resizeTextMaxSize = headerTitleText.fontSize;
            }

            Font font = tabStatsLabel != null ? tabStatsLabel.font : null;
            Image btnImg = tabStatsButton.GetComponent<Image>();
            _feedbackView = FeedbackTabView.Create(panelRoot.transform, font, btnImg != null ? btnImg.sprite : null);
        }

        public void SelectTab(int tabIdx)
        {
            _isDraggingMap = false;
            _secondPointer = null;
            _activeTabIndex = Mathf.Clamp(tabIdx, 0, _feedbackView != null ? 3 : 2);
            if (mapTabRoot != null) mapTabRoot.SetActive(_activeTabIndex == 0);
            if (jobsTabRoot != null) jobsTabRoot.SetActive(_activeTabIndex == 1);
            if (statsTabRoot != null) statsTabRoot.SetActive(_activeTabIndex == 2);
            if (_feedbackView != null) _feedbackView.gameObject.SetActive(_activeTabIndex == 3);

            SetTabButtonStyle(tabMapButton, _activeTabIndex == 0);
            SetTabButtonStyle(tabJobsButton, _activeTabIndex == 1);
            SetTabButtonStyle(tabStatsButton, _activeTabIndex == 2);
            SetTabButtonStyle(_tabFeedbackButton, _activeTabIndex == 3);

            RefreshAllTexts();
        }

        private static void SetTabButtonStyle(Button btn, bool selected)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = selected ? ActiveTabColor : InactiveTabColor;
            }
            Text lbl = btn.GetComponentInChildren<Text>(true);
            if (lbl != null)
            {
                lbl.color = selected ? OurWorldUiKit.InkDark : OurWorldUiKit.TextSecondary;
            }
            Transform borderTf = btn.transform.Find("HairlineBorder");
            if (borderTf != null)
            {
                Image borderImg = borderTf.GetComponent<Image>();
                if (borderImg != null) borderImg.color = selected ? Color.clear : OurWorldUiKit.BorderSubtle;
            }
            UiButtonFeedback fb = btn.GetComponent<UiButtonFeedback>();
            if (fb != null)
            {
                fb.Configure(btn, img);
            }
        }

        public void SetCustomWaypoint(Vector3 worldPos, string label = null)
        {
            Color col = OurWorldUiKit.AccentTeal;
            if (WorldGuideDirectory.TryFindNearestByPosition(worldPos, 28f, out GuidePlace matched))
            {
                col = WorldGuideDirectory.CategoryColor(matched.Category);
            }
            SetCustomWaypoint(worldPos, label, col);
        }

        public void SetCustomWaypoint(Vector3 worldPos, string label, Color accentColor)
        {
            HasCustomWaypoint = true;
            _customWaypointLabel = label ?? string.Empty;
            CustomWaypointColor = accentColor;
            CustomWaypointPosition = new Vector3(
                Mathf.Clamp(worldPos.x, OurWorldCartographicMap.WorldMinX + 10f, OurWorldCartographicMap.WorldMaxX - 10f),
                0.2f,
                Mathf.Clamp(worldPos.z, OurWorldCartographicMap.WorldMinZ + 10f, OurWorldCartographicMap.WorldMaxZ - 10f));

            if (!IsOpen && !string.IsNullOrEmpty(label) && PlayerModeController.Instance != null)
            {
                string fmt = LocalizationService.Tr("ui.phone.waypoint_set_named", "Hedef işaretlendi: {0}");
                PlayerModeController.Instance.RaiseStatusMessage(string.Format(fmt, label));
            }

            if (clearWaypointButton != null)
            {
                clearWaypointButton.interactable = true;
            }

            _nextQuickDirRefresh = 0f;
            OnCustomWaypointSet?.Invoke(CustomWaypointPosition, _customWaypointLabel);
        }

        public void ClearCustomWaypoint()
        {
            HasCustomWaypoint = false;
            _customWaypointLabel = string.Empty;
            CustomWaypointColor = OurWorldUiKit.AccentTeal;
            _selectedPlaceSummary = string.Empty;
            if (clearWaypointButton != null)
            {
                clearWaypointButton.interactable = false;
            }
            _nextQuickDirRefresh = 0f;
            OnCustomWaypointCleared?.Invoke();
        }

        private void PinJobLocation(JobType type)
        {
            if (JobManager.Instance == null) return;
            Vector3 pos = JobManager.Instance.GetJobBoardPosition(type);
            string jobTitle = GetJobTitle(type);
            SetCustomWaypoint(pos, jobTitle);
            Close();
        }

        private void HandleMapClicked(PointerEventData eventData)
        {
            if (mapViewportRect == null || eventData == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    mapViewportRect, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                Rect r = mapViewportRect.rect;
                if (r.width <= 1f || r.height <= 1f) return;

                float nx = Mathf.Clamp01((local.x - r.xMin) / r.width);
                float ny = Mathf.Clamp01((local.y - r.yMin) / r.height);
                float wx = ViewWorldMinX + nx * ViewWorldSpan;
                float wz = ViewWorldMinZ + ny * ViewWorldSpan;
                SetCustomWaypoint(new Vector3(wx, 0.2f, wz));
            }
        }

        private Vector2 WorldToViewportAnchored(Vector3 worldPos, string markerDebugName = null)
        {
            if (_mapProBuilt)
            {
                return WorldToMapProViewportAnchored(worldPos);
            }
            if (mapViewportRect == null) return Vector2.zero;
            Rect r = mapViewportRect.rect;
            float rawNx = (worldPos.x - ViewWorldMinX) / ViewWorldSpan;
            float rawNy = (worldPos.z - ViewWorldMinZ) / ViewWorldSpan;
            float nx = Mathf.Clamp(rawNx, 0.04f, 0.96f);
            float ny = Mathf.Clamp(rawNy, 0.04f, 0.96f);
            return new Vector2((nx - 0.5f) * r.width, (ny - 0.5f) * r.height);
        }

        private void Update()
        {
            // Auto-clear custom waypoint when player arrives within 8.5 m
            if (HasCustomWaypoint && PlayerModeController.Instance != null)
            {
                Vector3 diff = PlayerModeController.Instance.ActiveWorldPosition - CustomWaypointPosition;
                diff.y = 0f;
                if (diff.sqrMagnitude <= 72f)
                {
                    ClearCustomWaypoint();
                }
            }

            if (!IsOpen) return;

            if (Time.frameCount != _openedFrame && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (_activeTabIndex == 0)
            {
                UpdateMapMarkers();
            }
            else if (_activeTabIndex == 2)
            {
                RefreshStatsTab();
            }
        }

        private void UpdateMapMarkers()
        {
            TickMapProFrame();
            UpdateActivityPins();
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mapPlayerArrow != null)
            {
                mapPlayerArrow.anchoredPosition = WorldToViewportAnchored(mode.ActiveWorldPosition);
                float yaw = 0f;
                if (mode.IsDriving && mode.CurrentVehicle != null)
                {
                    yaw = mode.CurrentVehicle.transform.eulerAngles.y;
                }
                else if (mode.FootController != null)
                {
                    yaw = mode.FootController.transform.eulerAngles.y;
                }
                mapPlayerArrow.localEulerAngles = new Vector3(0f, 0f, -yaw);
            }

            if (mapGasStationMarker != null)
            {
                mapGasStationMarker.anchoredPosition = WorldToViewportAnchored(_resolvedGasStationPos, "FuelPump");
            }

            if (JobManager.Instance != null && mapJobMarkers != null)
            {
                JobType[] types = { JobType.PizzaDelivery, JobType.Taxi, JobType.StreetCleanup, JobType.HousePainting };
                for (int i = 0; i < mapJobMarkers.Length && i < types.Length; i++)
                {
                    if (mapJobMarkers[i] == null) continue;
                    Vector3 jPos = JobManager.Instance.GetJobBoardPosition(types[i]);
                    mapJobMarkers[i].anchoredPosition = WorldToViewportAnchored(jPos);
                }
            }

            if (_cachedVehicles == null || _cachedVehicles.Length == 0)
            {
                _cachedVehicles = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Include);
            }

            if (mapCarMarkers != null && mapCarMarkers.Length > 0)
            {
                // Dynamically expand marker pool so every drivable car across the entire expanded map is visible!
                if (_cachedVehicles != null && _cachedVehicles.Length > mapCarMarkers.Length && mapCarMarkers[0] != null)
                {
                    RectTransform template = mapCarMarkers[0];
                    RectTransform[] expanded = new RectTransform[_cachedVehicles.Length];
                    for (int i = 0; i < mapCarMarkers.Length; i++) expanded[i] = mapCarMarkers[i];
                    for (int i = mapCarMarkers.Length; i < expanded.Length; i++)
                    {
                        RectTransform clone = Instantiate(template, template.parent);
                        clone.name = $"MapCarMarker_{i + 1:00}";
                        expanded[i] = clone;
                    }
                    mapCarMarkers = expanded;
                }

                for (int i = 0; i < mapCarMarkers.Length; i++)
                {
                    RectTransform marker = mapCarMarkers[i];
                    if (marker == null) continue;

                    if (_showCarsOnMap && _cachedVehicles != null && i < _cachedVehicles.Length && _cachedVehicles[i] != null && _cachedVehicles[i].gameObject.activeInHierarchy)
                    {
                        if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);
                        marker.anchoredPosition = WorldToViewportAnchored(_cachedVehicles[i].transform.position);
                    }
                    else if (marker.gameObject.activeSelf)
                    {
                        marker.gameObject.SetActive(false);
                    }
                }
            }

            if (mapWaypointMarker != null)
            {
                if (ObjectiveWaypointIndicator.TryGetActiveNavigationTarget(out Vector3 wpWorld, out _))
                {
                    if (!mapWaypointMarker.gameObject.activeSelf) mapWaypointMarker.gameObject.SetActive(true);
                    mapWaypointMarker.anchoredPosition = WorldToViewportAnchored(wpWorld);
                    float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.12f;
                    mapWaypointMarker.localScale = new Vector3(pulse, pulse, 1f);
                }
                else if (mapWaypointMarker.gameObject.activeSelf)
                {
                    mapWaypointMarker.gameObject.SetActive(false);
                }
            }

            if (clearWaypointButton != null)
            {
                clearWaypointButton.interactable = HasCustomWaypoint;
            }
            if (_fastTravelBtn != null)
            {
                _fastTravelBtn.interactable = true;      // without a pin it says what to do
            }
            for (int i = 0; i < _mapLandmarkPins.Count; i++)
            {
                var pin = _mapLandmarkPins[i];
                if (pin.rt != null) pin.rt.anchoredPosition = WorldToViewportAnchored(pin.pos);
            }

            if (_mapChainMissionPin != null)
            {
                if (KuzeyyakaStoryChainController.TryGetAvailableMissionMarker(
                        out Vector3 mPos, out _, out _, out _, out _, out int mReward))
                {
                    if (!_mapChainMissionPin.gameObject.activeSelf) _mapChainMissionPin.gameObject.SetActive(true);
                    _mapChainMissionPin.anchoredPosition = WorldToViewportAnchored(mPos);
                    if (_mapChainMissionPinLabel != null)
                    {
                        bool en = LocalizationService.IsEnglish;
                        _mapChainMissionPinLabel.text = en ? $"Mission  +{mReward} ₺" : $"Görev  +{mReward} ₺";
                    }
                    float s = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.08f;
                    _mapChainMissionPin.localScale = new Vector3(s, s, 1f);
                }
                else if (_mapChainMissionPin.gameObject.activeSelf)
                {
                    _mapChainMissionPin.gameObject.SetActive(false);
                }
            }
            if (_mapProBuilt) UpdateMapProDecluttering();
        }

        private void BuildMapLandmarkPinsAndFastTravel()
        {
            if (mapViewportRect == null || mapTabRoot == null) return;
            OurWorldUiKit.EnsureInitialized();

            // Clickable landmark badges directly on the Phone Map (covers all runtime-added regions!)
            (string tr, string en, Vector3 pos, Color col)[] landmarks =
            {
                ("Kuzey Plaza AVM",  "Kuzey Plaza Mall",   new Vector3(-116f, 0.2f, -58f), new Color(0.97f, 0.75f, 0.24f)),
                ("Oto Galeri", "Auto Gallery", new Vector3(-115f, 0.2f,  56f), new Color(0.24f, 0.90f, 0.84f)),
                ("Aydos Çiftliği", "Aydos Farm", new Vector3( 182f, 0.2f,   0f), new Color(0.32f, 0.80f, 0.44f)),
                ("Gölet",      "Lake Pier",    new Vector3(-164f, 0.2f,   0f), new Color(0.22f, 0.76f, 0.96f)),
                ("Saat Kulesi","Clock Tower",  new Vector3(   0f, 0.2f, 136f), new Color(0.96f, 0.56f, 0.28f)),
                ("Havadis Sk.","Havadis St.",  new Vector3( -16f, 0.2f, 186f), new Color(0.14f, 0.78f, 0.70f)),
                ("Kadife Sk.", "Kadife St.",   new Vector3( -12f, 0.2f,-186f), new Color(0.14f, 0.78f, 0.70f)),
                ("4v4 Arena",  "4v4 Arena",    new Vector3(  96f, 0.2f,-206f), new Color(0.96f, 0.44f, 0.20f)),
                ("Spor",       "Sports",       new Vector3( -14f, 0.2f, -29f), new Color(0.92f, 0.44f, 0.36f)),
                ("Evim No:48", "Home No:48",   new Vector3( -62f, 0.2f,   4f), new Color(0.82f, 0.88f, 0.96f)),
                ("Kent Meyd.", "City Square",  new Vector3( 172f, 0.2f, 184f), new Color(0.26f, 0.72f, 0.98f)),
                ("Ada Raylı Hattı",   "Ada Raylı Hattı",     new Vector3(  -6f, 0.2f, 266f), new Color(0.95f, 0.30f, 0.32f)),
                ("Zeytinlik",  "Zeytinlik",    new Vector3(-174f, 0.2f, 188f), new Color(0.32f, 0.86f, 0.56f)),
                ("Semt Pazarı","Bazaar",       new Vector3(-176f, 0.2f,-174f), new Color(0.98f, 0.64f, 0.22f)),
                ("Defne","Defne",  new Vector3( -52f, 0.2f,-268f), new Color(0.72f, 0.56f, 0.96f)),
                ("Çamtepe Kale", "Fener Castle", new Vector3( 236f, 0.2f,-138f), new Color(0.92f, 0.80f, 0.42f)),
                ("Cezaevi",    "Prison",       new Vector3( 166f, 0.2f, -96f), new Color(0.92f, 0.28f, 0.26f)),
                // Car services — always visible so a damaged car is never a scavenger hunt
                ("Oto Servis", "Auto Service", new Vector3( 133f, 0.2f,  32f), new Color(0.98f, 0.56f, 0.20f)),
                ("ATM",     "ATM",       new Vector3(  10.8f, 0.2f,  4.2f),     new Color(0.40f, 0.86f, 0.46f)),
                ("Yıkama",  "Car Wash",  CarWashStationController.StationWorldPos, new Color(0.36f, 0.78f, 0.98f)),
                ("Vale",    "Valet",     ValetParkingJob.StandPosition,           new Color(0.98f, 0.84f, 0.30f)),
                // Outer Sultanbeyli Expansion districts (Çevre Yolu)
                ("Fener Seyir","Lookout", OuterIslandExpansion.AydosLookoutCenter + new Vector3(24f, 0.2f, 14f), new Color(0.28f, 0.86f, 0.48f)),
                ("Drift Pisti","Drift Track", OuterIslandExpansion.SanayiDriftCenter + new Vector3(-16f, 0.2f, 24f), new Color(0.96f, 0.34f, 0.26f)),
                ("Araba Pisti","Car Circuit", KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn, new Color(0.98f, 0.78f, 0.24f)),
                ("Motor Pisti","Bike Track", KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn, new Color(0.22f, 0.90f, 0.84f)),
                ("Mercan Koyu",    "Marina",  OuterIslandExpansion.PasakoyMarinaCenter + new Vector3(-20f, 0.2f, -28f), new Color(0.22f, 0.82f, 0.96f)),
                ("Fuar Alanı", "Fairground", OuterIslandExpansion.YavuzFairCenter + new Vector3(34f, 0.2f, -32f), new Color(0.98f, 0.68f, 0.22f)),
                // Istanbul Side Expansion (West of Sultanbeyli across Bosphorus Bridge)
                ("Göksu Köp.", "Göksu Bridge", new Vector3(-548f, 0.2f, 0f), new Color(0.32f, 0.76f, 1.00f)),
                ("Fener Adacığı", "Maiden Twr", new Vector3(-548f, 0.2f, -170f), new Color(0.98f, 0.78f, 0.34f)),
                ("Yelkenli",    "Yelkenli",   new Vector3(-530f, 0.2f,  204f), new Color(0.94f, 0.56f, 0.24f)),
                ("Gözcü",     "Gözcü",    new Vector3(-855f, 0.2f,  195f), new Color(0.92f, 0.36f, 0.36f)),
                ("Eski Meydan","Eski Meydan", new Vector3(-855f, 0.2f, -195f), new Color(0.36f, 0.88f, 0.76f)),
                ("Moda",       "Kumsal Pier", new Vector3(-552f, 0.2f,  270f), new Color(0.46f, 0.88f, 0.62f)),
                ("Martı Limanı",   "Martı Limanı",  new Vector3(-798f, 0.2f,  100f), new Color(0.90f, 0.92f, 0.96f)),
                ("Kemerli Çarşı","Gr. Bazaar",new Vector3(-932f, 0.2f, -195f), new Color(0.98f, 0.62f, 0.22f))
            };

            for (int i = 0; i < landmarks.Length; i++)
            {
                var lm = landmarks[i];
                GuideCategory cat = WorldGuideDirectory.ClassifyLandmark(lm.tr);
                Color catColor = WorldGuideDirectory.CategoryColor(cat);
                RectTransform prt = CreateMapPin($"MapLandmarkPin_{i}", mapViewportRect, LandmarkLooks[i].icon, catColor, 44f, () =>
                {
                    SelectMapPlace(lm.pos, LocalizationService.IsEnglish ? lm.en : lm.tr, catColor);
                    FocusMapOnWorldPoint(lm.pos, zoom: 2.0f);
                    GameFeelAudio.PlayUiClick();
                });
                Text pinLbl = CreateMapPinLabel(prt, lm.tr);
                pinLbl.color = Color.white;
                _mapLandmarkPins.Add((prt, pinLbl, lm.tr, lm.en, lm.pos));
                _landmarkColors.Add(catColor);
                _landmarkCategories.Add(cat);
            }

            // Live clickable Sultanbeyli GTA Mission Contact Pin on the Map!
            Button missionPinBtn = OurWorldUiKit.CreatePillButton(
                "MapPin_SultanbeyliMission",
                mapViewportRect,
                "Görev",
                17,
                new Color(0.24f, 0.16f, 0.04f, 0.96f),
                OurWorldUiKit.AccentGold,
                OurWorldUiKit.AccentGold,
                out _mapChainMissionPinLabel,
                () =>
                {
                    if (KuzeyyakaStoryChainController.TryGetAvailableMissionMarker(
                            out Vector3 mPos, out string mTr, out string mEn, out _, out _, out _))
                    {
                        SetCustomWaypoint(mPos, LocalizationService.IsEnglish ? mEn : mTr);
                        GameFeelAudio.PlayUiClick();
                        Close();
                    }
                });
            _mapChainMissionPin = (RectTransform)missionPinBtn.transform;
            _mapChainMissionPin.anchorMin = new Vector2(0.5f, 0.5f);
            _mapChainMissionPin.anchorMax = new Vector2(0.5f, 0.5f);
            _mapChainMissionPin.pivot = new Vector2(0.5f, 0.5f);
            _mapChainMissionPin.sizeDelta = new Vector2(196f, 42f);
            _mapChainMissionPin.pivot = new Vector2(.5f, -.75f); // floats above its spot, clear of the player arrow
            UiArt.AddTabIcon(missionPinBtn, _mapChainMissionPinLabel, OurWorldIconId.UiStory, 34f);
            _mapChainMissionPin.SetAsLastSibling();
            _mapChainMissionPin.gameObject.SetActive(false);

            // Reframe MapViewportFrame cleanly BETWEEN Top ActivityMapBar (52px) and Bottom MapTravelValetBar (54px) -> ZERO overlap!
            if (mapViewportRect != null && mapViewportRect.parent is RectTransform mapFrameRt && mapFrameRt.name == "MapViewportFrame")
            {
                mapFrameRt.anchorMin = new Vector2(0f, 0f);
                mapFrameRt.anchorMax = new Vector2(0f, 1f);
                mapFrameRt.pivot = new Vector2(0f, 0.5f);
                mapFrameRt.offsetMin = new Vector2(8f, 66f);
                mapFrameRt.offsetMax = new Vector2(700f, -64f);

                mapViewportRect.anchorMin = Vector2.zero;
                mapViewportRect.anchorMax = Vector2.one;
                mapViewportRect.pivot = new Vector2(0.5f, 0.5f);
                mapViewportRect.offsetMin = new Vector2(8f, 8f);
                mapViewportRect.offsetMax = new Vector2(-8f, -8f);
            }

            // Bottom utility bar on Map tab: sits cleanly OUTSIDE & BELOW MapViewportFrame (zero overlap with ScaleBadge or ZoomControls!)
            GameObject actionBar = new GameObject("MapTravelValetBar", typeof(RectTransform));
            actionBar.transform.SetParent(mapTabRoot.transform, false);
            RectTransform art = (RectTransform)actionBar.transform;
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(0f, 0f);
            art.pivot = new Vector2(0f, 0f);
            art.anchoredPosition = new Vector2(8f, 4f);
            art.sizeDelta = new Vector2(692f, 54f);

            HorizontalLayoutGroup hlg = actionBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _fastTravelBtn = OurWorldUiKit.CreatePillButton("Btn_FastTravelTaxi", actionBar.transform,
                LocalizationService.IsEnglish ? "Free Teleport" : "Ücretsiz Işınlan", 17, OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear,
                out _fastTravelLabel, HandleFastTravelToWaypoint);

            _callCarBtn = OurWorldUiKit.CreatePillButton("Btn_CallMyCar", actionBar.transform,
                "Arabamı Çağır · Vale (15 ₺)", 17, OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle,
                out _callCarLabel, HandleCallPersonalCar);

            Button hubMapBtn = OurWorldUiKit.CreatePillButton("Btn_OpenWorldHubMap", actionBar.transform,
                LocalizationService.IsEnglish ? "Open World Hub" : "Şehir Merkezi", 17,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                {
                    Close();
                    OpenWorldSandboxHubPanel.OpenToTab(0);
                });
            UiArt.AddTabIcon(hubMapBtn, hubMapBtn.GetComponentInChildren<Text>(), OurWorldIconId.UiCompass);
            UiArt.AddTabIcon(_fastTravelBtn, _fastTravelLabel, OurWorldIconId.UiGps);
            UiArt.AddTabIcon(_callCarBtn, _callCarLabel, OurWorldIconId.CarSedan);
        }

        private void BuildStatsQuickActions()
        {
            if (statsTabRoot == null) return;
            OurWorldUiKit.EnsureInitialized();

            LayOutStatCards();

            // 2-Row x 3-Column Mobile-Ergonomic Grid (each button ~358x62px -> ZERO squished text!)
            GameObject grid = new GameObject("StatsQuickActionsBar", typeof(RectTransform));
            grid.transform.SetParent(statsTabRoot.transform, false);
            RectTransform brt = (RectTransform)grid.transform;
            brt.anchorMin = new Vector2(0.5f, 0f);
            brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 10f);
            brt.sizeDelta = new Vector2(1180f, 212f);

            VerticalLayoutGroup vlg = grid.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            Transform row1 = CreateStatsActionRow("StatsActionRow_1", grid.transform);
            Transform row2 = CreateStatsActionRow("StatsActionRow_2", grid.transform);

            OurWorldUiKit.CreatePillButton("Btn_OpenDailyQuests", row1,
                "Günlük Görevler", 21, OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear,
                out _statsDailyBtnLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    Close();
                    DailyQuestsOverlay.EnsureInstance().Show(0);
                });

            OurWorldUiKit.CreatePillButton("Btn_OpenStyleStudio", row1,
                "Stil", 21, OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentTeal,
                out _statsStyleBtnLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    Close();
                    BarberAndStylePanel.Instance?.Show();
                });

            OurWorldUiKit.CreatePillButton("Btn_LaunchCh78Story", row1,
                LocalizationService.IsEnglish ? "All Missions" : "Tüm Görevler", 21,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentCoral,
                out _statsCh78BtnLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    Close();
                    MissionHubPanel.OpenToTab(0);
                });

            BuildMissionHubBannerOnJobsTab();

            OurWorldUiKit.CreatePillButton("Btn_OpenSandboxHubStats", row2,
                LocalizationService.IsEnglish ? "City Guide" : "Şehir Rehberi", 21,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentTeal, out _, () =>
                {
                    Close();
                    OpenWorldSandboxHubPanel.OpenToTab(0);
                });

            OurWorldUiKit.CreatePillButton("Btn_OpenCloudBackup", row2,
                LocalizationService.IsEnglish ? "Cloud Backup" : "Bulut Yedek", 21,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentSky, out _statsCloudBtnLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    Close();
                    CloudBackupOverlay.EnsureInstance().Open();
                });

            OurWorldUiKit.CreatePillButton("Btn_OpenVipStoreStats", row2,
                LocalizationService.IsEnglish ? "Store" : "Mağaza", 21,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    Close();
                    PremiumStorePanel.OpenStore();
                });
            foreach ((string name, OurWorldIconId icon) in new[] { ("Btn_OpenDailyQuests", OurWorldIconId.UiCalendar), ("Btn_OpenStyleStudio", OurWorldIconId.StyleSunglasses), ("Btn_LaunchCh78Story", OurWorldIconId.UiStory), ("Btn_OpenSandboxHubStats", OurWorldIconId.UiCompass), ("Btn_OpenCloudBackup", OurWorldIconId.UiCloud), ("Btn_OpenVipStoreStats", OurWorldIconId.UiCrown) })
            {
                Transform b = row1.Find(name) != null ? row1.Find(name) : row2.Find(name);
                UiArt.AddTabIcon(b.GetComponent<Button>(), b.GetComponentInChildren<Text>(), icon, 66f);
            }
        }

        private void BuildMissionHubBannerOnJobsTab()
        {
            if (jobsTabRoot == null || jobsTabRoot.transform.Find("Btn_OpenMissionHubFromJobs") != null) return;
            Button hubBtn = OurWorldUiKit.CreatePillButton(
                "Btn_OpenMissionHubFromJobs",
                jobsTabRoot.transform,
                LocalizationService.IsEnglish
                    ? "Story Missions"
                    : "Hikâye Görevleri",
                23,
                OurWorldUiKit.AccentGold,
                OurWorldUiKit.InkDark,
                Color.clear,
                out _,
                () =>
                {
                    GameFeelAudio.PlayUiClick();
                    Close();
                    MissionHubPanel.OpenToTab(0);
                });
            RectTransform rt = (RectTransform)hubBtn.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 26f);
            rt.sizeDelta = new Vector2(520f, 88f);
            UiArt.AddTabIcon(hubBtn, hubBtn.GetComponentInChildren<Text>(), OurWorldIconId.UiStory, 70f);
            LayOutJobCards();
        }

        private static Transform CreateStatsActionRow(string name, Transform parent)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row.transform;
        }

        private void HandleLaunchChapterSevenEight()
        {
            MissionManager mm = MissionManager.Instance;
            if (mm == null) return;

            string[] ch78Ids =
            {
                "m27_karanlik_teklif",
                "m28_bosna_baskini",
                "m29_geceyarisi_m5",
                "m30_mimarsinan_sifresi",
                "m31_aydos_kusatmasi",
                "m32_sultanbeyli_efsanesi"
            };

            string targetId = ch78Ids[0];
            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (save != null && save.completedMissionIds != null)
            {
                for (int i = 0; i < ch78Ids.Length; i++)
                {
                    if (!save.completedMissionIds.Contains(ch78Ids[i]))
                    {
                        targetId = ch78Ids[i];
                        break;
                    }
                }
            }

            if (mm.JumpToMissionById(targetId))
            {
                GameFeelAudio.PlayMilestoneFanfare();
                Close();
                bool isEn = LocalizationService.IsEnglish;
                string title = mm.ActiveMission != null ? LocalizationService.Tr(mm.ActiveMission.titleKey) : (isEn ? "Shadow over Çamtepe" : "Çamtepe'nin Gölgesi");
                PlayerModeController.Instance?.RaiseStatusMessage(isEn
                    ? $"🔥 Story Campaign Started: {title}! Follow the objective beacon!"
                    : $"🔥 Yeni Hikâye Başlatıldı: {title}! Haritadaki hedef ışığını takip et!");
            }
        }

        public static bool TryValidateFastTravel(Vector3 wanted, out string errorMessage, out bool isDriving, out Vector3 safeDest)
        {
            errorMessage = string.Empty;
            isDriving = false;
            safeDest = wanted;

            PlayerModeController mode = PlayerModeController.Instance;
            bool isEn = LocalizationService.IsEnglish;
            if (mode == null || mode.FootController == null)
            {
                errorMessage = isEn ? "Player is not ready yet." : "Oyuncu henüz hazır değil.";
                return false;
            }

            if (PrisonSystem.IsPlayerInPrison)
            {
                errorMessage = isEn
                    ? "You are in prison! Pay bail or finish community service first."
                    : "Cezaevindesin! Önce kefalet öde veya toplum hizmetini tamamla.";
                return false;
            }

            if (PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsWanted)
            {
                errorMessage = isEn
                    ? "Cannot fast travel while Police are chasing you! Shake the chase first."
                    : "Polis peşindeyken ışınlanamazsın! Önce izini kaybettir.";
                return false;
            }

            if (PlayerShoppingCart.HasActiveItems)
            {
                errorMessage = isEn
                    ? "Pay at the register or return unpaid items before fast travelling!"
                    : "Işınlanmadan önce elindeki ürünleri kasada öde veya stanta bırak!";
                return false;
            }

            if ((mode.CurrentMode != ControlMode.OnFoot && mode.CurrentMode != ControlMode.Driving) ||
                MosquePrayerInteractable.IsPlayerPraying ||
                PlayerActionAnimator.IsBusyOn(mode))
            {
                errorMessage = isEn
                    ? "Finish your current activity (stand up / exit sport or bike) before fast travelling!"
                    : "Işınlanmadan önce mevcut aktiviteyi bitir (kalk, bisikletten veya maçtan çık)!";
                return false;
            }

            isDriving = mode.IsDriving && mode.CurrentVehicle != null;
            if (!TryResolveSafeLandingPosition(wanted, isDriving, out safeDest))
            {
                errorMessage = isEn
                    ? "Cannot land safely there. Pick a road or open spot nearby."
                    : "Oraya güvenli iniş yapılamıyor. Yakınındaki açık bir yola dokun.";
                return false;
            }

            return true;
        }

        /// <summary>The menu must not be a way out of a chase or out of a shop with unpaid goods; the phone map refuses the same.</summary>
        public static bool MenuTeleportRefused(out string why)
        {
            bool en = LocalizationService.IsEnglish;
            why = PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsWanted
                ? (en ? "Cannot fast travel while Police are chasing you! Shake the chase first." : "Polis peşindeyken ışınlanamazsın! Önce izini kaybettir.")
                : PlayerShoppingCart.HasActiveItems
                    ? (en ? "Pay at the register or return unpaid items before fast travelling!" : "Işınlanmadan önce elindeki ürünleri kasada öde veya stanta bırak!")
                    : null;
            return why != null;
        }

        private static void CleanupActivitiesBeforeFastTravel(PlayerModeController mode)
        {
            CarryableProp.DropHeldPropIfAny();
            StreetCatController.CancelActivePet();
            if (MosquePrayerInteractable.IsPlayerPraying)
                MosquePrayerInteractable.CancelActivePrayerIfAny();
            if (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing)
                OurWorld.Fishing.FishingSession.Instance.StopFishing();
            if (LakeBoatingManager.Instance != null && LakeBoatingManager.Instance.IsBoating)
                LakeBoatingManager.Instance.AbandonBoatForTeleport();
            if (OurWorld.Fishing.FishingSkiff.Instance != null && OurWorld.Fishing.FishingSkiff.Instance.Aboard)
                OurWorld.Fishing.FishingSkiff.Instance.AbandonForTeleport();
            if (NavalFleetManager.Instance != null && NavalFleetManager.Instance.IsPiloting)
                NavalFleetManager.Instance.AbandonVesselForTeleport();
            if (TableTennisMiniGame.Instance != null && TableTennisMiniGame.Instance.IsPlaying)
                TableTennisMiniGame.Instance.ExitMatch(restorePlayer: false);
            if (IslandBusSystem.Instance != null && IslandBusSystem.Instance.IsPlayerOnBus)
                IslandBusSystem.Instance.LeaveBusForTeleport();
            if (StreetGigPanel.Instance != null && StreetGigPanel.Instance.IsOpen)
                StreetGigPanel.Instance.QuitIfOpen();
            if (OurWorld.Diving.DiveSystem.Instance != null && OurWorld.Diving.DiveSystem.Instance.IsDiving)
                OurWorld.Diving.DiveSystem.Instance.AbortForTeleport();
            if (StreetSportsManager.Instance != null &&
                (StreetSportsManager.Instance.State == StreetMatchState.Playing || StreetSportsManager.Instance.State == StreetMatchState.PenaltyKick))
                StreetSportsManager.Instance.CancelActiveMatch(string.Empty);
            if (AutoDealershipManager.Instance != null && (AutoDealershipManager.Instance.IsOpen || AutoDealershipManager.Instance.IsInTestDrive))
                AutoDealershipManager.Instance.AbortForTeleport();
            if (MallFittingRoomSystem.Instance != null && MallFittingRoomSystem.Instance.IsFittingActive)
                MallFittingRoomSystem.Instance.AbortForTeleport();
            if (MallFoodCourtDiningSystem.Instance != null)
                MallFoodCourtDiningSystem.Instance.AbortForTeleport();
        }

        public static void ExecuteFastTravelLanding(Vector3 safeDest, Vector3 rawWanted, float? yaw, bool isDriving)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.FootController == null) return;

            CleanupActivitiesBeforeFastTravel(mode);

            if (isDriving && mode.IsDriving && mode.CurrentVehicle != null)
            {
                Quaternion rot = yaw.HasValue ? Quaternion.Euler(0f, yaw.Value, 0f) : mode.CurrentVehicle.transform.rotation;
                Vector3 clearDest = SedanVehicleController.FindClearSpot(mode.CurrentVehicle, safeDest, rot);
                mode.CurrentVehicle.TeleportAndReset(clearDest, rot);
            }
            else
            {
                if (mode.CurrentMode != ControlMode.OnFoot) mode.SetOnFootMode(snapCamera: false);
                Quaternion rot = yaw.HasValue ? Quaternion.Euler(0f, yaw.Value, 0f) : mode.FootController.transform.rotation;
                mode.FootController.TeleportTo(safeDest, rot);
                mode.FootController.SetMovementEnabled(!mode.IsModalLocked);
                mode.StartCoroutine(StepOutOfWalls(mode, rawWanted));
            }

            Instance?.ClearCustomWaypoint();
        }

        private void HandleFastTravelToWaypoint()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            bool isEn = LocalizationService.IsEnglish;
            if (mode == null || mode.FootController == null) return;

            Vector3 wanted = CustomWaypointPosition;
            string destLabel = _customWaypointLabel;
            if (!HasCustomWaypoint)
            {
                if (!ObjectiveWaypointIndicator.TryGetActiveNavigationTarget(out wanted, out _))
                {
                    GameFeelAudio.PlayUiClick();
                    mode.RaiseStatusMessage(isEn ? "Tap the map first to choose your destination!" : "Önce haritada gitmek istediğin yere dokun!");
                    return;
                }
                destLabel = isEn ? "Active Objective" : "Aktif Hedef";
            }

            if (string.IsNullOrWhiteSpace(destLabel))
            {
                destLabel = isEn ? "Map Pin" : "Harita İşareti";
            }

            GameFeelAudio.PlayUiClick();
            if (!TryValidateFastTravel(wanted, out string err, out bool isDriving, out Vector3 safeDest))
            {
                mode.RaiseStatusMessage(err);
                return;
            }

            ExecuteFastTravelLanding(safeDest, wanted, null, isDriving);
            GameFeelAudio.PlayCoinChime();
            mode.RaiseStatusMessage(isEn ? $"Teleported to {destLabel}" : $"Işınlandın: {destLabel}");
            AnalyticsService.LogEvent("fast_travel_teleport", ("method", "free"), ("destination", destLabel));
            Close();
        }

        private static bool TryResolveSafeLandingPosition(Vector3 rawTarget, bool forVehicle, out Vector3 safePos)
        {
            float minX = OurWorldCartographicMap.WorldMinX + 18f;
            float maxX = OurWorldCartographicMap.WorldMaxX - 18f;
            float minZ = OurWorldCartographicMap.WorldMinZ + 18f;
            float maxZ = OurWorldCartographicMap.WorldMaxZ - 18f;
            Vector3 probe = new Vector3(Mathf.Clamp(rawTarget.x, minX, maxX), 0.25f, Mathf.Clamp(rawTarget.z, minZ, maxZ));

            // Snap well-known enclosed/water footprints safely to their open entrances
            if (probe.x <= -166f && probe.x >= -226f && probe.z >= -46f && probe.z <= 46f)
            {
                probe = new Vector3(-163.5f, 0.22f, 0f); // Sultanbeyli Lake Pier
            }
            else if (probe.x >= -430f && probe.x <= -358f && probe.z >= -416f && probe.z <= -372f)
            {
                probe = new Vector3(-394f, 0.32f, -368f); // Paşaköy Marina Boardwalk
            }
            else if (probe.x >= -746f && probe.x <= -574f && probe.z >= -442f && probe.z <= 442f)
            {
                // Bosphorus Strait: if targeting the Bosphorus Bridge (|Z| < 18), land on the bridge deck; else snap to nearest shore!
                if (Mathf.Abs(probe.z) < 18f)
                {
                    probe = new Vector3(probe.x, WestShoreIslandExpansion.BridgeRoadY(probe.x, out _) + .1f, 3.4f);
                }
                else
                {
                    float shoreX = probe.x > -660f ? -552f : -772f;
                    probe = new Vector3(shoreX, 0.22f, Mathf.Clamp(probe.z, -260f, 285f));
                }
            }
            else if (probe.x >= -135f && probe.x <= -97f && probe.z >= -52f && probe.z <= -16f)
            {
                probe = new Vector3(-116f, 0.22f, -58f); // Hamidiye Atlas AVM Entrance Plaza
            }
            else if (probe.x >= -129f && probe.x <= -101f && probe.z >= 59f && probe.z <= 82f)
            {
                probe = new Vector3(-115f, 0.25f, 54.5f); // Hamidiye Oto Galeri Delivery Bay
            }
            else if (probe.x >= 62f && probe.x <= 130f && probe.z >= -270f && probe.z <= -211f)
            {
                probe = new Vector3(96f, 0.22f, -206f); // 4v4 Tactical Arena Entrance Plaza
            }
            else if (probe.x >= 244f && probe.x <= 284f && probe.z >= -138f && probe.z <= -98f)
            {
                probe = new Vector3(236f, 0.22f, -138f); // Historic Aydos Castle Trailhead
            }

            bool onBridge = probe.x >= -769f && probe.x <= -551f && Mathf.Abs(probe.z) < 7f;
            float[] radii = { 0f, 3.2f, 6.5f, 10.5f, 16f, 22f, 29f, 37f, 46f, 58f };
            for (int rIdx = 0; rIdx < radii.Length; rIdx++)
            {
                float rad = radii[rIdx];
                int samples = rad <= 0.1f ? 1 : rad < 12f ? 8 : 16;
                for (int s = 0; s < samples; s++)
                {
                    float ang = (s / (float)samples) * Mathf.PI * 2f;
                    Vector3 cand = new Vector3(
                        Mathf.Clamp(probe.x + Mathf.Cos(ang) * rad, minX, maxX),
                        probe.y,
                        Mathf.Clamp(probe.z + Mathf.Sin(ang) * rad, minZ, maxZ));

                    // Skip water interiors (Sultanbeyli Lake, Paşaköy Cove, Bosphorus outside bridge)
                    if (cand.x <= -166f && cand.x >= -226f && cand.z >= -46f && cand.z <= 46f) continue;
                    if (cand.x >= -430f && cand.x <= -358f && cand.z >= -416f && cand.z <= -372f) continue;
                    if (!onBridge && cand.x >= -746f && cand.x <= -574f && cand.z >= -442f && cand.z <= 442f) continue;

                    if (!onBridge && WaterZone.TrySampleWater(new Vector3(cand.x, 0f, cand.z), out _, out _)) continue;

                    // Raycast down from sky skipping dynamic/static vehicles, people, and canopies so cars never land on rooftops or other cars!
                    float deckY = WestShoreIslandExpansion.BridgeRoadY(cand.x, out _);
                    float minY = onBridge ? deckY - 0.5f : -0.4f;
                    float maxY = onBridge ? deckY + 0.5f : 1.15f;
                    if (!SedanVehicleController.TrySampleDrivableGroundY(
                            cand, onBridge ? deckY + 12f : 160f, 164f, minY, maxY, null,
                            out float sampledY, rejectWater: !onBridge, allowUnderRoof: false))
                    {
                        continue;
                    }

                    Vector3 groundPt = new Vector3(cand.x, sampledY, cand.z);
                    Vector3 testPos = new Vector3(cand.x, sampledY + SedanVehicleController.VehicleGroundClearanceY, cand.z);
                    bool blocked = forVehicle
                        ? !SedanVehicleController.IsVehicleFootprintClear(groundPt, Quaternion.identity)
                        : Physics.CheckCapsule(groundPt + Vector3.up * 0.45f, groundPt + Vector3.up * 1.65f, 0.36f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                    // Not into a closed yard or under a roof next to the place: somebody has to be able to walk on from here.
                    if (!blocked && !onBridge && rIdx > 0 && !forVehicle && !WayOut(testPos)) continue;
                    if (!blocked)
                    {
                        safePos = testPos;
                        return true;
                    }
                }
            }

            safePos = probe;
            return false;
        }

        private static bool WayOut(Vector3 at)
        {
            for (int i = 0; i < 8; i++)
                if (!Physics.SphereCast(at + Vector3.up * 1f, .3f, Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward, out _, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return false;
        }

        /// <summary>Far away towers and houses get their walls only when the player is near: look once more after the arrival, and step outside.</summary>
        private static IEnumerator StepOutOfWalls(PlayerModeController mode, Vector3 wanted)
        {
            yield return new WaitForSeconds(.5f);
            if (mode == null || mode.FootController == null || mode.CurrentMode != ControlMode.OnFoot) yield break;
            Vector3 p = mode.FootController.transform.position;
            bool under = Physics.Raycast(new Vector3(p.x, 160f, p.z), Vector3.down, out RaycastHit roof, 170f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                         roof.point.y > p.y + 2.2f && !roof.collider.transform.IsChildOf(mode.FootController.transform);
            if ((under || p.y < -.6f) && TryResolveSafeLandingPosition(wanted, false, out Vector3 at)) mode.FootController.TeleportTo(at, mode.FootController.transform.rotation);
        }

        /// <summary>Free jumps over the map (kept true in editor/dev for legacy test helpers; free teleport is enabled in all builds).</summary>
        internal static bool DebugTeleport => Application.isEditor || Debug.isDebugBuild;

        /// <summary>
        /// Free instant teleport from Main Menu / Pause Menu (works in all Release and Editor builds).
        /// Cleanly exits active sports, bus, prayer, or sitting states and resolves a safe ground/road spot.
        /// </summary>
        public static bool TeleportFreeFromMenu(Vector3 target, float? yaw = null)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.FootController == null) return false;

            bool drive = mode.IsDriving && mode.CurrentVehicle != null;
            if (!TryResolveSafeLandingPosition(target, drive, out Vector3 at)) return false;

            CleanupActivitiesBeforeFastTravel(mode);

            drive = drive && mode.IsDriving && mode.CurrentVehicle != null;
            if (!drive && mode.CurrentMode != ControlMode.OnFoot) mode.SetOnFootMode(snapCamera: false);

            if (drive)
            {
                Quaternion vRot = yaw.HasValue ? Quaternion.Euler(0f, yaw.Value, 0f) : mode.CurrentVehicle.transform.rotation;
                Vector3 clearAt = SedanVehicleController.FindClearSpot(mode.CurrentVehicle, at, vRot);
                mode.CurrentVehicle.TeleportAndReset(clearAt, vRot);
            }
            else
            {
                mode.FootController.TeleportTo(
                    at,
                    yaw.HasValue ? Quaternion.Euler(0f, yaw.Value, 0f) : mode.FootController.transform.rotation);
                mode.FootController.SetMovementEnabled(!mode.IsModalLocked);
                mode.StartCoroutine(StepOutOfWalls(mode, target));
            }

            Instance?.ClearCustomWaypoint();
            return true;
        }

        /// <summary>Moves the player, with the car when driving. Free in all builds.</summary>
        internal static bool TeleportNow(Vector3 target, float? yaw = null)
        {
            return TeleportFreeFromMenu(target, yaw);
        }

        private void HandleDebugTeleport()
        {
            bool en = LocalizationService.IsEnglish;
            GameFeelAudio.PlayUiClick();
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            if (!HasCustomWaypoint) { mode.RaiseStatusMessage(en ? "Tap the map first" : "Önce haritada bir yere dokun"); return; }
            if (!TeleportNow(CustomWaypointPosition)) { mode.RaiseStatusMessage(en ? "No free place near that pin" : "İşaretin yakınında boş yer yok"); return; }
            ClearCustomWaypoint();
            Close();
        }

        private void HandleCallPersonalCar()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            if (mode == null || mode.FootController == null) return;

            if (mode.IsDriving)
            {
                mode.RaiseStatusMessage(isEn ? "You are already inside a vehicle!" : "Zaten bir aracın içindesin!");
                return;
            }
            if (mode.CurrentMode != ControlMode.OnFoot || MosquePrayerInteractable.IsPlayerPraying)
            {
                mode.RaiseStatusMessage(isEn ? "Stand on foot outside to call your car!" : "Arabanı çağırmak için dışarıda ayakta olmalısın!");
                return;
            }

            // Do not summon a car indoors, inside Atlas AVM, or on Oto Galeri showroom deck
            Vector3 p = mode.ActiveWorldPosition;
            bool inMall = p.x >= -134f && p.x <= -98f && p.z >= -51f && p.z <= -17f;
            bool inShowroom = p.x >= -128f && p.x <= -102f && p.z >= 64f && p.z <= 80f;
            if (InteriorZone.IsPlayerInsideAny || inMall || inShowroom)
            {
                mode.RaiseStatusMessage(isEn ? "Step outside to summon your car!" : "Arabanı çağırmak için dışarı çık!");
                return;
            }

            SedanVehicleController targetCar = mode.PlayerSedan;
            if (targetCar == null && _cachedVehicles != null)
            {
                for (int i = 0; i < _cachedVehicles.Length; i++)
                {
                    if (_cachedVehicles[i] != null && _cachedVehicles[i].name.IndexOf("Player", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        targetCar = _cachedVehicles[i];
                        break;
                    }
                }
                if (targetCar == null && _cachedVehicles.Length > 0) targetCar = _cachedVehicles[0];
            }
            if (targetCar == null)
            {
                mode.RaiseStatusMessage(isEn ? "No car available to summon." : "Çağrılacak araç bulunamadı.");
                return;
            }

            // Find an unobstructed spot near the player so the car never spawns inside a wall
            Transform ft = mode.FootController.transform;
            Vector3 spawnPos = Vector3.zero;
            bool foundSpot = false;
            Quaternion spawnRot = Quaternion.Euler(0f, ft.eulerAngles.y, 0f);
            bool onDeck = Mathf.Abs(p.x + 660f) < 109f && Mathf.Abs(p.z) < 9f && p.y > 1f;
            foreach (float reach in new[] { 4.8f, 7.5f, 11f, 15f, 20f, 26f })
            {
                for (int i = 0; i < 12 && !foundSpot; i++)
                {
                    // In front of the player first, then to both sides of that
                    float turn = (i + 1) / 2 * 30f * ((i & 1) == 0 ? 1f : -1f);
                    Vector3 c = p + Quaternion.Euler(0f, turn, 0f) * ft.forward * reach;
                    if (c.x < OurWorldCartographicMap.WorldMinX || c.x > OurWorldCartographicMap.WorldMaxX || c.z < OurWorldCartographicMap.WorldMinZ || c.z > OurWorldCartographicMap.WorldMaxZ) continue;
                    if (onDeck) c.z = Mathf.Clamp(c.z, -4.6f, 4.6f);
                    if (!SedanVehicleController.TrySampleDrivableGroundY(
                            c, p.y + 4f, 8f, p.y - 1.5f, onDeck ? p.y + 1.2f : Mathf.Min(p.y + 1.15f, 1.15f),
                            targetCar.transform, out float groundY, rejectWater: !onDeck, allowUnderRoof: false)) continue;
                    Vector3 groundPt = new Vector3(c.x, groundY, c.z);
                    c.y = groundY + SedanVehicleController.VehicleGroundClearanceY;
                    Quaternion rot = onDeck ? Quaternion.LookRotation(c.z > 0f ? Vector3.left : Vector3.right) : spawnRot;
                    if (!SedanVehicleController.IsVehicleFootprintClear(groundPt, rot, targetCar.transform)) continue;
                    // Not on the other side of a wall or a fence
                    if (Physics.Linecast(p + Vector3.up * 1.2f, c + Vector3.up * 1.2f, out RaycastHit wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !wall.collider.transform.IsChildOf(ft) && wall.rigidbody == null) continue;
                    spawnPos = c; spawnRot = rot; foundSpot = true;
                }
                if (foundSpot) break;
            }
            if (!foundSpot)
            {
                GameFeelAudio.PlayUiClick();
                mode.RaiseStatusMessage(isEn ? "Too tight here — step onto the road to call Valet!" : "Burası çok dar — vale için sokağa veya açık alana çık!");
                return;
            }

            SaveManager sm = SaveManager.Instance;
            if (sm != null && !sm.TrySpend(15))
            {
                GameFeelAudio.PlayUiClick();
                mode.RaiseStatusMessage(isEn ? "Car Valet costs 15 ₺!" : "Vale hizmeti 15 ₺!");
                return;
            }

            targetCar.TeleportAndReset(spawnPos, spawnRot);
            GameFeelAudio.PlayCoinChime();
            mode.RaiseStatusMessage(isEn ? "Valet delivered your car right ahead! (-15 ₺)" : "Vale arabanı hemen önüne getirdi! (-15 ₺)");
            Close();
        }

        public void RefreshAllTexts()
        {
            if (headerTitleText != null) headerTitleText.text = LocalizationService.Tr("ui.phone.title", "Kasaba Rehberi");
            if (tabMapLabel != null) tabMapLabel.text = LocalizationService.Tr("ui.phone.tab_map", "Harita");
            if (tabJobsLabel != null) tabJobsLabel.text = LocalizationService.Tr("ui.phone.tab_jobs", "İşler");
            if (tabStatsLabel != null) tabStatsLabel.text = LocalizationService.Tr("ui.phone.tab_stats", "İstatistik");
            if (_tabFeedbackLabel != null) _tabFeedbackLabel.text = LocalizationService.Tr("ui.tab.feedback", "Öneri");
            if (_feedbackView != null) _feedbackView.RefreshTexts();
            if (closeLabel != null) closeLabel.text = LocalizationService.Tr("ui.btn.close", "Kapat");

            if (languageLabel != null)
            {
                string code = LocalizationService.Instance != null ? LocalizationService.Instance.CurrentLanguage.ToUpperInvariant() : "TR";
                string prefix = LocalizationService.Tr("ui.phone.lang_prefix", "Dil");
                languageLabel.text = $"{prefix}: {code}";
            }

            if (clearWaypointLabel != null) clearWaypointLabel.text = LocalizationService.Tr("ui.phone.clear_wp", "İşareti Kaldır");
            if (mapHintLabel != null) mapHintLabel.text = LocalizationService.IsEnglish ? "Tap to set a destination" : "Hedef seçmek için haritaya dokun";

            bool isEnMap = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            for (int i = 0; i < _mapLandmarkPins.Count; i++)
            {
                var pin = _mapLandmarkPins[i];
                if (pin.lbl != null) pin.lbl.text = isEnMap ? pin.en : pin.tr;
            }
            if (_fastTravelLabel != null) _fastTravelLabel.text = isEnMap ? "Free Teleport" : "Ücretsiz Işınlan";
            if (_callCarLabel != null) _callCarLabel.text = isEnMap ? "Call My Car · Valet (15 ₺)" : "Arabamı Çağır · Vale (15 ₺)";
            if (mapLegendText != null)
            {
                mapLegendText.text = isEnMap
                    ? "▲ You   ◎ GPS Target   ★ Mission   ● Cars   ━ Ada Raylı Hattı"
                    : "▲ Sen   ◎ GPS Hedef   ★ Görev   ● Araçlar   ━ Ada Raylı Hattı";
            }

            RefreshJobsTab();
            RefreshStatsTab();
            RefreshActivityTexts();
            if (_activeTabIndex == 0)
            {
                UpdateMapMarkers();
            }
        }

        private void RefreshJobsTab()
        {
            JobType[] types = { JobType.PizzaDelivery, JobType.Taxi, JobType.StreetCleanup, JobType.HousePainting };
            SetButtonText(jobsTabRoot, "Btn_OpenMissionHubFromJobs", LocalizationService.IsEnglish ? "Story Missions" : "Hikâye Görevleri");
            string pinLabel = LocalizationService.Tr("ui.phone.pin_job", "Konum İşaretle");

            for (int i = 0; i < 4; i++)
            {
                if (jobRowTitleTexts != null && i < jobRowTitleTexts.Length && jobRowTitleTexts[i] != null)
                {
                    jobRowTitleTexts[i].text = GetJobTitle(types[i]);
                }
                if (jobRowDescTexts != null && i < jobRowDescTexts.Length && jobRowDescTexts[i] != null)
                {
                    jobRowDescTexts[i].text = LocalizationService.IsEnglish ? JobLinesEn[i] : JobLinesTr[i];
                }
                if (jobRowPinBtnLabels != null && i < jobRowPinBtnLabels.Length && jobRowPinBtnLabels[i] != null)
                {
                    jobRowPinBtnLabels[i].text = pinLabel;
                }
            }

            bool hasActive = JobManager.Instance != null && JobManager.Instance.HasActiveJob;
            if (cancelActiveJobButton != null)
            {
                cancelActiveJobButton.gameObject.SetActive(hasActive);
                if (hasActive && cancelActiveJobButton.transform is RectTransform cancelRt)
                {
                    cancelRt.anchorMin = cancelRt.anchorMax = cancelRt.pivot = new Vector2(0.5f, 0f);
                    cancelRt.anchoredPosition = new Vector2(290f, 26f);
                    cancelRt.sizeDelta = new Vector2(400f, 88f);
                }
            }
            if (jobsTabRoot != null)
            {
                Transform hubTf = jobsTabRoot.transform.Find("Btn_OpenMissionHubFromJobs");
                if (hubTf is RectTransform hubRt)
                {
                    hubRt.anchoredPosition = hasActive ? new Vector2(-240f, 26f) : new Vector2(0f, 26f);
                    hubRt.sizeDelta = new Vector2(520f, 88f);
                }
            }
            if (cancelActiveJobLabel != null)
            {
                cancelActiveJobLabel.text = LocalizationService.Tr("ui.btn.cancel_job", "Aktif İşi İptal Et");
            }
        }

        private static void SetButtonText(GameObject tab, string button, string text)
        {
            if (tab == null) return;
            foreach (Button b in tab.GetComponentsInChildren<Button>(true))
                if (b.name == button) { b.GetComponentInChildren<Text>(true).text = text; return; }
        }

        private void RefreshStatsTab()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int money = d != null ? d.money : 250;
            int pizzas = d != null ? d.deliveriesDone : 0;
            int taxis = d != null ? d.taxiFaresDone : 0;
            int painted = d != null ? d.housesPaintedCount : 0;
            int litter = d != null ? d.litterCollectedCount : 0;
            int missionsDone = d != null && d.completedMissionIds != null ? d.completedMissionIds.Count : 0;
            int landmarks = LandmarkDiscoverySystem.DiscoveredCount;
            int memories = NeighborhoodCollectibleManager.CollectedCount;
            string rankTitle = NeighborhoodReputation.GetRankTitle();
            int repXp = NeighborhoodReputation.CurrentXp;
            float playSec = d != null ? d.totalPlayTimeSeconds : 0f;

            int hours = Mathf.FloorToInt(playSec / 3600f);
            int mins = Mathf.FloorToInt((playSec % 3600f) / 60f);
            int secs = Mathf.FloorToInt(playSec % 60f);
            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            string timeFormatted = isEn ? (hours > 0 ? $"{hours}h {mins:00}m" : $"{mins:00}m {secs:00}s") : hours > 0 ? $"{hours}s {mins:00}dk" : $"{mins:00}dk {secs:00}sn";
            string[] labels = isEn
                ? new[] { "Balance", "Reputation", "Story Progress", "Explore & Memories", "Pizza & Taxi", "Paint & Cleanup", "Play Time" }
                : new[] { "Bakiye", "Mahalle Saygınlığı", "Hikâye İlerlemesi", "Keşif & Hatıralar", "Pizza & Taksi", "Boyama & Temizlik", "Oynama Süresi" };
            int totalMissions = MissionManager.Instance != null && MissionManager.Instance.Catalog != null && MissionManager.Instance.Catalog.missions != null
                ? MissionManager.Instance.Catalog.missions.Count
                : 32;
            int stunts = GtaSandboxActivities.Instance != null
                ? GtaSandboxActivities.Instance.CompletedStuntCount
                : (d != null && d.completedStuntJumpIds != null ? d.completedStuntJumpIds.Count : 0);
            string[] values =
            {
                $"₺ {money}",
                $"{rankTitle} ({repXp} XP)",
                $"{missionsDone}/{totalMissions}",
                $"{landmarks}/{LandmarkDiscoverySystem.TotalCount}  ·  {memories}/{NeighborhoodCollectibleManager.TotalCount}  ·  {stunts}/10",
                $"{pizzas}  ·  {taxis}",
                $"{painted}  ·  {litter}",
                timeFormatted
            };

            for (int i = 0; i < 7; i++)
            {
                if (statNameTexts != null && i < statNameTexts.Length && statNameTexts[i] != null)
                {
                    statNameTexts[i].text = labels[i];
                }
                if (statValueTexts != null && i < statValueTexts.Length && statValueTexts[i] != null)
                {
                    statValueTexts[i].text = values[i];
                }
            }

            SetButtonText(statsTabRoot, "Btn_OpenSandboxHubStats", isEn ? "City Guide" : "Şehir Rehberi");
            SetButtonText(statsTabRoot, "Btn_OpenVipStoreStats", isEn ? "Store" : "Mağaza");
            if (_statsDailyBtnLabel != null)
            {
                int ready = DailyQuestAndAchievementSystem.GetUnclaimedReadyCount();
                string badge = ready > 0 ? $" ({ready}!)" : string.Empty;
                _statsDailyBtnLabel.text = (isEn ? "Daily Quests" : "Günlük Görevler") + badge;
            }
            if (_statsStyleBtnLabel != null)
            {
                _statsStyleBtnLabel.text = isEn ? "Style" : "Stil";
            }
            if (_statsCh78BtnLabel != null)
            {
                _statsCh78BtnLabel.text = isEn ? "All Missions" : "Tüm Görevler";
            }
            if (_statsCloudBtnLabel != null)
            {
                CloudSaveService cloud = CloudSaveService.Instance;
                string mark = cloud == null ? string.Empty
                    : cloud.CurrentState == CloudSaveService.State.AwaitingDecision
                      || cloud.CurrentState == CloudSaveService.State.ProgressRegressed
                      || cloud.CodeNeedsAttention ? " !"
                    : cloud.CurrentState == CloudSaveService.State.Synced ? " ✓"
                    : string.Empty;
                _statsCloudBtnLabel.text = (isEn ? "Cloud Backup" : "Bulut Yedek") + mark;
            }
        }

        private static string GetJobTitle(JobType type)
        {
            switch (type)
            {
                case JobType.PizzaDelivery:
                    return LocalizationService.Tr("job.pizza.name", "Pizza Teslimatı");
                case JobType.Taxi:
                    return LocalizationService.Tr("job.taxi.name", "Taksi");
                case JobType.StreetCleanup:
                    return LocalizationService.Tr("job.cleanup.name", "Sokak Temizliği");
                case JobType.HousePainting:
                    return LocalizationService.Tr("job.paint.name", "Ev Boyama İşi");
                default:
                    return string.Empty;
            }
        }

        private IEnumerator AnimateRoutine(bool opening)
        {
            if (panelRoot == null) yield break;

            RectTransform rt = panelRoot.GetComponent<RectTransform>();
            if (opening && !rt.Find("ModalShade"))
            {
                var shade = new GameObject("ModalShade", typeof(RectTransform),typeof(Image));
                var shadeRect = (RectTransform)shade.transform;
                shadeRect.SetParent(rt,false);
                shadeRect.SetAsFirstSibling();
                shadeRect.anchorMin = new Vector2(-1.5f,-1.5f);
                shadeRect.anchorMax = new Vector2(2.5f,2.5f);
                shadeRect.sizeDelta = Vector2.zero;
                shade.GetComponent<Image>().color = new Color(0.037f, 0.116f, 0.189f, .72f);
            }
            if (opening)
            {
                // The panel is wide enough on tablets to reach the bag and menu buttons, so it has to lie on top of them.
                if (ResponsiveTabletLayout.IsTabletLayoutActive) rt.SetAsLastSibling();
                panelRoot.SetActive(true);
            }

            const float duration = 0.20f;
            float fit = ResponsiveTabletLayout.ComputeModalFitScale(rt);
            float startAlpha = canvasGroup != null ? canvasGroup.alpha : (opening ? 0f : 1f);
            float endAlpha = opening ? 1f : 0f;
            Vector3 startScale = Vector3.one * ((opening ? 0.95f : 1f) * fit);
            Vector3 endScale = Vector3.one * ((opening ? 1f : 0.95f) * fit);

            if (opening && canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }
            if (rt != null)
            {
                rt.localScale = startScale;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = Mathf.Lerp(startAlpha, endAlpha, t);
                }
                if (rt != null)
                {
                    rt.localScale = Vector3.Lerp(startScale, endScale, t);
                }
                yield return null;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = endAlpha;
            }
            if (rt != null)
            {
                rt.localScale = opening ? Vector3.one * fit : endScale;
            }
            if (!opening)
            {
                panelRoot.SetActive(false);
            }

            _animRoutine = null;
        }
    }
}
