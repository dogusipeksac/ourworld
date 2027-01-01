using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Live Mobile & Tablet Responsive Layout Director across phones (16:9 / 19.5:9 / 20:9 iPhone & Android)
    /// and tablets (4:3 iPad / 16:10 Android tablets / foldables) at runtime with zero scene rebuild required.
    /// - Keeps ALL runtime-spawned overlay CanvasScalers synced to one cohesive mobile/tablet scaling profile.
    /// - Locks every gameplay HUD quadrant (Top-Left, Top-Center, Top-Right, Bottom-Left/Center/Right) into
    ///   mathematically non-overlapping coordinates even on tightest notched iPhones (1613x853 safe area) and iPads.
    /// - Auto-fits ALL centered modal cards inside the live Safe Area so no panel ever clips under a notch or home bar.
    /// </summary>
    public sealed class ResponsiveTabletLayout : MonoBehaviour
    {
        private const float BaseRefWidth = 1920f;
        private const float BaseRefHeight = 1080f;
        // Tablet sizing: millimetres of glass per canvas unit, and the smallest canvas the HUD rows still fit into.
        private const float TabletMmPerUnit = 0.1375f, TabletThumbMmPerUnit = 0.118f, TabletDefaultWidthMm = 220f;
        private const float TabletMinWidth = 1480f, TabletMinHeight = 820f;
        private const float TabletMaxModalScale = 1.35f, TouchMinMm = 7f;
        private static float _mmPerUnit = TabletMmPerUnit;

        private CanvasScaler _hudScaler;
        private GameHUDController _hudController;
        private RectTransform _safeRoot;
        private RectTransform _minimapFrame;
        private RectTransform _missionBox;
        private RectTransform _waypointBox;
        private RectTransform _timerBox;
        private RectTransform _tailBox;
        private RectTransform _interactBtn;
        private RectTransform _statusToast;
        private RectTransform _editorHint;
        private RectTransform _speedGroup;
        private RectTransform _joyZone;
        private RectTransform _camZone;
        private RectTransform _phonePanel;
        private RectTransform _phoneBtn;
        private RectTransform _guideBtn;
        private RectTransform _statusCard;
        private RectTransform _tiredBadge;
        private RectTransform _mainMenuBtn;
        private RectTransform _backpackBtn;
        private RectTransform _photoBtn;
        private RectTransform _cityHubBtn;
        private RectTransform _nextGoalCard;
        private RectTransform _drivingUtilBar;
        private RectTransform _onFootTacticalBar;
        private RectTransform _backpackCard;

        // Touch control RectTransforms resized for real mobile ergonomics
        private RectTransform _joyBg;
        private RectTransform _joyRing;
        private RectTransform _joyHandle;
        private VirtualJoystick _virtualJoystick;
        private RectTransform _sprintBtn;
        private RectTransform _jumpBtn;
        private RectTransform _attackBtn;
        private RectTransform _steerLeftBtn;
        private RectTransform _steerRightBtn;
        private RectTransform _gasBtn;
        private RectTransform _brakeBtn;
        private RectTransform _handbrakeBtn;
        private RectTransform _exitCarBtn;

        private bool _cachedOriginals;
        private Vector2 _origMissionSize;
        private Vector2 _origSpeedOffsetMin;
        private Vector2 _origSpeedOffsetMax;

        private int _lastW = -1;
        private int _lastH = -1;
        private float _lastDpi = -1f;
        private Rect _lastSafeArea;
        private float _nextRuntimeCanvasSweepAt;
        private int _lastScalerCount = -1;
        private Transform _onFootRoot;
        private Transform _drivingRoot;
        private int _lastScopeChildCount = -1;
        private int _lastOnFootChildCount = -1;
        private int _lastDrivingChildCount = -1;
        private int _lastSceneRootCount = -1;
        private int _seenScalerSyncVersion = -1;
        private static int _scalerSyncVersion;

        public static bool IsTabletLayoutActive { get; private set; }
        public static float CurrentRefWidth { get; private set; } = BaseRefWidth;
        public static float CurrentRefHeight { get; private set; } = BaseRefHeight;
        public static float CurrentMatch { get; private set; } = 0.5f;
        public static float EffectiveCanvasWidth { get; private set; } = BaseRefWidth;
        public static float EffectiveCanvasHeight { get; private set; } = BaseRefHeight;
        public static float EffectiveSafeWidth { get; private set; } = BaseRefWidth;
        public static float EffectiveSafeHeight { get; private set; } = BaseRefHeight;
        /// <summary>Extra factor for joystick, action buttons, steering and pedals.</summary>
        public static float ThumbScale { get; private set; } = 1f;
        /// <summary>Raised after every layout pass; HUDs with their own tablet sizes listen to it.</summary>
        public static event System.Action LayoutChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { LayoutChanged = null; _missionCovered = false; _scalerSyncVersion = 0; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttach()
        {
            if (FindAnyObjectByType<ResponsiveTabletLayout>() != null) return;
            GameHUDController hud = FindAnyObjectByType<GameHUDController>();
            if (hud != null)
            {
                hud.gameObject.AddComponent<ResponsiveTabletLayout>();
            }
            else
            {
                GameObject host = new GameObject("ResponsiveTabletLayout");
                host.AddComponent<ResponsiveTabletLayout>();
            }
        }

        private void Awake()
        {
            CacheReferences();
            ComputeCurrentProfile();
            // Apply ergonomic touch sizes in Awake so HudIconSkin.Start() & GameHUDController.Start() see final sizes
            ApplyMobileTouchControlErgonomics(IsTabletLayoutActive);
        }

        private void Start()
        {
            CacheReferences();
            ApplyResponsiveLayout(force: true);
            StartCoroutine(LateReapplyRuntimeControlsRoutine());
        }

        private IEnumerator LateReapplyRuntimeControlsRoutine()
        {
            // Wait a few frames so MainMenuController, MobileDrivingAndPhotoHud, ProgressionGoals & Backpack finish spawning
            for (int i = 0; i < 4; i++) yield return null;
            CacheReferences();
            ApplyResponsiveLayout(force: true);
            yield return new WaitForSecondsRealtime(0.75f);
            CacheReferences();
            ApplyResponsiveLayout(force: true);
        }

        private bool _activityCovers;

        private void Update()
        {
            if (_activityCovers != ActivityHud.CoversMissionCard) { _activityCovers = !_activityCovers; ApplyMissionCardVisibility(); }
            Rect sa = Screen.safeArea;
            if (Screen.width != _lastW || Screen.height != _lastH || !Mathf.Approximately(Screen.dpi, _lastDpi) || sa != _lastSafeArea)
            {
                ApplyResponsiveLayout(force: false);
                return;
            }

            if (Time.unscaledTime >= _nextRuntimeCanvasSweepAt)
            {
                _nextRuntimeCanvasSweepAt = Time.unscaledTime + 0.55f;
                SweepLateRuntimeCanvasesAndWidgets();
            }
        }

        private void SweepLateRuntimeCanvasesAndWidgets()
        {
            // Zero-allocation steady-state check: only scan when HUD child counts, scene root count,
            // or SyncScalerNow version actually changes.
            Transform scope = _safeRoot != null ? _safeRoot : (_hudScaler != null ? _hudScaler.transform : null);
            bool needHudFix = false;
            if (scope != null)
            {
                if (_onFootRoot == null) _onFootRoot = scope.Find("OnFootControls");
                if (_drivingRoot == null) _drivingRoot = scope.Find("DrivingControls");

                int scopeCount = scope.childCount;
                int footCount = _onFootRoot != null ? _onFootRoot.childCount : -1;
                int driveCount = _drivingRoot != null ? _drivingRoot.childCount : -1;

                if (scopeCount != _lastScopeChildCount || footCount != _lastOnFootChildCount || driveCount != _lastDrivingChildCount)
                {
                    _lastScopeChildCount = scopeCount;
                    _lastOnFootChildCount = footCount;
                    _lastDrivingChildCount = driveCount;

                    if (_cityHubBtn == null) { _cityHubBtn = scope.Find("Btn_OpenWorldCityHub") as RectTransform; needHudFix |= _cityHubBtn != null; }
                    if (_guideBtn == null) { _guideBtn = scope.Find("Btn_WorldGuide") as RectTransform; needHudFix |= _guideBtn != null; }
                    if (_photoBtn == null) { _photoBtn = scope.Find("Btn_PhotoMode") as RectTransform; needHudFix |= _photoBtn != null; }
                    if (_nextGoalCard == null) { _nextGoalCard = scope.Find("NextGoalCard") as RectTransform; needHudFix |= _nextGoalCard != null; }
                    if (_drivingUtilBar == null)
                    {
                        Transform t = (_drivingRoot != null ? _drivingRoot.Find("MobileDrivingUtilityBar") : null) ?? scope.Find("MobileDrivingUtilityBar");
                        _drivingUtilBar = t as RectTransform;
                        needHudFix |= _drivingUtilBar != null;
                    }
                    if (_onFootTacticalBar == null)
                    {
                        Transform t = (_onFootRoot != null ? _onFootRoot.Find("MobileGtaTacticalBar") : null) ?? scope.Find("MobileGtaTacticalBar");
                        _onFootTacticalBar = t as RectTransform;
                        needHudFix |= _onFootTacticalBar != null;
                    }
                }
            }
            if (needHudFix)
            {
                ApplyMobileTouchControlErgonomics(IsTabletLayoutActive);
            }

            int sceneRootCount = SceneManager.GetActiveScene().rootCount;
            if (sceneRootCount != _lastSceneRootCount || _seenScalerSyncVersion != _scalerSyncVersion)
            {
                _lastSceneRootCount = sceneRootCount;
                _seenScalerSyncVersion = _scalerSyncVersion;
                CanvasScaler[] scalers = FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include);
                if (scalers.Length != _lastScalerCount)
                {
                    _lastScalerCount = scalers.Length;
                    ApplyToAllCanvasScalers(scalers, CurrentRefWidth, CurrentRefHeight, CurrentMatch);
                    FitAllRuntimeModalCards(scalers);
                }
            }
        }

        /// <summary>Immediately syncs a newly spawned CanvasScaler to the active responsive mobile/tablet profile.</summary>
        public static void SyncScalerNow(CanvasScaler sc)
        {
            if (sc == null) return;
            ComputeCurrentProfile();
            ApplySingleScaler(sc, CurrentRefWidth, CurrentRefHeight, CurrentMatch);
            _scalerSyncVersion++;
        }

        /// <summary>
        /// Computes the exact scale factor needed so a centered modal RectTransform fits cleanly inside
        /// the live Safe Area on phones and tablets without clipping edges, notches, or home bars.
        /// Callers animating modal open scales MUST multiply by this instead of resetting to Vector3.one.
        /// </summary>
        public static float ComputeModalFitScale(RectTransform panel, float padX = 44f, float padY = 40f)
        {
            if (panel == null) return 1f;
            ComputeCurrentProfile();
            Vector2 panelSize = panel.sizeDelta;
            // Card windows change their height with their content; measure the design height so the zoom does not depend on it.
            if (panel.GetComponentInParent<UiShellFit>(true) is UiShellFit shell && shell.Card == panel) panelSize.y = IsTabletLayoutActive ? shell.Max : Mathf.Min(panelSize.y, shell.Max);
            if (panelSize.x <= 120f || panelSize.y <= 120f) return 1f;
            float availW = Mathf.Max(480f, EffectiveSafeWidth - padX);
            float availH = Mathf.Max(360f, EffectiveSafeHeight - padY);
            float fitX = availW / panelSize.x;
            float fitY = availH / panelSize.y;
            return Mathf.Clamp(Mathf.Min(fitX, fitY), 0.56f, MaxModalScale(panel));
        }

        /// <summary>Phones never enlarge a card; tablets let the big centered windows grow into the free screen.</summary>
        private static float MaxModalScale(RectTransform panel)
        {
            if (panel.name == "PhonePanel") return 1.27f;
            bool window = panel.sizeDelta.x >= 900f && panel.anchorMin == panel.anchorMax && Mathf.Abs(panel.anchorMin.y - 0.5f) < 0.01f;
            return IsTabletLayoutActive && window ? TabletMaxModalScale : 1f;
        }

        private static bool _missionCovered;
        public static bool MissionCardHidden => _missionCovered || ActivityHud.CoversMissionCard;

        /// <summary>The wide match scoreboard lies over the mission card, so the card steps aside during a match.</summary>
        public static void SetMissionCardCovered(bool covered)
        {
            _missionCovered = covered;
            ResponsiveTabletLayout layout = FindAnyObjectByType<ResponsiveTabletLayout>();
            if (layout != null) layout.ApplyMissionCardVisibility();
        }

        private void ApplyMissionCardVisibility()
        {
            if (_missionBox == null) return;
            bool hide = _missionCovered || _activityCovers;
            CanvasGroup group = _missionBox.GetComponent<CanvasGroup>();
            if (group == null) { if (!hide) return; group = _missionBox.gameObject.AddComponent<CanvasGroup>(); }
            group.alpha = hide ? 0f : 1f;
            group.blocksRaycasts = group.interactable = !hide;
        }

        /// <summary>
        /// Tablets only: buttons that are still shorter than 7 mm of glass react to touches just above and below them.
        /// Nothing changes on screen.
        /// </summary>
        public static void GrowTouchAreas(Transform root)
        {
            if (root == null || !IsTabletLayoutActive) return;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                Graphic graphic = button.targetGraphic;
                if (graphic == null || graphic.transform != button.transform) continue;
                Vector2 size = graphic.rectTransform.rect.size;
                if (size.x < 20f || size.y < 20f) continue;
                float need = TouchMinMm / _mmPerUnit / Mathf.Max(0.5f, root.localScale.y);
                float x = Mathf.Clamp((need - size.x) * 0.5f, 0f, 12f), y = Mathf.Clamp((need - size.y) * 0.5f, 0f, 12f);
                Vector4 old = graphic.raycastPadding;
                graphic.raycastPadding = new Vector4(Mathf.Min(old.x, -x), Mathf.Min(old.y, -y), Mathf.Min(old.z, -x), Mathf.Min(old.w, -y));
            }
        }

        /// <summary>Applies safe-area modal fit scaling immediately to a centered modal card.</summary>
        public static void FitModalToSafeArea(RectTransform panel, float padX = 44f, float padY = 40f)
        {
            if (panel == null) return;
            float s = ComputeModalFitScale(panel, padX, padY);
            panel.localScale = Vector3.one * s;
        }

        private void CacheReferences()
        {
            if (_hudController == null)
            {
                _hudController = GetComponent<GameHUDController>();
                if (_hudController == null) _hudController = FindAnyObjectByType<GameHUDController>();
            }

            if (_hudScaler == null)
            {
                _hudScaler = GetComponent<CanvasScaler>();
                if (_hudScaler == null && _hudController != null)
                {
                    _hudScaler = _hudController.GetComponent<CanvasScaler>();
                }
            }

            if (_hudScaler == null) return;
            Transform root = _hudScaler.transform;
            if (_safeRoot == null) _safeRoot = FindChildRect(root, "SafeAreaRoot");
            Transform scope = _safeRoot != null ? _safeRoot : root;

            if (_minimapFrame == null) _minimapFrame = FindChildRect(scope, "Minimap_Container");
            if (_missionBox == null) _missionBox = FindChildRect(scope, "MissionBox");
            if (_waypointBox == null) _waypointBox = FindChildRect(scope, "WaypointIndicator");
            if (_timerBox == null) _timerBox = FindChildRect(scope, "TimerBox");
            if (_tailBox == null) _tailBox = FindChildRect(scope, "TailWarningBox");
            if (_interactBtn == null) _interactBtn = FindChildRect(scope, "Btn_Interact");
            if (_statusToast == null) _statusToast = FindChildRect(scope, "StatusToast");
            if (_editorHint == null) _editorHint = FindChildRect(scope, "EditorControlsHint");
            if (_speedGroup == null) _speedGroup = FindChildRect(scope, "Speedometer_Group");
            if (_joyZone == null) _joyZone = FindChildRect(scope, "JoystickTouchZone");
            if (_camZone == null) _camZone = FindChildRect(scope, "CameraTouchZone");
            if (_phonePanel == null) _phonePanel = FindChildRect(scope, "PhonePanel");
            if (_phoneBtn == null) _phoneBtn = FindChildRect(scope, "Btn_Phone");
            if (_guideBtn == null) _guideBtn = FindChildRect(scope, "Btn_WorldGuide");
            if (_statusCard == null) _statusCard = FindChildRect(scope, "StatusCard_TopRight");
            if (_tiredBadge == null) _tiredBadge = FindChildRect(scope, "TiredBadge");
            if (_mainMenuBtn == null) _mainMenuBtn = FindChildRect(scope, "Btn_MainMenu");
            if (_backpackBtn == null) _backpackBtn = FindChildRect(scope, "Btn_Backpack");
            if (_photoBtn == null) _photoBtn = FindChildRect(scope, "Btn_PhotoMode");
            if (_cityHubBtn == null) _cityHubBtn = FindChildRect(scope, "Btn_OpenWorldCityHub");
            if (_nextGoalCard == null) _nextGoalCard = FindChildRect(scope, "NextGoalCard");
            if (_drivingUtilBar == null) _drivingUtilBar = FindChildRect(scope, "MobileDrivingUtilityBar");
            if (_onFootTacticalBar == null) _onFootTacticalBar = FindChildRect(scope, "MobileGtaTacticalBar");

            if (_backpackCard == null && BackpackPanelController.Instance != null)
            {
                _backpackCard = FindChildRect(BackpackPanelController.Instance.transform, "BackpackCard");
            }

            if (_joyBg == null) _joyBg = FindChildRect(scope, "VirtualJoystick_BG");
            if (_joyRing == null) _joyRing = FindChildRect(scope, "Joystick_Ring");
            if (_joyHandle == null) _joyHandle = FindChildRect(scope, "Joystick_Handle");
            if (_virtualJoystick == null && _joyZone != null) _virtualJoystick = _joyZone.GetComponent<VirtualJoystick>();

            if (_sprintBtn == null) _sprintBtn = FindChildRect(scope, "Btn_Sprint");
            if (_jumpBtn == null) _jumpBtn = FindChildRect(scope, "Btn_Jump");
            if (_attackBtn == null) _attackBtn = FindChildRect(scope, "Btn_Attack");

            if (_steerLeftBtn == null) _steerLeftBtn = FindChildRect(scope, "Btn_SteerLeft");
            if (_steerRightBtn == null) _steerRightBtn = FindChildRect(scope, "Btn_SteerRight");
            if (_gasBtn == null) _gasBtn = FindChildRect(scope, "Btn_Gas");
            if (_brakeBtn == null) _brakeBtn = FindChildRect(scope, "Btn_Brake");
            if (_handbrakeBtn == null) _handbrakeBtn = FindChildRect(scope, "Btn_Handbrake");
            if (_exitCarBtn == null) _exitCarBtn = FindChildRect(scope, "Btn_ExitCar");

            if (!_cachedOriginals)
            {
                _cachedOriginals = true;
                if (_missionBox != null) _origMissionSize = _missionBox.sizeDelta;
                if (_speedGroup != null)
                {
                    _origSpeedOffsetMin = _speedGroup.offsetMin;
                    _origSpeedOffsetMax = _speedGroup.offsetMax;
                }
            }
        }

        private static void ComputeCurrentProfile()
        {
            int w = Screen.width;
            int h = Screen.height;
            if (w <= 0 || h <= 0) return;

            float aspect = (float)w / h;
            bool trustPhysicalDpi = Application.isMobilePlatform && !Application.isEditor;
            float dpi = (trustPhysicalDpi && Screen.dpi >= 72f && Screen.dpi <= 700f) ? Screen.dpi : 0f;
            float diagInches = dpi > 0f ? Mathf.Sqrt(w * w + h * h) / dpi : 0f;

            bool isPhysicalTablet = trustPhysicalDpi && diagInches >= 7.2f;
            bool isTabletAspect = aspect <= 1.66f;
            // 7" 1024x600 tablets measure just under 7": wide phones of that size are 18:9 or longer.
            bool isSmallWideTablet = trustPhysicalDpi && diagInches >= 6.9f && aspect <= 1.76f;
            bool tabletMode = isPhysicalTablet || isTabletAspect || isSmallWideTablet;
            IsTabletLayoutActive = tabletMode;

            float targetRefW;
            float targetRefH;
            float match;

            if (tabletMode)
            {
                // A tablet is held further away than a phone but fingers stay the same size, so the canvas width follows the
                // real width of the glass (bigger glass = more units, never smaller buttons). The floor is what the HUD rows need.
                float glassMm = diagInches > 0f ? w / dpi * 25.4f : TabletDefaultWidthMm;
                targetRefW = Mathf.Clamp(glassMm / TabletMmPerUnit, TabletMinWidth, BaseRefWidth);
                targetRefW = Mathf.Max(targetRefW, TabletMinHeight * aspect);
                targetRefH = targetRefW / aspect;
                match = 0f;
                _mmPerUnit = glassMm / targetRefW;
                // Thumb controls were already large enough on 10"+ glass: keep their physical size while the rest grows.
                ThumbScale = Mathf.Clamp(TabletThumbMmPerUnit * targetRefW / glassMm, 0.84f, 1f);
            }
            else
            {
                // Slightly lower phone reference resolution so iOS & Android buttons stay comfortably tappable (44pt+ touch targets)
                float phoneRefScale = (trustPhysicalDpi && diagInches >= 6.45f) ? 0.80f : 0.76f;
                targetRefW = BaseRefWidth * phoneRefScale;
                targetRefH = BaseRefHeight * phoneRefScale;
                match = 0.88f;
                ThumbScale = 1f;
            }

            CurrentRefWidth = targetRefW;
            CurrentRefHeight = targetRefH;
            CurrentMatch = match;

            float effW = targetRefW;
            float effH = targetRefW / Mathf.Max(0.5f, aspect);
            if (match > 0.01f)
            {
                float logW = Mathf.Log(w / targetRefW, 2f);
                float logH = Mathf.Log(h / targetRefH, 2f);
                float scale = Mathf.Pow(2f, Mathf.Lerp(logW, logH, match));
                effW = w / Mathf.Max(0.01f, scale);
                effH = h / Mathf.Max(0.01f, scale);
            }

            EffectiveCanvasWidth = effW;
            EffectiveCanvasHeight = effH;

            Rect sa = Screen.safeArea;
            float safeWFrac = (sa.width > 1f && w > 0) ? Mathf.Clamp(sa.width / w, 0.72f, 1f) : 1f;
            float safeHFrac = (sa.height > 1f && h > 0) ? Mathf.Clamp(sa.height / h, 0.78f, 1f) : 1f;
            EffectiveSafeWidth = effW * safeWFrac;
            EffectiveSafeHeight = effH * safeHFrac;
        }

        public void ApplyResponsiveLayout(bool force)
        {
            int w = Screen.width;
            int h = Screen.height;
            if (w <= 0 || h <= 0) return;
            Rect sa = Screen.safeArea;
            if (!force && w == _lastW && h == _lastH && Mathf.Approximately(Screen.dpi, _lastDpi) && sa == _lastSafeArea) return;

            _lastW = w;
            _lastH = h;
            _lastDpi = Screen.dpi;
            _lastSafeArea = sa;

            CacheReferences();
            ComputeCurrentProfile();

            bool tabletMode = IsTabletLayoutActive;
            CanvasScaler[] scalers = FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include);
            _lastScalerCount = scalers.Length;
            _lastSceneRootCount = SceneManager.GetActiveScene().rootCount;
            _seenScalerSyncVersion = _scalerSyncVersion;
            ApplyToAllCanvasScalers(scalers, CurrentRefWidth, CurrentRefHeight, CurrentMatch);
            ApplyMobileTouchControlErgonomics(tabletMode);
            ApplyTopQuadrantResponsiveWidths(tabletMode);
            FitAllRuntimeModalCards(scalers);
            ApplyMissionCardVisibility();
            GrowTouchAreas(_phonePanel);
            GrowTouchAreas(_nextGoalCard);
            LayoutChanged?.Invoke();
        }

        /// <summary>The job line is one row under the mission text, or the whole text area when it is alone.</summary>
        public static void PlaceJobLine(RectTransform job, bool alone)
        {
            job.anchoredPosition = new Vector2(16f, alone ? -50f : -78f);
            job.sizeDelta = new Vector2(job.sizeDelta.x, alone ? 48f : 22f);
        }

        private void ApplyTopQuadrantResponsiveWidths(bool tabletMode)
        {
            float safeW = EffectiveSafeWidth;

            // Keep MissionBox slim, minimal & cleanly separated from Top-Center WaypointIndicator (width 176)!
            if (_missionBox != null)
            {
                float maxSafeRight = (safeW * 0.5f) - 108f;
                float missionLeft = 182f;
                float allowedW = Mathf.Clamp(maxSafeRight - missionLeft, 296f, tabletMode ? 460f : 440f);
                float missionH = tabletMode ? 108f : 104f;
                _missionBox.anchoredPosition = new Vector2(missionLeft, -14f);
                _missionBox.sizeDelta = new Vector2(allowedW, missionH);

                RectTransform cancelRt = FindChildRect(_missionBox, "Btn_CancelJob");
                if (cancelRt != null)
                {
                    cancelRt.anchoredPosition = new Vector2(-10f, 8f);
                    cancelRt.sizeDelta = new Vector2(104f, 46f);
                    ExpandTouchHitArea(cancelRt, 8f);
                }

                if (_hudController != null)
                {
                    _hudController.RefreshMissionBoxLayout();
                }
                else
                {
                    RectTransform titleRt = FindChildRect(_missionBox, "MissionTitle");
                    if (titleRt != null)
                    {
                        titleRt.anchoredPosition = new Vector2(16f, -8f);
                        titleRt.sizeDelta = new Vector2(allowedW - 32f, 34f);
                        Text t = titleRt.GetComponent<Text>();
                        if (t != null)
                        {
                            t.resizeTextForBestFit = true;
                            t.resizeTextMinSize = 14;
                            t.resizeTextMaxSize = 19;
                            t.verticalOverflow = VerticalWrapMode.Truncate;
                        }
                    }
                    bool cancelActive = cancelRt != null && cancelRt.gameObject.activeSelf;
                    float bodyW = allowedW - (cancelActive ? 140f : 32f);
                    RectTransform objRt = FindChildRect(_missionBox, "MissionObjective");
                    if (objRt != null)
                    {
                        objRt.anchoredPosition = new Vector2(16f, -44f);
                        objRt.sizeDelta = new Vector2(bodyW, 48f);
                        Text t = objRt.GetComponent<Text>();
                        if (t != null)
                        {
                            t.resizeTextForBestFit = true;
                            t.resizeTextMinSize = 13;
                            t.resizeTextMaxSize = 16;
                            t.verticalOverflow = VerticalWrapMode.Truncate;
                        }
                    }
                    RectTransform jobRt = FindChildRect(_missionBox, "JobObjective");
                    if (jobRt != null)
                    {
                        jobRt.sizeDelta = new Vector2(bodyW, 24f);
                        PlaceJobLine(jobRt, alone: objRt != null && !objRt.gameObject.activeSelf);
                        Text t = jobRt.GetComponent<Text>();
                        if (t != null)
                        {
                            t.resizeTextForBestFit = true;
                            t.resizeTextMinSize = 12;
                            t.resizeTextMaxSize = 15;
                            t.verticalOverflow = VerticalWrapMode.Truncate;
                        }
                    }
                }
            }

            if (_minimapFrame != null)
            {
                _minimapFrame.anchoredPosition = new Vector2(18f, -14f);
                _minimapFrame.sizeDelta = new Vector2(152f, 152f);
            }

            if (_waypointBox != null)
            {
                _waypointBox.anchoredPosition = new Vector2(0f, -14f);
                _waypointBox.sizeDelta = new Vector2(176f, 48f);
            }
            if (_timerBox != null)
            {
                _timerBox.anchoredPosition = new Vector2(0f, -70f);
                _timerBox.sizeDelta = new Vector2(156f, 44f);
            }
            if (_tailBox != null)
            {
                float maxTailW = Mathf.Clamp(safeW - 1100f, 300f, 380f);
                _tailBox.anchoredPosition = new Vector2(0f, -122f);
                _tailBox.sizeDelta = new Vector2(maxTailW, 44f);
            }

            if (tabletMode)
            {
                if (_joyZone != null) _joyZone.anchorMax = new Vector2(0.38f, 0.64f);
                if (_camZone != null) _camZone.anchorMin = new Vector2(0.38f, 0f);
            }
            else
            {
                if (_joyZone != null) _joyZone.anchorMax = new Vector2(0.42f, 0.68f);
                if (_camZone != null) _camZone.anchorMin = new Vector2(0.42f, 0f);
            }
        }

        private void FitAllRuntimeModalCards(CanvasScaler[] scalers)
        {
            FitModalToSafeArea(_phonePanel);
            FitModalToSafeArea(_backpackCard);

            Transform scope = _safeRoot != null ? _safeRoot : (_hudScaler != null ? _hudScaler.transform : null);
            if (scope != null)
            {
                FitModalToSafeArea(FindChildRect(scope, "DialoguePanel"), 40f, 24f);
                FitModalToSafeArea(FindChildRect(scope, "MissionFailedPanel"));
                FitModalToSafeArea(FindChildRect(scope, "MissionCompleteBanner"));
                FitModalToSafeArea(FindChildRect(scope, "PaintPalettePanel"));
                FitModalToSafeArea(FindChildRect(scope, "ShopCounterPanel"));
            }

            // Automatically fit EVERY centered modal card across all lazily-spawned runtime canvases!
            if (scalers == null) return;
            for (int i = 0; i < scalers.Length; i++)
            {
                CanvasScaler sc = scalers[i];
                if (sc == null || sc == _hudScaler) continue;
                string cn = sc.gameObject.name;
                if (cn.Contains("MainMenu") || cn.Contains("SpeechBubble")) continue;

                FitCenteredCardsUnder(sc.transform, depth: 0);
            }
        }

        private static void FitCenteredCardsUnder(Transform parent, int depth)
        {
            if (parent == null || depth > 3) return;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform ch = parent.GetChild(i);
                if (ch == null) continue;
                RectTransform rt = ch as RectTransform;
                if (rt != null)
                {
                    bool isCenteredCard =
                        Mathf.Abs(rt.anchorMin.x - 0.5f) < 0.01f &&
                        Mathf.Abs(rt.anchorMax.x - 0.5f) < 0.01f &&
                        Mathf.Abs(rt.anchorMin.y - 0.5f) < 0.01f &&
                        Mathf.Abs(rt.anchorMax.y - 0.5f) < 0.01f &&
                        rt.sizeDelta.x >= 520f &&
                        rt.sizeDelta.y >= 300f &&
                        rt.sizeDelta.x <= 1800f &&
                        rt.sizeDelta.y <= 1050f;

                    string n = ch.name;
                    bool excluded = n.Contains("DamageFlash") || n.Contains("Scope") || n.Contains("Scrim") || n.Contains("Vignette");
                    if (isCenteredCard && !excluded)
                    {
                        FitModalToSafeArea(rt);
                        continue;
                    }
                }
                FitCenteredCardsUnder(ch, depth + 1);
            }
        }

        private void ApplyMobileTouchControlErgonomics(bool tabletMode)
        {
            float k = ThumbScale; // 1 on phones and small tablets
            // 1. Movement Virtual Joystick — generous ergonomic thumb size for iOS & Android
            float joySize = tabletMode ? 256f * k : 276f;
            float knobSize = tabletMode ? 106f * k : 114f;
            float joyRange = tabletMode ? 88f * k : 94f;
            Vector2 joyRestPos = tabletMode ? new Vector2(180f, 172f) * k : new Vector2(188f, 178f);
            if (_joyBg != null)
            {
                _joyBg.sizeDelta = new Vector2(joySize, joySize);
                _joyBg.anchoredPosition = joyRestPos;
            }
            if (_joyRing != null) _joyRing.sizeDelta = new Vector2(joySize, joySize);
            if (_joyHandle != null) _joyHandle.sizeDelta = new Vector2(knobSize, knobSize);
            if (_virtualJoystick != null) _virtualJoystick.ConfigureSizing(joyRange, joyRestPos);

            // 2. On-Foot Right-Thumb Action Arc (Sprint / Attack / Jump) — large, easy-to-hit circles on iPhone & Android
            if (_sprintBtn != null)
            {
                _sprintBtn.anchoredPosition = tabletMode ? new Vector2(-32f, 34f) * k : new Vector2(-28f, 32f);
                _sprintBtn.sizeDelta = tabletMode ? new Vector2(152f, 152f) * k : new Vector2(164f, 164f);
            }
            if (_jumpBtn != null)
            {
                _jumpBtn.anchoredPosition = tabletMode ? new Vector2(-36f, 204f) * k : new Vector2(-32f, 214f);
                _jumpBtn.sizeDelta = tabletMode ? new Vector2(142f, 142f) * k : new Vector2(154f, 154f);
            }
            if (_attackBtn != null)
            {
                _attackBtn.anchoredPosition = tabletMode ? new Vector2(-202f, 40f) * k : new Vector2(-210f, 36f);
                _attackBtn.sizeDelta = tabletMode ? new Vector2(146f, 146f) * k : new Vector2(158f, 158f);
            }

            // 3. On-Foot Center-Bottom Tactical Bar (Eğil, Takla, Kam) — taller mobile-friendly touch targets
            if (_onFootTacticalBar != null)
            {
                _onFootTacticalBar.anchorMin = new Vector2(0.5f, 0f);
                _onFootTacticalBar.anchorMax = new Vector2(0.5f, 0f);
                _onFootTacticalBar.pivot = new Vector2(0.5f, 0f);
                _onFootTacticalBar.anchoredPosition = new Vector2(0f, 12f);
                _onFootTacticalBar.sizeDelta = new Vector2(tabletMode ? 336f : 354f, tabletMode ? 62f : 68f);
                ExpandChildButtonHitAreas(_onFootTacticalBar, 8f);
            }

            // 4. Driving Controls — large racing-game thumb steering & pedals
            if (_steerLeftBtn != null)
            {
                _steerLeftBtn.anchoredPosition = tabletMode ? new Vector2(32f, 38f) * k : new Vector2(28f, 34f);
                _steerLeftBtn.sizeDelta = tabletMode ? new Vector2(200f, 182f) * k : new Vector2(214f, 194f);
            }
            if (_steerRightBtn != null)
            {
                _steerRightBtn.anchoredPosition = tabletMode ? new Vector2(250f, 38f) * k : new Vector2(258f, 34f);
                _steerRightBtn.sizeDelta = tabletMode ? new Vector2(200f, 182f) * k : new Vector2(214f, 194f);
            }
            if (_gasBtn != null)
            {
                _gasBtn.anchoredPosition = tabletMode ? new Vector2(-32f, 38f) * k : new Vector2(-28f, 34f);
                _gasBtn.sizeDelta = tabletMode ? new Vector2(186f, 224f) * k : new Vector2(198f, 238f);
            }
            if (_brakeBtn != null)
            {
                _brakeBtn.anchoredPosition = tabletMode ? new Vector2(-236f, 38f) * k : new Vector2(-244f, 34f);
                _brakeBtn.sizeDelta = tabletMode ? new Vector2(182f, 182f) * k : new Vector2(194f, 194f);
            }
            if (_handbrakeBtn != null)
            {
                _handbrakeBtn.anchoredPosition = tabletMode ? new Vector2(-236f, 236f) * k : new Vector2(-244f, 244f);
                _handbrakeBtn.sizeDelta = tabletMode ? new Vector2(182f, 96f) * k : new Vector2(194f, 102f);
            }
            if (_exitCarBtn != null)
            {
                _exitCarBtn.anchoredPosition = tabletMode ? new Vector2(-32f, 280f) * k : new Vector2(-28f, 290f);
                _exitCarBtn.sizeDelta = tabletMode ? new Vector2(186f, 96f) * k : new Vector2(198f, 102f);
            }

            // Place Driving Utility Bar (Korna, Radyo, Far, Kam) cleanly above Left Steering buttons!
            if (_drivingUtilBar != null)
            {
                _drivingUtilBar.anchorMin = new Vector2(0f, 0f);
                _drivingUtilBar.anchorMax = new Vector2(0f, 0f);
                _drivingUtilBar.pivot = new Vector2(0f, 0f);
                _drivingUtilBar.anchoredPosition = tabletMode ? new Vector2(32f, 234f) * k : new Vector2(28f, 242f);
                _drivingUtilBar.sizeDelta = tabletMode ? new Vector2(396f, 62f) * k : new Vector2(416f, 68f);
                ExpandChildButtonHitAreas(_drivingUtilBar, 8f);
            }

            // Center speedometer cleanly between left steer arrows and right pedals
            if (_speedGroup != null)
            {
                float halfW = (_origSpeedOffsetMax.x - _origSpeedOffsetMin.x) * 0.5f;
                float height = _origSpeedOffsetMax.y - _origSpeedOffsetMin.y;
                if (halfW < 40f) halfW = 82f;
                if (height < 80f) height = 186f;
                _speedGroup.offsetMin = new Vector2(-halfW, 30f);
                _speedGroup.offsetMax = new Vector2(halfW, 30f + height);
            }

            // 5. Shared Interact Pill ("Kedi Sev", "Konuş", "Otur") — auto-sized up to 2 lines without overlapping touch controls
            if (_interactBtn != null)
            {
                float baseY = tabletMode ? 84f : 92f;
                _interactBtn.anchoredPosition = new Vector2(0f, baseY);
                ExpandTouchHitArea(_interactBtn, 10f);
                if (_hudController != null)
                {
                    _hudController.SetInteractBaseY(baseY);
                    _hudController.RefreshInteractPillLayout();
                }
                else
                {
                    float pillH = tabletMode ? 64f : 58f;
                    float curW = _interactBtn.sizeDelta.x > 40f ? _interactBtn.sizeDelta.x : 210f;
                    _interactBtn.sizeDelta = new Vector2(Mathf.Clamp(curW, 184f, 640f), pillH);
                }
            }

            if (_statusToast != null)
            {
                _statusToast.anchoredPosition = new Vector2(0f, 174f);
                _statusToast.sizeDelta = new Vector2(Mathf.Min(680f, EffectiveSafeWidth - 160f), 42f);
            }

            if (_editorHint != null)
            {
                // Keep bottom keyboard hint hidden so gameplay screen stays clean and minimal
                _editorHint.gameObject.SetActive(false);
            }

            // 6. Top-Left Phone / Town Guide button — comfortable mobile touch target flush under 152px Minimap
            if (_phoneBtn != null)
            {
                _phoneBtn.anchoredPosition = new Vector2(18f, -176f);
                _phoneBtn.sizeDelta = new Vector2(164f, 68f);
                ExpandTouchHitArea(_phoneBtn, 8f);
                Text pLbl = _phoneBtn.GetComponentInChildren<Text>(true);
                if (pLbl != null) pLbl.fontSize = 19;
            }
            if (_guideBtn != null)
            {
                _guideBtn.anchorMin = _guideBtn.anchorMax = _guideBtn.pivot = new Vector2(0f, 1f);
                _guideBtn.anchoredPosition = new Vector2(192f, -176f);
                _guideBtn.sizeDelta = new Vector2(154f, 68f);
                ExpandTouchHitArea(_guideBtn, 4f);
                Text gLbl = _guideBtn.GetComponentInChildren<Text>(true);
                if (gLbl != null) gLbl.fontSize = 19;
            }

            // 7. Top-Right Utility Cluster — StatusCard + 4 ergonomic touch chips (86x64 each)
            if (_statusCard != null)
            {
                _statusCard.anchoredPosition = new Vector2(-18f, -14f);
                _statusCard.sizeDelta = new Vector2(362f, 82f);

                RectTransform clkRt = FindChildRect(_statusCard, "ClockText");
                if (clkRt != null)
                {
                    Text ct = clkRt.GetComponent<Text>();
                    if (ct != null) { ct.resizeTextForBestFit = true; ct.resizeTextMinSize = 15; ct.resizeTextMaxSize = 21; }
                }
                RectTransform monRt = FindChildRect(_statusCard, "MoneyText");
                if (monRt != null)
                {
                    Text mt = monRt.GetComponent<Text>();
                    if (mt != null) { mt.resizeTextForBestFit = true; mt.resizeTextMinSize = 16; mt.resizeTextMaxSize = 22; }
                }
            }
            if (_tiredBadge != null)
            {
                _tiredBadge.anchoredPosition = new Vector2(-388f, -18f);
                _tiredBadge.sizeDelta = new Vector2(96f, 40f);
            }
            if (_mainMenuBtn != null)
            {
                _mainMenuBtn.anchoredPosition = new Vector2(-18f, -104f);
                _mainMenuBtn.sizeDelta = new Vector2(86f, 64f);
                ExpandTouchHitArea(_mainMenuBtn, 6f);
                RectTransform mIcon = FindChildRect(_mainMenuBtn, "MenuIcon");
                if (mIcon != null)
                {
                    mIcon.anchoredPosition = new Vector2(10f, 0f);
                    mIcon.sizeDelta = new Vector2(16f, 16f);
                }
                Text mLbl = _mainMenuBtn.GetComponentInChildren<Text>(true);
                if (mLbl != null)
                {
                    mLbl.fontSize = 17;
                    mLbl.alignment = TextAnchor.MiddleCenter;
                    mLbl.rectTransform.offsetMin = new Vector2(mIcon != null ? 26f : 4f, 2f);
                    mLbl.rectTransform.offsetMax = new Vector2(-4f, -2f);
                    mLbl.resizeTextForBestFit = true;
                    mLbl.resizeTextMinSize = 12;
                    mLbl.resizeTextMaxSize = 17;
                }
            }
            if (_backpackBtn != null)
            {
                _backpackBtn.anchoredPosition = new Vector2(-110f, -104f);
                _backpackBtn.sizeDelta = new Vector2(86f, 64f);
                ExpandTouchHitArea(_backpackBtn, 6f);
                Text bLbl = _backpackBtn.GetComponentInChildren<Text>(true);
                if (bLbl != null) { bLbl.fontSize = 17; bLbl.resizeTextMaxSize = 17; }
            }
            if (_cityHubBtn != null)
            {
                _cityHubBtn.anchoredPosition = new Vector2(-202f, -104f);
                _cityHubBtn.sizeDelta = new Vector2(86f, 64f);
                ExpandTouchHitArea(_cityHubBtn, 6f);
                Text chLbl = _cityHubBtn.GetComponentInChildren<Text>(true);
                if (chLbl != null) { chLbl.fontSize = 17; chLbl.resizeTextMaxSize = 17; }
            }
            if (_photoBtn != null)
            {
                _photoBtn.anchoredPosition = new Vector2(-294f, -104f);
                _photoBtn.sizeDelta = new Vector2(86f, 64f);
                ExpandTouchHitArea(_photoBtn, 6f);
                Text phLbl = _photoBtn.GetComponentInChildren<Text>(true);
                if (phLbl != null) { phLbl.fontSize = 17; phLbl.resizeTextMaxSize = 17; }
            }
            if (_nextGoalCard != null)
            {
                _nextGoalCard.anchorMin = new Vector2(1f, 1f);
                _nextGoalCard.anchorMax = new Vector2(1f, 1f);
                _nextGoalCard.pivot = new Vector2(1f, 1f);
                _nextGoalCard.anchoredPosition = new Vector2(-18f, -176f);
                _nextGoalCard.sizeDelta = new Vector2(362f, 52f);
            }
        }

        private static void ExpandTouchHitArea(RectTransform rt, float pad)
        {
            if (rt == null) return;
            Graphic g = rt.GetComponent<Graphic>();
            if (g != null)
            {
                g.raycastPadding = new Vector4(-pad, -pad, -pad, -pad);
            }
        }

        private static void ExpandChildButtonHitAreas(RectTransform root, float pad)
        {
            if (root == null) return;
            Button[] btns = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < btns.Length; i++)
            {
                if (btns[i] != null && btns[i].targetGraphic != null)
                {
                    btns[i].targetGraphic.raycastPadding = new Vector4(-pad, -pad, -pad, -pad);
                }
            }
        }

        private static void ApplyToAllCanvasScalers(CanvasScaler[] scalers, float refW, float refH, float match)
        {
            if (scalers == null) return;
            for (int i = 0; i < scalers.Length; i++)
            {
                ApplySingleScaler(scalers[i], refW, refH, match);
            }
        }

        private static void ApplySingleScaler(CanvasScaler sc, float refW, float refH, float match)
        {
            if (sc == null || sc.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return;

            bool is720pOverlay = sc.gameObject.name.Contains("StoryIntro");
            if (is720pOverlay)
            {
                float ratio = refW / BaseRefWidth;
                sc.referenceResolution = new Vector2(1280f * ratio, 720f * ratio);
            }
            else
            {
                sc.referenceResolution = new Vector2(refW, refH);
            }
            sc.matchWidthOrHeight = match;
        }

        private static RectTransform FindChildRect(Transform root, string exactName)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == exactName)
                {
                    return all[i] as RectTransform;
                }
            }
            return null;
        }
    }
}
