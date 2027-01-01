using System.Collections;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Controls the entire GRIDROAM HUD:
    /// - Calm modern dark translucent styling with 0.2 s CanvasGroup panel transitions
    /// - Top-left Objective Card (fades to 50% alpha after 10 s unchanged) + separate "İŞ: ..." job line & Cancel Job
    /// - Top-right Clock ("14:35"), Money ("₺ 250") with +/- pop animation, Energy bar & Tired badge
    /// - Bottom-centre/right "E · Otur" Interact pill with 0.15 s fade/slide
    /// - Circular radial Speedometer + gear badge + Fuel bar while driving
    /// - Ergonomic Sprint, Handbrake, and Phone controls
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        [Header("Mode Containers")]
        [SerializeField] private GameObject onFootControlsRoot;
        [SerializeField] private GameObject drivingControlsRoot;

        [Header("On-Foot & Shared Controls")]
        [SerializeField] private Button interactButton;
        [SerializeField] private Text interactButtonLabel;
        [SerializeField] private HoldButton sprintButton;
        [SerializeField] private Text sprintButtonLabel;
        [SerializeField] private Button phoneButton;
        [SerializeField] private Text phoneButtonLabel;

        [Header("Driving Controls")]
        [SerializeField] private HoldButton steerLeftButton;
        [SerializeField] private HoldButton steerRightButton;
        [SerializeField] private HoldButton gasButton;
        [SerializeField] private HoldButton brakeButton;
        [SerializeField] private HoldButton handbrakeButton;
        [SerializeField] private Text handbrakeLabel;
        [SerializeField] private Button exitCarButton;
        [SerializeField] private Text exitCarLabel;
        [SerializeField] private Text speedText;
        [SerializeField] private Text gearText;
        [SerializeField] private Image speedRingFillImage;
        [SerializeField] private Image fuelFillImage;

        [Header("Mission & Side-Job HUD")]
        [SerializeField] private CanvasGroup objectiveCardCanvasGroup;
        [SerializeField] private Text missionTitleText;
        [SerializeField] private Text missionObjectiveText;
        [SerializeField] private Text jobObjectiveText;
        [SerializeField] private Button cancelJobButton;
        [SerializeField] private Text cancelJobButtonLabel;
        [SerializeField] private GameObject timerContainer;
        [SerializeField] private Text timerText;
        [SerializeField] private GameObject tailWarningContainer;
        [SerializeField] private Text tailWarningText;
        [SerializeField] private Image tailWarningBackground;
        [SerializeField] private Text statusToastText;
        [SerializeField] private Text editorHintText;

        [Header("Economy, Clock & Energy")]
        [SerializeField] private Text clockText;
        [SerializeField] private RectTransform moneyPillRect;
        [SerializeField] private Text moneyText;
        [SerializeField] private Text moneyDeltaPopText;
        [SerializeField] private Image energyFillImage;
        [SerializeField] private GameObject tiredBadgeObject;
        [SerializeField] private Text tiredBadgeText;

        [Header("Dialogue Overlay")]
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private Text dialogueSpeakerText;
        [SerializeField] private Text dialogueBodyText;
        [SerializeField] private Button dialogueContinueButton;
        [SerializeField] private Text dialogueContinueLabel;

        [Header("Mission Failed / Complete Overlays")]
        [SerializeField] private GameObject failedPanel;
        [SerializeField] private Text failedTitleText;
        [SerializeField] private Text failedReasonText;
        [SerializeField] private Button retryButton;
        [SerializeField] private Text retryButtonLabel;
        [SerializeField] private GameObject bannerPanel;
        [SerializeField] private Text bannerText;

        [Header("Top-Right Utility & Telemetry")]
        [SerializeField] private Button graphicsTierButton;
        [SerializeField] private Text graphicsTierLabel;
        [SerializeField] private Button resetSaveButton;
        [SerializeField] private Text resetSaveLabel;
        [SerializeField] private GameObject telemetryPanel;
        [SerializeField] private Text telemetryText;

        private static readonly Color OffWhiteColor = OurWorldUiKit.TextPrimary;
        private static readonly Color AccentTealColor = OurWorldUiKit.AccentTeal;
        private static readonly Color DangerRedColor = OurWorldUiKit.AccentCoral;

        private Coroutine _toastRoutine;
        private Coroutine _bannerRoutine;
        private Coroutine _moneyPopRoutine;
        private Coroutine _dlgAnimRoutine;
        private GameObject _dlgChoiceRow;
        private Button _dialogueSkipButton;
        private Text _dialogueSkipLabel;
        private Coroutine _failAnimRoutine;
        private Coroutine _hudFadeRoutine;
        private CanvasGroup _hudRootGroup;
        private Text _tennisScoreText;
        private int _tennisHudRevision = -1;
        private GameObject _sportMeterRoot;
        private GameObject _sportPrimaryTrackObj;
        private RectTransform _sportPrimaryFillRect;
        private Image _sportPrimaryFillImg;
        private RectTransform _sportSweetSpotRect;
        private Text _sportPrimaryLabel;
        private GameObject _sportStaminaTrackObj;
        private RectTransform _sportStaminaFillRect;
        private Image _sportStaminaFillImg;
        private GameObject _sportCalloutObj;
        private Image _sportCalloutBg;
        private Text _sportCalloutText;
        private Text _attackBtnLabel;
        private Text _jumpBtnLabel;
        private GameObject _jumpBtnObject;
        private Image _healthFillImage;
        private Text _healthLabelText;
        private Image _hungerFillImage;
        private Text _hungerLabelText;
        private Button _backpackHudButton;
        private Image _backpackHudBg;
        private Text _backpackHudLabel;
        private Text _failExitFreeRoamLabel;
        private Image _damageVignetteImage;
        private Texture2D _damageVignetteTex;
        private Sprite _damageVignetteSprite;
        private float _damageFlashAlpha;
        private float _currentHealth = 100f;
        private float _currentHunger = 88f;

        private const string PrefLargeSubtitlesKey = "ow_subtitle_large";
        private int _baseDialogueSpeakerSize;
        private int _baseDialogueBodySize;
        private int _baseToastSize;

        private const string PrefTelemetryKey = "ow_telemetry_visible";

        public static bool LargeSubtitles
        {
            get => PlayerPrefs.GetInt(PrefLargeSubtitlesKey, 0) != 0;
            private set
            {
                PlayerPrefs.SetInt(PrefLargeSubtitlesKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public RectTransform MoneyPillRect => moneyPillRect;
        public bool IsTelemetryVisible => telemetryPanel != null && telemetryPanel.activeSelf;

        public void SetLargeSubtitles(bool large)
        {
            LargeSubtitles = large;
            ApplySubtitleSize();
        }

        public void ApplySubtitleSize()
        {
            bool large = LargeSubtitles;
            if (dialogueSpeakerText != null)
            {
                if (_baseDialogueSpeakerSize <= 0) _baseDialogueSpeakerSize = Mathf.Max(18, dialogueSpeakerText.fontSize);
                dialogueSpeakerText.fontSize = large ? Mathf.RoundToInt(_baseDialogueSpeakerSize * 1.22f) : _baseDialogueSpeakerSize;
            }
            if (dialogueBodyText != null)
            {
                if (_baseDialogueBodySize <= 0) _baseDialogueBodySize = Mathf.Max(18, dialogueBodyText.fontSize);
                int target = large ? Mathf.RoundToInt(_baseDialogueBodySize * 1.26f) : _baseDialogueBodySize;
                dialogueBodyText.fontSize = target;
                dialogueBodyText.resizeTextForBestFit = true;
                dialogueBodyText.resizeTextMinSize = Mathf.Max(14, _baseDialogueBodySize - 4);
                dialogueBodyText.resizeTextMaxSize = target;
            }
            if (statusToastText != null)
            {
                if (_baseToastSize <= 0) _baseToastSize = Mathf.Max(16, statusToastText.fontSize);
                int target = large ? Mathf.RoundToInt(_baseToastSize * 1.20f) : _baseToastSize;
                statusToastText.fontSize = target;
            }
        }

        public void SetTelemetryVisible(bool visible)
        {
            if (telemetryPanel != null)
            {
                telemetryPanel.SetActive(visible);
            }
            PlayerPrefs.SetInt(PrefTelemetryKey, visible ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetLegacyTopRightUtilityVisible(bool visible)
        {
            if (graphicsTierButton != null) graphicsTierButton.gameObject.SetActive(visible);
            if (resetSaveButton != null) resetSaveButton.gameObject.SetActive(visible);
        }

        public void SetInteractBaseY(float baseY)
        {
            _interactBaseY = baseY;
        }

        public void SetHudVisible(bool visible, float fadeSeconds = 0.25f)
        {
            if (_hudRootGroup == null)
            {
                Transform safeArea = transform.Find("SafeAreaRoot");
                GameObject targetGo = safeArea != null ? safeArea.gameObject : gameObject;
                _hudRootGroup = EnsureCanvasGroup(targetGo);
            }

            if (_hudFadeRoutine != null)
            {
                StopCoroutine(_hudFadeRoutine);
                _hudFadeRoutine = null;
            }

            if (fadeSeconds <= 0.01f || !isActiveAndEnabled)
            {
                _hudRootGroup.alpha = visible ? 1f : 0f;
                _hudRootGroup.interactable = visible;
                _hudRootGroup.blocksRaycasts = visible;
                return;
            }

            _hudFadeRoutine = StartCoroutine(FadeHudRoutine(visible, fadeSeconds));
        }

        private IEnumerator FadeHudRoutine(bool visible, float duration)
        {
            if (_hudRootGroup == null) yield break;
            if (!visible)
            {
                _hudRootGroup.interactable = false;
                _hudRootGroup.blocksRaycasts = false;
            }

            float start = _hudRootGroup.alpha;
            float end = visible ? 1f : 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                _hudRootGroup.alpha = Mathf.Lerp(start, end, t);
                yield return null;
            }

            _hudRootGroup.alpha = end;
            _hudRootGroup.interactable = visible;
            _hudRootGroup.blocksRaycasts = visible;
            _hudFadeRoutine = null;
        }

        // Interact prompt 0.15 s fade/slide state
        private CanvasGroup _interactCanvasGroup;
        private RectTransform _interactRect;
        private float _interactBaseY = 64f;
        private bool _interactDesiredVisible;
        private float _interactAnimT;

        // Objective card 10 s idle fade state
        private float _objectiveUnchangedSeconds;

        public void WireReferences(
            GameObject onFootRoot,
            GameObject drivingRoot,
            Button interactBtn,
            Text interactLbl,
            HoldButton steerL,
            HoldButton steerR,
            HoldButton gasBtn,
            HoldButton brakeBtn,
            Button exitBtn,
            Text exitLbl,
            Text speedLbl,
            Text titleLbl,
            Text objectiveLbl,
            GameObject timerBox,
            Text timerLbl,
            GameObject tailBox,
            Text tailLbl,
            Image tailBg,
            Text toastLbl,
            Text hintLbl,
            GameObject dlgPanel,
            Text dlgSpeaker,
            Text dlgBody,
            Button dlgContinue,
            Text dlgContinueLbl,
            GameObject failBox,
            Text failTitle,
            Text failReason,
            Button retryBtn,
            Text retryLbl,
            GameObject bnrPanel,
            Text bnrText,
            Button gfxBtn,
            Text gfxLbl,
            Button resetBtn,
            Text resetLbl,
            GameObject perfPanel,
            Text perfLbl)
        {
            onFootControlsRoot = onFootRoot;
            drivingControlsRoot = drivingRoot;
            interactButton = interactBtn;
            interactButtonLabel = interactLbl;
            steerLeftButton = steerL;
            steerRightButton = steerR;
            gasButton = gasBtn;
            brakeButton = brakeBtn;
            exitCarButton = exitBtn;
            exitCarLabel = exitLbl;
            speedText = speedLbl;
            missionTitleText = titleLbl;
            missionObjectiveText = objectiveLbl;
            timerContainer = timerBox;
            timerText = timerLbl;
            tailWarningContainer = tailBox;
            tailWarningText = tailLbl;
            tailWarningBackground = tailBg;
            statusToastText = toastLbl;
            editorHintText = hintLbl;
            dialoguePanel = dlgPanel;
            dialogueSpeakerText = dlgSpeaker;
            dialogueBodyText = dlgBody;
            dialogueContinueButton = dlgContinue;
            dialogueContinueLabel = dlgContinueLbl;
            failedPanel = failBox;
            failedTitleText = failTitle;
            failedReasonText = failReason;
            retryButton = retryBtn;
            retryButtonLabel = retryLbl;
            bannerPanel = bnrPanel;
            bannerText = bnrText;
            graphicsTierButton = gfxBtn;
            graphicsTierLabel = gfxLbl;
            resetSaveButton = resetBtn;
            resetSaveLabel = resetLbl;
            telemetryPanel = perfPanel;
            telemetryText = perfLbl;
        }

        public void WireOpenWorldReferences(
            CanvasGroup objCardGroup,
            Text jobLineLbl,
            Button btnCancelJob,
            Text lblCancelJob,
            Text clockLbl,
            RectTransform moneyRect,
            Text moneyLbl,
            Text moneyDeltaLbl,
            Image energyFill,
            GameObject tiredBadge,
            Text tiredLbl,
            HoldButton sprintBtn,
            Text sprintLbl,
            HoldButton handbrakeBtn,
            Text handbrakeLbl,
            Button btnPhone,
            Text lblPhone,
            Image speedRingImg,
            Text gearLbl,
            Image fuelFill)
        {
            objectiveCardCanvasGroup = objCardGroup;
            jobObjectiveText = jobLineLbl;
            cancelJobButton = btnCancelJob;
            cancelJobButtonLabel = lblCancelJob;
            clockText = clockLbl;
            moneyPillRect = moneyRect;
            moneyText = moneyLbl;
            moneyDeltaPopText = moneyDeltaLbl;
            energyFillImage = energyFill;
            tiredBadgeObject = tiredBadge;
            tiredBadgeText = tiredLbl;
            sprintButton = sprintBtn;
            sprintButtonLabel = sprintLbl;
            handbrakeButton = handbrakeBtn;
            handbrakeLabel = handbrakeLbl;
            phoneButton = btnPhone;
            phoneButtonLabel = lblPhone;
            speedRingFillImage = speedRingImg;
            gearText = gearLbl;
            fuelFillImage = fuelFill;
        }

        private void Start()
        {
            if (interactButton != null)
            {
                _interactRect = interactButton.GetComponent<RectTransform>();
                if (_interactRect != null)
                {
                    _interactBaseY = _interactRect.anchoredPosition.y;
                }
                _interactCanvasGroup = interactButton.GetComponent<CanvasGroup>();
                if (_interactCanvasGroup == null)
                {
                    _interactCanvasGroup = interactButton.gameObject.AddComponent<CanvasGroup>();
                }
            }

            BuildRuntimeHealthAndDamageHud();
            BindButtons();
            SubscribeEvents();
            RefreshStaticLabels();
            SyncInitialState();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            if (_damageVignetteSprite != null) Destroy(_damageVignetteSprite);
            if (_damageVignetteTex != null) Destroy(_damageVignetteTex);
        }

        private void BindButtons()
        {
            if (interactButton != null)
            {
                interactButton.onClick.AddListener(() =>
                {
                    if (InputHub.Instance != null) InputHub.Instance.TriggerTouchInteract();
                });
            }

            if (exitCarButton != null)
            {
                exitCarButton.onClick.AddListener(() =>
                {
                    if (InputHub.Instance != null) InputHub.Instance.TriggerTouchExitVehicle();
                });
            }

            if (phoneButton != null)
            {
                phoneButton.onClick.AddListener(() =>
                {
                    if (InputHub.Instance != null) InputHub.Instance.TriggerTouchPhone();
                });
            }

            if (cancelJobButton != null)
            {
                cancelJobButton.onClick.AddListener(() =>
                {
                    if (JobManager.Instance != null && JobManager.Instance.HasActiveJob)
                    {
                        JobManager.Instance.CancelActiveJob(silent: false);
                    }
                    else if (MissionManager.Instance != null && MissionManager.Instance.ActiveMission != null && !MissionManager.Instance.IsInFreeRoam)
                    {
                        MissionManager.Instance.CancelActiveMission(notifyToast: true);
                    }
                });
            }

            if (dialogueContinueButton != null)
            {
                dialogueContinueButton.onClick.AddListener(() =>
                {
                    if (InputHub.Instance != null) InputHub.Instance.TriggerTouchContinueDialogue();
                });

                if (dialoguePanel != null && dialoguePanel.transform.Find("Btn_SkipDialogue") == null)
                {
                    OurWorldUiKit.EnsureInitialized();
                    Transform host = dialogueContinueButton.transform.parent;
                    _dialogueSkipButton = OurWorldUiKit.CreatePillButton(
                        "Btn_SkipDialogue",
                        host,
                        LocalizationService.IsEnglish ? "⏭ Skip" : "⏭ Geç",
                        18,
                        OurWorldUiKit.SurfaceBg,
                        OurWorldUiKit.TextSecondary,
                        OurWorldUiKit.BorderSubtle,
                        out _dialogueSkipLabel,
                        () => MissionManager.Instance?.SkipDialogue());

                    RectTransform contRt = dialogueContinueButton.GetComponent<RectTransform>();
                    RectTransform skipRt = (RectTransform)_dialogueSkipButton.transform;
                    if (contRt != null)
                    {
                        skipRt.anchorMin = contRt.anchorMin;
                        skipRt.anchorMax = contRt.anchorMax;
                        skipRt.pivot = contRt.pivot;
                        float skipW = Mathf.Clamp(contRt.sizeDelta.x * 0.72f, 118f, 156f);
                        float skipH = Mathf.Max(44f, contRt.sizeDelta.y);
                        skipRt.sizeDelta = new Vector2(skipW, skipH);

                        if (Mathf.Abs(contRt.anchorMin.x - 0.5f) < 0.08f && Mathf.Abs(contRt.anchoredPosition.x) < 40f)
                        {
                            contRt.anchoredPosition += new Vector2(72f, 0f);
                            skipRt.anchoredPosition = contRt.anchoredPosition - new Vector2(contRt.sizeDelta.x * 0.5f + skipW * 0.5f + 12f, 0f);
                        }
                        else
                        {
                            skipRt.anchoredPosition = contRt.anchoredPosition - new Vector2(contRt.sizeDelta.x + 12f, 0f);
                        }
                    }
                }
            }

            if (objectiveCardCanvasGroup != null)
            {
                objectiveCardCanvasGroup.interactable = true;
                objectiveCardCanvasGroup.blocksRaycasts = true;
                Image cardImg = objectiveCardCanvasGroup.GetComponent<Image>();
                if (cardImg != null) cardImg.raycastTarget = true;
                Button cardTap = objectiveCardCanvasGroup.GetComponent<Button>();
                if (cardTap == null)
                {
                    cardTap = objectiveCardCanvasGroup.gameObject.AddComponent<Button>();
                    cardTap.transition = Selectable.Transition.ColorTint;
                    if (cardImg != null) cardTap.targetGraphic = cardImg;
                }
                cardTap.onClick.AddListener(() => MissionHubPanel.OpenToTab(0));
            }

            if (retryButton != null)
            {
                retryButton.onClick.AddListener(() =>
                {
                    AnimateOverlayPanel(failedPanel, opening: false, ref _failAnimRoutine);
                    if (MissionManager.Instance != null) MissionManager.Instance.RetryCurrentMission();
                });

                if (failedPanel != null && failedPanel.transform.Find("Btn_FailExitFreeRoam") == null)
                {
                    OurWorldUiKit.EnsureInitialized();
                    Button exitFreeBtn = OurWorldUiKit.CreatePillButton(
                        "Btn_FailExitFreeRoam",
                        retryButton.transform.parent,
                        LocalizationService.IsEnglish ? "Free Roam (Cancel)" : "Serbest Dolaş (İptal)",
                        20,
                        OurWorldUiKit.SurfaceBg,
                        OurWorldUiKit.TextPrimary,
                        OurWorldUiKit.BorderSubtle,
                        out _failExitFreeRoamLabel,
                        () =>
                        {
                            AnimateOverlayPanel(failedPanel, opening: false, ref _failAnimRoutine);
                            MissionManager.Instance?.CancelActiveMission(notifyToast: true);
                        });
                    RectTransform retryRt = retryButton.GetComponent<RectTransform>();
                    RectTransform exitRt = (RectTransform)exitFreeBtn.transform;
                    if (retryRt != null)
                    {
                        exitRt.anchorMin = retryRt.anchorMin;
                        exitRt.anchorMax = retryRt.anchorMax;
                        exitRt.pivot = retryRt.pivot;
                        exitRt.sizeDelta = new Vector2(Mathf.Max(220f, retryRt.sizeDelta.x), Mathf.Max(46f, retryRt.sizeDelta.y * 0.88f));
                        exitRt.anchoredPosition = retryRt.anchoredPosition + new Vector2(0f, -(retryRt.sizeDelta.y + 12f));
                    }
                }
            }

            if (graphicsTierButton != null)
            {
                graphicsTierButton.onClick.AddListener(() =>
                {
                    if (GraphicsProfileManager.Instance != null) GraphicsProfileManager.Instance.CycleTier();
                });
            }

            if (resetSaveButton != null)
            {
                resetSaveButton.onClick.AddListener(() =>
                {
                    if (failedPanel != null) failedPanel.SetActive(false);
                    if (JobManager.Instance != null && JobManager.Instance.HasActiveJob)
                    {
                        JobManager.Instance.CancelActiveJob(silent: true);
                    }
                    if (MissionManager.Instance != null) MissionManager.Instance.ResetProgressAndRestart();
                });
            }

            if (telemetryPanel != null)
            {
                Button perfTap = telemetryPanel.GetComponent<Button>();
                if (perfTap != null)
                {
                    perfTap.onClick.AddListener(HandleExportPerfReport);
                }
            }

            if (steerLeftButton != null) steerLeftButton.OnStateChanged += pressed => { if (InputHub.Instance != null) InputHub.Instance.SetTouchSteerLeft(pressed); };
            if (steerRightButton != null) steerRightButton.OnStateChanged += pressed => { if (InputHub.Instance != null) InputHub.Instance.SetTouchSteerRight(pressed); };
            if (gasButton != null) gasButton.OnStateChanged += pressed => { if (InputHub.Instance != null) InputHub.Instance.SetTouchGas(pressed); };
            if (brakeButton != null) brakeButton.OnStateChanged += pressed => { if (InputHub.Instance != null) InputHub.Instance.SetTouchBrake(pressed); };
            if (handbrakeButton != null) handbrakeButton.OnStateChanged += pressed => { if (InputHub.Instance != null) InputHub.Instance.SetTouchHandbrake(pressed); };
            if (sprintButton != null) sprintButton.OnStateChanged += pressed => { if (InputHub.Instance != null) InputHub.Instance.SetTouchSprint(pressed); };
        }

        private void SubscribeEvents()
        {
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnModeChanged += HandleModeChanged;
                PlayerModeController.Instance.OnInteractableChanged += HandleInteractableChanged;
                PlayerModeController.Instance.OnStatusMessage += ShowToast;
            }

            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.OnObjectiveChanged += HandleObjectiveChanged;
                MissionManager.Instance.OnDialogueLineShown += HandleDialogueLineShown;
                MissionManager.Instance.OnDialogueChoicesShown += HandleDialogueChoicesShown;
                MissionManager.Instance.OnDialogueClosed += HandleDialogueClosed;
                MissionManager.Instance.OnMissionCompletedBanner += HandleMissionCompletedBanner;
                MissionManager.Instance.OnMissionFailed += HandleMissionFailed;
                MissionManager.Instance.OnTailStatusChanged += HandleTailStatusChanged;
            }

            if (JobManager.Instance != null)
            {
                JobManager.Instance.OnJobStateChanged += HandleJobStateChanged;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnMoneyChanged += HandleMoneyChanged;
            }

            if (PlayerNeedsController.Instance != null)
            {
                PlayerNeedsController.Instance.OnEnergyChanged += HandleEnergyChanged;
                PlayerNeedsController.Instance.OnHealthChanged += HandleHealthChanged;
                PlayerNeedsController.Instance.OnHungerChanged += HandleHungerChanged;
            }

            PlayerBackpackInventory.EnsureInstance().OnInventoryChanged += RefreshBackpackHudButton;

            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.OnTierChanged += HandleGraphicsTierChanged;
            }

            if (PerformanceMonitor.Instance != null)
            {
                PerformanceMonitor.Instance.OnTelemetryUpdated += HandleTelemetryUpdated;
            }

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnTogglePerfOverlayPressed += ToggleTelemetryPanel;
                InputHub.Instance.OnCycleGraphicsPressed += HandleCycleGraphicsShortcut;
                InputHub.Instance.OnExportPerfReportPressed += HandleExportPerfReport;
            }

            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            }

            ResponsiveTabletLayout.LayoutChanged += HandleResponsiveLayoutChanged;
        }

        private void UnsubscribeEvents()
        {
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnModeChanged -= HandleModeChanged;
                PlayerModeController.Instance.OnInteractableChanged -= HandleInteractableChanged;
                PlayerModeController.Instance.OnStatusMessage -= ShowToast;
            }

            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.OnObjectiveChanged -= HandleObjectiveChanged;
                MissionManager.Instance.OnDialogueLineShown -= HandleDialogueLineShown;
                MissionManager.Instance.OnDialogueChoicesShown -= HandleDialogueChoicesShown;
                MissionManager.Instance.OnDialogueClosed -= HandleDialogueClosed;
                MissionManager.Instance.OnMissionCompletedBanner -= HandleMissionCompletedBanner;
                MissionManager.Instance.OnMissionFailed -= HandleMissionFailed;
                MissionManager.Instance.OnTailStatusChanged -= HandleTailStatusChanged;
            }

            if (JobManager.Instance != null)
            {
                JobManager.Instance.OnJobStateChanged -= HandleJobStateChanged;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnMoneyChanged -= HandleMoneyChanged;
            }

            if (PlayerNeedsController.Instance != null)
            {
                PlayerNeedsController.Instance.OnEnergyChanged -= HandleEnergyChanged;
                PlayerNeedsController.Instance.OnHealthChanged -= HandleHealthChanged;
                PlayerNeedsController.Instance.OnHungerChanged -= HandleHungerChanged;
            }

            if (PlayerBackpackInventory.Instance != null)
            {
                PlayerBackpackInventory.Instance.OnInventoryChanged -= RefreshBackpackHudButton;
            }

            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.OnTierChanged -= HandleGraphicsTierChanged;
            }

            if (PerformanceMonitor.Instance != null)
            {
                PerformanceMonitor.Instance.OnTelemetryUpdated -= HandleTelemetryUpdated;
            }

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnTogglePerfOverlayPressed -= ToggleTelemetryPanel;
                InputHub.Instance.OnCycleGraphicsPressed -= HandleCycleGraphicsShortcut;
                InputHub.Instance.OnExportPerfReportPressed -= HandleExportPerfReport;
            }

            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }

            ResponsiveTabletLayout.LayoutChanged -= HandleResponsiveLayoutChanged;
        }

        private void HandleCycleGraphicsShortcut()
        {
            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.CycleTier();
            }
        }

        private void HandleLanguageChanged(string _)
        {
            _tennisHudRevision = -1;
            RefreshStaticLabels();
            if (MissionManager.Instance != null)
            {
                HandleObjectiveChanged(MissionManager.Instance.ActiveMission, MissionManager.Instance.CurrentStep);
            }
            IsolateFrequentHudSubCanvases();
            HandleJobStateChanged();
        }

        private void SyncInitialState()
        {
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
            if (failedPanel != null) failedPanel.SetActive(false);
            if (bannerPanel != null) bannerPanel.SetActive(false);
            if (timerContainer != null) timerContainer.SetActive(false);
            if (tailWarningContainer != null) tailWarningContainer.SetActive(false);
            if (statusToastText != null) statusToastText.gameObject.SetActive(false);
            if (moneyDeltaPopText != null) moneyDeltaPopText.gameObject.SetActive(false);
            // The FPS panel setting used to be forgotten on every restart; it is now remembered.
            if (telemetryPanel != null) telemetryPanel.SetActive(PlayerPrefs.GetInt(PrefTelemetryKey, 0) != 0);

            if (SaveManager.Instance != null && moneyText != null)
            {
                moneyText.text = $"₺ {SaveManager.Instance.Data.money}";
            }

            if (PlayerNeedsController.Instance != null)
            {
                HandleEnergyChanged(PlayerNeedsController.Instance.Energy, PlayerNeedsController.Instance.IsTired);
                HandleHealthChanged(PlayerNeedsController.Instance.Health, 0f);
                HandleHungerChanged(PlayerNeedsController.Instance.Hunger, PlayerNeedsController.Instance.IsHungry);
            }
            RefreshBackpackHudButton();

            if (PlayerModeController.Instance != null)
            {
                HandleModeChanged(PlayerModeController.Instance.CurrentMode);
                HandleInteractableChanged(PlayerModeController.Instance.NearestInteractable);
            }

            if (MissionManager.Instance != null)
            {
                HandleObjectiveChanged(MissionManager.Instance.ActiveMission, MissionManager.Instance.CurrentStep);
            }
            IsolateFrequentHudSubCanvases();

            HandleJobStateChanged();

            if (GraphicsProfileManager.Instance != null)
            {
                HandleGraphicsTierChanged(GraphicsProfileManager.Instance.CurrentTier);
            }

            if (editorHintText != null)
            {
#if UNITY_EDITOR
                editorHintText.gameObject.SetActive(true);
#else
                editorHintText.gameObject.SetActive(false);
#endif
            }
        }

        private void IsolateFrequentHudSubCanvases()
        {
            TryAddNonInteractiveSubCanvas(clockText != null ? clockText.gameObject : null);
            TryAddNonInteractiveSubCanvas(timerContainer);
            TryAddNonInteractiveSubCanvas(telemetryPanel);
            if (speedRingFillImage != null && speedRingFillImage.transform.parent != null)
            {
                TryAddNonInteractiveSubCanvas(speedRingFillImage.transform.parent.gameObject);
            }
            else if (speedText != null)
            {
                TryAddNonInteractiveSubCanvas(speedText.gameObject);
            }
        }

        private static void TryAddNonInteractiveSubCanvas(GameObject target)
        {
            if (target == null) return;
            if (target.GetComponent<Canvas>() != null) return;
            // Never place a sub-Canvas without GraphicRaycaster over interactive Selectables (Buttons/Sliders).
            if (target.GetComponentInChildren<Selectable>(true) != null) return;
            Canvas sub = target.AddComponent<Canvas>();
            sub.overrideSorting = false;
        }

        private void RefreshStaticLabels()
        {
            if (exitCarLabel != null)
            {
                bool cycling = PlayerModeController.Instance != null &&
                               PlayerModeController.Instance.CurrentMode == ControlMode.Cycling;
                exitCarLabel.text = cycling ? LocalizationService.Tr(RidingMotorcycle ? "ui.btn.exit_motorcycle" : "ui.btn.exit_bike") :
                    LocalizationService.Tr("ui.btn.exit_car", "İn");
            }
            if (dialogueContinueLabel != null) dialogueContinueLabel.text = LocalizationService.Tr("ui.btn.continue", "Devam");
            if (_dialogueSkipLabel != null) _dialogueSkipLabel.text = LocalizationService.IsEnglish ? "⏭ Skip" : "⏭ Geç";
            if (failedTitleText != null) failedTitleText.text = LocalizationService.Tr("ui.hud.mission_failed", "Görev Başarısız");
            if (retryButtonLabel != null) retryButtonLabel.text = LocalizationService.Tr("ui.btn.retry", "Tekrar Dene");
            if (resetSaveLabel != null) resetSaveLabel.text = LocalizationService.Tr("ui.btn.reset_save", "Sıfırla");
            if (sprintButtonLabel != null) sprintButtonLabel.text = LocalizationService.Tr("ui.btn.sprint", "Koş");
            if (_hungerLabelText != null) _hungerLabelText.text = "●";
            RefreshBackpackHudButton();
            if (handbrakeLabel != null) handbrakeLabel.text = LocalizationService.Tr("ui.btn.handbrake", "El Freni");
            if (phoneButtonLabel != null)
            {
                string rawPhone = LocalizationService.Tr("ui.btn.phone", "Rehber");
                phoneButtonLabel.text = rawPhone.Replace(" (M)", string.Empty);
            }
            if (cancelJobButtonLabel != null) cancelJobButtonLabel.text = LocalizationService.Tr("ui.btn.cancel", "İptal");
            if (_failExitFreeRoamLabel != null)
            {
                _failExitFreeRoamLabel.text = LocalizationService.IsEnglish ? "Free Roam (Cancel)" : "Serbest Dolaş (İptal)";
            }
            RefreshCancelButtonState();
            if (tiredBadgeText != null) tiredBadgeText.text = LocalizationService.Tr("ui.needs.tired_badge", "Yorgun");

            if (GraphicsProfileManager.Instance != null)
            {
                HandleGraphicsTierChanged(GraphicsProfileManager.Instance.CurrentTier);
            }

            if (PlayerModeController.Instance != null)
            {
                UpdateInteractPromptLabel(PlayerModeController.Instance.NearestInteractable);
            }
        }

        private int _lastClockMinute = -1;
        private int _lastTimerTotalSec = -1;
        private int _lastDisplayedSpeedKmh = -999;
        private int _lastDisplayedGear = -999;

        private void Update()
        {
            float unscaledDt = Time.unscaledDeltaTime;

            // 1. Game Clock (only allocate & dirty Text when the displayed minute changes!)
            if (clockText != null && DayNightCycle.Instance != null)
            {
                int clockMin = Mathf.FloorToInt(DayNightCycle.Instance.CurrentHour * 60f);
                if (clockMin != _lastClockMinute)
                {
                    _lastClockMinute = clockMin;
                    clockText.text = DayNightCycle.Instance.GetFormattedTime();
                }
            }

            // 1b. Red damage vignette decay + low-HP heartbeat pulse
            if (_damageVignetteImage != null)
            {
                if (_damageFlashAlpha > 0f)
                {
                    _damageFlashAlpha = Mathf.Max(0f, _damageFlashAlpha - unscaledDt * 1.45f);
                }
                float lowPulse = _currentHealth <= 30f && _currentHealth > 0f
                    ? (0.14f + Mathf.Sin(Time.unscaledTime * 5.2f) * 0.08f) * Mathf.InverseLerp(30f, 5f, _currentHealth)
                    : 0f;
                float finalAlpha = Mathf.Clamp01(Mathf.Max(_damageFlashAlpha, lowPulse));
                bool active = finalAlpha > 0.005f;
                if (_damageVignetteImage.gameObject.activeSelf != active)
                {
                    _damageVignetteImage.gameObject.SetActive(active);
                }
                if (active)
                {
                    _damageVignetteImage.color = new Color(0.86f, 0.08f, 0.10f, finalAlpha);
                }
            }

            // 2. Countdown Timer (Story Mission timer or Side-Job timer)
            MissionManager mm = MissionManager.Instance;
            JobManager jm = JobManager.Instance;

            bool showMissionTimer = mm != null && mm.HasActiveTimer && !mm.IsFailed;
            bool showJobTimer = !showMissionTimer && jm != null && jm.HasJobTimer;
            bool showAnyTimer = showMissionTimer || showJobTimer;

            if (timerContainer != null && timerText != null)
            {
                if (timerContainer.activeSelf != showAnyTimer)
                {
                    timerContainer.SetActive(showAnyTimer);
                }

                if (showAnyTimer)
                {
                    float rem = showMissionTimer ? mm.RemainingTime : jm.JobRemainingTime;
                    int totalSec = Mathf.CeilToInt(Mathf.Max(0f, rem));
                    if (totalSec != _lastTimerTotalSec)
                    {
                        _lastTimerTotalSec = totalSec;
                        int mins = totalSec / 60;
                        int secs = totalSec % 60;
                        timerText.text = $"{mins:00}:{secs:00}";
                    }
                    Color targetTimerCol = rem <= 15f ? DangerRedColor : OffWhiteColor;
                    if (timerText.color != targetTimerCol) timerText.color = targetTimerCol;
                }
            }

            // 3. Circular Speedometer + Gear + Fuel Bar while driving
            PlayerModeController player = PlayerModeController.Instance;
            UpdateCycleStyle(player != null && !player.IsModalLocked ? player.CurrentBicycle : null);
            if (player != null && player.CurrentBicycle != null)
            {
                float kmh = player.CurrentBicycle.SpeedKmh;
                int kmhInt = Mathf.RoundToInt(kmh);
                if (speedText != null && kmhInt != _lastDisplayedSpeedKmh)
                {
                    _lastDisplayedSpeedKmh = kmhInt;
                    speedText.text = kmhInt.ToString();
                }
                if (speedRingFillImage != null)
                {
                    float bikeFill = Mathf.Clamp01(kmh / player.CurrentBicycle.MaxSpeedKmh) * 0.75f;
                    if (Mathf.Abs(speedRingFillImage.fillAmount - bikeFill) >= 0.002f)
                        speedRingFillImage.fillAmount = bikeFill;
                }
            }
            else if (player != null && player.IsDriving && player.CurrentVehicle != null)
            {
                var veh = player.CurrentVehicle;
                float kmhFloat = veh.SpeedKmh;
                int kmh = Mathf.RoundToInt(kmhFloat);
                int curGear = veh.CurrentGear;

                if (speedText != null && (kmh != _lastDisplayedSpeedKmh || curGear != _lastDisplayedGear))
                {
                    _lastDisplayedSpeedKmh = kmh;
                    _lastDisplayedGear = curGear;
                    string gear = curGear < 0 ? "R" : (curGear == 0 ? "N" : $"D{curGear}");
                    if (gearText != null)
                    {
                        speedText.text = kmh.ToString();
                        gearText.text = gear;
                    }
                    else
                    {
                        speedText.text = $"{kmh} {LocalizationService.Tr("ui.hud.speed_unit", "km/s")}  {gear}";
                    }
                }

                if (speedRingFillImage != null)
                {
                    float targetFill = Mathf.Clamp01(kmhFloat / 150f) * 0.75f;
                    float nextFill = Mathf.Lerp(speedRingFillImage.fillAmount, targetFill, 1f - Mathf.Exp(-14f * Time.deltaTime));
                    if (Mathf.Abs(speedRingFillImage.fillAmount - nextFill) >= 0.002f)
                        speedRingFillImage.fillAmount = nextFill;
                }

                if (fuelFillImage != null)
                {
                    float f = Mathf.Clamp01(veh.Fuel);
                    if (Mathf.Abs(fuelFillImage.fillAmount - f) >= 0.002f)
                        fuelFillImage.fillAmount = f;
                    Color targetFuelCol = f < 0.18f ? DangerRedColor : AccentTealColor;
                    if (fuelFillImage.color != targetFuelCol)
                        fuelFillImage.color = targetFuelCol;
                }
            }

            if (player != null && _tennisScoreText == null && player.FootController != null && player.FootController.IsSwimming)
            {
                SetTennisScoreVisible(true);
                SetTennisScoreVisible(false);
            }

            if (player != null && _tennisScoreText != null)
            {
                if (player.CurrentTennisCourt != null)
                {
                    TennisCourt court = player.CurrentTennisCourt;
                    if (_tennisHudRevision != court.HudRevision)
                    {
                        _tennisScoreText.text = court.HudText();
                        _tennisScoreText.color = court.AcceptsHit
                            ? new Color(0.54f, 0.98f, 0.90f, 1f)
                            : new Color(0.95f, 0.97f, 1.0f, 1f);
                        CacheSportActionButtons();
                        if (_attackBtnLabel != null) _attackBtnLabel.text = court.PrimaryButtonLabel();
                        if (_jumpBtnObject != null) _jumpBtnObject.SetActive(court.HasSecondaryAction);
                        if (_jumpBtnLabel != null && court.HasSecondaryAction) _jumpBtnLabel.text = court.SecondaryButtonLabel();
                        _tennisHudRevision = court.HudRevision;
                    }
                    UpdateSportMeterVisuals(court.GetHudMeterState());
                }
                else if (player.CurrentArenaSport != null && !(player.CurrentArenaSport is TacticalArenaMatch))
                {
                    IPlayableSportArena arena = player.CurrentArenaSport;
                    if (_tennisHudRevision != arena.HudRevision)
                    {
                        _tennisScoreText.text = arena.HudText();
                        _tennisScoreText.color = arena.AcceptsPrimaryAction
                            ? new Color(0.54f, 0.98f, 0.90f, 1f)
                            : new Color(0.95f, 0.97f, 1.0f, 1f);
                        CacheSportActionButtons();
                        if (_attackBtnLabel != null) _attackBtnLabel.text = arena.PrimaryButtonLabel();
                        if (_jumpBtnObject != null) _jumpBtnObject.SetActive(arena.HasSecondaryAction);
                        if (_jumpBtnLabel != null && arena.HasSecondaryAction) _jumpBtnLabel.text = arena.SecondaryButtonLabel();
                        _tennisHudRevision = arena.HudRevision;
                    }
                    UpdateSportMeterVisuals(arena.GetHudMeterState());
                }
                else if (player.FootController != null && player.FootController.IsSwimming)
                {
                    bool lowOxy = player.FootController.SwimOxygen01 < 0.30f;
                    var swimState = new SportHudMeterState
                    {
                        ShowPrimaryBar = !OurWorld.Diving.DiveSystem.Active && (player.FootController.IsUnderwater || player.FootController.SwimOxygen01 < 0.99f),
                        PrimaryFill01 = player.FootController.SwimOxygen01,
                        PrimaryColor = lowOxy ? DangerRedColor : new Color(0.24f, 0.88f, 0.98f),
                        PrimaryLabel = lowOxy ? "NEFES AZALIYOR · YÜZEYE ÇIK!" : "OKSİJEN",
                        ShowSweetSpot = false,
                        ShowStaminaBar = false
                    };
                    UpdateSportMeterVisuals(swimState);
                }
                else if (_sportMeterRoot != null && _sportMeterRoot.activeSelf)
                {
                    _sportMeterRoot.SetActive(false);
                }
            }

            if (_divingLabels != OurWorld.Diving.DiveSystem.Active) { CacheSportActionButtons(); ApplyFootActionLabels(); }

            // 4. Interact prompt pill 0.15 s fade + vertical slide
            UpdateInteractPillAnimation(unscaledDt);

            // 5. Objective card 10 s idle fade to 50% alpha
            UpdateObjectiveCardIdleFade(unscaledDt);
        }

        private bool _ownControls;

        /// <summary>Fades the action buttons without touching their active state, which several other modes manage.</summary>
        private void ShowFootActions(bool show)
        {
            if (onFootControlsRoot == null) return;
            foreach (string n in new[] { "Btn_Sprint", "Btn_Attack", "Btn_Jump", "MobileGtaTacticalBar" })
            {
                Transform t = onFootControlsRoot.transform.Find(n);
                if (t == null) continue;
                CanvasGroup g = t.GetComponent<CanvasGroup>();
                if (g == null) g = t.gameObject.AddComponent<CanvasGroup>();
                g.alpha = show ? 1f : 0f;
                g.blocksRaycasts = g.interactable = show;
            }
        }

        private void UpdateInteractPillAnimation(float dt)
        {
            bool onBus = IslandBusSystem.Instance != null && IslandBusSystem.Instance.IsPlayerOnBus;
            if (onFootControlsRoot != null)
            {
                PlayerModeController pm = PlayerModeController.Instance;
                bool wantOnFoot = !onBus && pm != null &&
                                  pm.CurrentMode != ControlMode.Driving &&
                                  pm.CurrentMode != ControlMode.Cycling;
                if (onFootControlsRoot.activeSelf != wantOnFoot) onFootControlsRoot.SetActive(wantOnFoot);
            }
            bool ownControls = ActivityHud.OwnControls;
            if (_ownControls != ownControls) { _ownControls = ownControls; ShowFootActions(!ownControls); }
            onBus |= ownControls; // no interact pill here either
            if (onBus && interactButton != null && interactButton.gameObject.activeSelf)
            {
                interactButton.gameObject.SetActive(false);
            }

            if (interactButton == null || _interactCanvasGroup == null || dt <= 0f || onBus)
            {
                return;
            }

            float target = _interactDesiredVisible ? 1f : 0f;
            if (Mathf.Approximately(_interactAnimT, target))
            {
                if (!_interactDesiredVisible && interactButton.gameObject.activeSelf)
                {
                    interactButton.gameObject.SetActive(false);
                }
                return;
            }

            if (_interactDesiredVisible && !interactButton.gameObject.activeSelf)
            {
                interactButton.gameObject.SetActive(true);
            }

            _interactAnimT = Mathf.MoveTowards(_interactAnimT, target, dt / 0.15f);
            float smooth = Mathf.SmoothStep(0f, 1f, _interactAnimT);
            _interactCanvasGroup.alpha = smooth;
            _interactCanvasGroup.blocksRaycasts = _interactDesiredVisible;

            if (_interactRect != null)
            {
                bool drivingPrompt = PlayerModeController.Instance != null &&
                                     PlayerModeController.Instance.CurrentMode == ControlMode.Driving;
                float effectiveBaseY = drivingPrompt ? _interactBaseY + 108f : _interactBaseY;
                Vector2 pos = _interactRect.anchoredPosition;
                pos.y = Mathf.Lerp(effectiveBaseY - 14f, effectiveBaseY, smooth);
                _interactRect.anchoredPosition = pos;
            }

            if (!_interactDesiredVisible && _interactAnimT <= 0.001f)
            {
                interactButton.gameObject.SetActive(false);
            }
        }

        private string _lastObjTitle, _lastObjText, _lastJobObjText;

        private void UpdateObjectiveCardIdleFade(float dt)
        {
            if (objectiveCardCanvasGroup == null || dt <= 0f) return;
            if (ResponsiveTabletLayout.MissionCardHidden) { objectiveCardCanvasGroup.alpha = 0f; return; } // the fade used to bring the card back under the scoreboard

            string mTitle = missionTitleText != null ? missionTitleText.text : string.Empty;
            string mObj = missionObjectiveText != null ? missionObjectiveText.text : string.Empty;
            string jObj = (jobObjectiveText != null && jobObjectiveText.gameObject.activeSelf) ? jobObjectiveText.text : string.Empty;
            // Compare the three texts by reference/value instead of concatenating a snapshot string every frame.
            if (!string.Equals(mTitle, _lastObjTitle, System.StringComparison.Ordinal) ||
                !string.Equals(mObj, _lastObjText, System.StringComparison.Ordinal) ||
                !string.Equals(jObj, _lastJobObjText, System.StringComparison.Ordinal))
            {
                _lastObjTitle = mTitle;
                _lastObjText = mObj;
                _lastJobObjText = jObj;
                _objectiveUnchangedSeconds = 0f;
            }
            else
            {
                _objectiveUnchangedSeconds += dt;
            }

            bool inFreeRoam = MissionManager.Instance == null || MissionManager.Instance.IsInFreeRoam;
            float idleThreshold = inFreeRoam ? 7f : 11f;
            float idleAlpha = inFreeRoam ? 0.78f : 0.88f;
            float targetAlpha = _objectiveUnchangedSeconds >= idleThreshold ? idleAlpha : 1.0f;
            objectiveCardCanvasGroup.alpha = Mathf.Lerp(objectiveCardCanvasGroup.alpha, targetAlpha, 1f - Mathf.Exp(-4f * dt));
        }

        private void HandleMoneyChanged(int newMoney)
        {
            if (moneyText != null)
            {
                moneyText.text = $"₺ {newMoney}";
            }

            int delta = SaveManager.Instance != null ? SaveManager.Instance.LastMoneyDelta : 0;
            if (delta != 0 && isActiveAndEnabled)
            {
                if (_moneyPopRoutine != null) StopCoroutine(_moneyPopRoutine);
                _moneyPopRoutine = StartCoroutine(MoneyPopRoutine(delta));
            }
        }

        private IEnumerator MoneyPopRoutine(int delta)
        {
            if (moneyDeltaPopText != null)
            {
                moneyDeltaPopText.text = delta > 0 ? $"+{delta} ₺" : $"{delta} ₺";
                moneyDeltaPopText.color = delta > 0 ? AccentTealColor : DangerRedColor;
                moneyDeltaPopText.gameObject.SetActive(true);
            }

            RectTransform deltaRt = moneyDeltaPopText != null ? moneyDeltaPopText.rectTransform : null;
            Vector2 startAnchored = new Vector2(-28f, -74f);
            const float duration = 0.85f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (moneyPillRect != null)
                {
                    float punch = t < 0.28f ? Mathf.Sin((t / 0.28f) * Mathf.PI) * 0.14f : 0f;
                    moneyPillRect.localScale = new Vector3(1f + punch, 1f + punch, 1f);
                }

                if (deltaRt != null && moneyDeltaPopText != null)
                {
                    deltaRt.anchoredPosition = startAnchored + new Vector2(0f, 18f * t);
                    Color c = moneyDeltaPopText.color;
                    c.a = 1f - Mathf.SmoothStep(0.35f, 1f, t);
                    moneyDeltaPopText.color = c;
                }

                yield return null;
            }

            if (moneyPillRect != null) moneyPillRect.localScale = Vector3.one;
            if (moneyDeltaPopText != null) moneyDeltaPopText.gameObject.SetActive(false);
            _moneyPopRoutine = null;
        }

        private void HandleEnergyChanged(float energy, bool isTired)
        {
            if (energyFillImage != null)
            {
                energyFillImage.fillAmount = Mathf.Clamp01(energy / 100f);
                energyFillImage.color = isTired ? DangerRedColor : AccentTealColor;
            }

            if (tiredBadgeObject != null)
            {
                tiredBadgeObject.SetActive(isTired);
            }
        }

        private void HandleHealthChanged(float health, float delta)
        {
            _currentHealth = Mathf.Clamp(health, 0f, 100f);
            if (_healthFillImage != null)
            {
                _healthFillImage.fillAmount = Mathf.Clamp01(_currentHealth / 100f);
                _healthFillImage.color = _currentHealth <= 30f
                    ? new Color(1.00f, 0.20f, 0.22f, 1f)
                    : new Color(0.90f, 0.24f, 0.28f, 1f);
            }
            if (_healthLabelText != null)
            {
                _healthLabelText.text = "♥";
            }
            if (delta < -0.5f)
            {
                float kick = Mathf.Clamp(Mathf.Abs(delta) / 28f, 0.28f, 0.68f);
                _damageFlashAlpha = Mathf.Max(_damageFlashAlpha, kick);
            }
        }

        private void HandleHungerChanged(float hunger, bool isHungry)
        {
            _currentHunger = Mathf.Clamp(hunger, 0f, 100f);
            if (_hungerFillImage != null)
            {
                _hungerFillImage.fillAmount = Mathf.Clamp01(_currentHunger / 100f);
                _hungerFillImage.color = isHungry
                    ? new Color(0.98f, 0.36f, 0.22f, 1f)
                    : new Color(0.98f, 0.68f, 0.18f, 1f);
            }
            RefreshBackpackHudButton();
        }

        private void RefreshBackpackHudButton()
        {
            if (_backpackHudLabel == null) return;
            bool en = LocalizationService.IsEnglish;
            int count = PlayerBackpackInventory.Instance != null ? PlayerBackpackInventory.Instance.TotalItemCount : 0;
            bool hungryWithFood = _currentHunger < 35f && count > 0;
            string prefix = en ? "Bag" : "Çanta";
            _backpackHudLabel.text = count > 0 ? $"{prefix}·{count}" : prefix;
            _backpackHudLabel.color = hungryWithFood ? new Color(1.0f, 0.86f, 0.32f, 1f) : OurWorldUiKit.TextPrimary;
            if (_backpackHudBg != null)
            {
                _backpackHudBg.color = hungryWithFood
                    ? new Color(0.24f, 0.15f, 0.05f, 0.94f)
                    : new Color(0.054f, 0.155f, 0.243f, 0.86f);
            }
        }

        private void BuildRuntimeHealthAndDamageHud()
        {
            // 1. Add sleek minimal crimson Health Bar + amber Hunger Bar above Energy bar inside compact StatusCard_TopRight
            if (energyFillImage != null && energyFillImage.transform.parent != null)
            {
                RectTransform energyTrackRt = energyFillImage.transform.parent.GetComponent<RectTransform>();
                Transform statusCard = energyTrackRt != null ? energyTrackRt.parent : null;
                if (statusCard != null && statusCard.Find("HealthTrack") == null)
                {
                    RectTransform cardRt = statusCard.GetComponent<RectTransform>();
                    if (cardRt != null)
                    {
                        cardRt.anchoredPosition = new Vector2(-18f, -14f);
                        cardRt.sizeDelta = new Vector2(308f, 80f);
                    }

                    // Stack all 3 slim horizontal micro-bars cleanly: Energy (y=7), Hunger (y=17), Health (y=27)
                    energyTrackRt.anchoredPosition = new Vector2(36f, 7f);
                    energyTrackRt.sizeDelta = new Vector2(256f, 5.5f);

                    Font uiFont = moneyText != null ? moneyText.font : OurWorldUiKit.DefaultFont;
                    Image energyTrackImg = energyTrackRt.GetComponent<Image>();

                    // Minimal "⚡" glyph left of Energy bar
                    GameObject enLblGo = new GameObject("EnergyIconLabel", typeof(RectTransform), typeof(Text));
                    enLblGo.transform.SetParent(statusCard, false);
                    RectTransform enLblRt = enLblGo.GetComponent<RectTransform>();
                    enLblRt.anchorMin = Vector2.zero;
                    enLblRt.anchorMax = Vector2.zero;
                    enLblRt.pivot = Vector2.zero;
                    enLblRt.anchoredPosition = new Vector2(16f, 3f);
                    enLblRt.sizeDelta = new Vector2(18f, 13f);
                    Text enTxt = enLblGo.GetComponent<Text>();
                    enTxt.font = uiFont;
                    enTxt.text = "⚡";
                    enTxt.fontSize = 10;
                    enTxt.fontStyle = FontStyle.Bold;
                    enTxt.alignment = TextAnchor.MiddleCenter;
                    enTxt.color = AccentTealColor;
                    enTxt.raycastTarget = false;

                    // Minimal "●" glyph + warm-amber Hunger Track
                    GameObject huLblGo = new GameObject("HungerLabel", typeof(RectTransform), typeof(Text));
                    huLblGo.transform.SetParent(statusCard, false);
                    RectTransform huLblRt = huLblGo.GetComponent<RectTransform>();
                    huLblRt.anchorMin = Vector2.zero;
                    huLblRt.anchorMax = Vector2.zero;
                    huLblRt.pivot = Vector2.zero;
                    huLblRt.anchoredPosition = new Vector2(16f, 13f);
                    huLblRt.sizeDelta = new Vector2(18f, 13f);
                    _hungerLabelText = huLblGo.GetComponent<Text>();
                    _hungerLabelText.font = uiFont;
                    _hungerLabelText.text = "●";
                    _hungerLabelText.fontSize = 10;
                    _hungerLabelText.fontStyle = FontStyle.Bold;
                    _hungerLabelText.alignment = TextAnchor.MiddleCenter;
                    _hungerLabelText.color = new Color(0.98f, 0.72f, 0.24f, 1f);
                    _hungerLabelText.raycastTarget = false;

                    GameObject huTrack = new GameObject("HungerTrack", typeof(RectTransform), typeof(Image));
                    huTrack.transform.SetParent(statusCard, false);
                    RectTransform huTrackRt = huTrack.GetComponent<RectTransform>();
                    huTrackRt.anchorMin = Vector2.zero;
                    huTrackRt.anchorMax = Vector2.zero;
                    huTrackRt.pivot = Vector2.zero;
                    huTrackRt.anchoredPosition = new Vector2(36f, 17f);
                    huTrackRt.sizeDelta = new Vector2(256f, 5.5f);
                    Image huTrackImg = huTrack.GetComponent<Image>();
                    if (energyTrackImg != null)
                    {
                        huTrackImg.sprite = energyTrackImg.sprite;
                        huTrackImg.type = energyTrackImg.type;
                    }
                    huTrackImg.color = new Color(1f, 1f, 1f, 0.13f);
                    huTrackImg.raycastTarget = false;

                    GameObject huFill = new GameObject("HungerFill", typeof(RectTransform), typeof(Image));
                    huFill.transform.SetParent(huTrack.transform, false);
                    RectTransform huFillRt = huFill.GetComponent<RectTransform>();
                    huFillRt.anchorMin = Vector2.zero;
                    huFillRt.anchorMax = Vector2.one;
                    huFillRt.offsetMin = Vector2.zero;
                    huFillRt.offsetMax = Vector2.zero;
                    _hungerFillImage = huFill.GetComponent<Image>();
                    _hungerFillImage.sprite = energyFillImage.sprite;
                    _hungerFillImage.type = Image.Type.Filled;
                    _hungerFillImage.fillMethod = Image.FillMethod.Horizontal;
                    _hungerFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                    _hungerFillImage.fillAmount = 0.88f;
                    _hungerFillImage.color = new Color(0.98f, 0.68f, 0.18f, 1f);
                    _hungerFillImage.raycastTarget = false;

                    // Minimal "♥" glyph left of Health bar
                    GameObject hpLblGo = new GameObject("HealthLabel", typeof(RectTransform), typeof(Text));
                    hpLblGo.transform.SetParent(statusCard, false);
                    RectTransform hpLblRt = hpLblGo.GetComponent<RectTransform>();
                    hpLblRt.anchorMin = Vector2.zero;
                    hpLblRt.anchorMax = Vector2.zero;
                    hpLblRt.pivot = Vector2.zero;
                    hpLblRt.anchoredPosition = new Vector2(16f, 23f);
                    hpLblRt.sizeDelta = new Vector2(18f, 14f);
                    _healthLabelText = hpLblGo.GetComponent<Text>();
                    _healthLabelText.font = uiFont;
                    _healthLabelText.text = "♥";
                    _healthLabelText.fontSize = 11;
                    _healthLabelText.fontStyle = FontStyle.Bold;
                    _healthLabelText.alignment = TextAnchor.MiddleCenter;
                    _healthLabelText.color = new Color(0.98f, 0.36f, 0.38f, 1f);
                    _healthLabelText.raycastTarget = false;

                    // HealthTrack (background)
                    GameObject hpTrack = new GameObject("HealthTrack", typeof(RectTransform), typeof(Image));
                    hpTrack.transform.SetParent(statusCard, false);
                    RectTransform hpTrackRt = hpTrack.GetComponent<RectTransform>();
                    hpTrackRt.anchorMin = Vector2.zero;
                    hpTrackRt.anchorMax = Vector2.zero;
                    hpTrackRt.pivot = Vector2.zero;
                    hpTrackRt.anchoredPosition = new Vector2(36f, 27f);
                    hpTrackRt.sizeDelta = new Vector2(256f, 6f);
                    Image hpTrackImg = hpTrack.GetComponent<Image>();
                    if (energyTrackImg != null)
                    {
                        hpTrackImg.sprite = energyTrackImg.sprite;
                        hpTrackImg.type = energyTrackImg.type;
                    }
                    hpTrackImg.color = new Color(1f, 1f, 1f, 0.13f);
                    hpTrackImg.raycastTarget = false;

                    // HealthFill (crimson horizontal fill)
                    GameObject hpFill = new GameObject("HealthFill", typeof(RectTransform), typeof(Image));
                    hpFill.transform.SetParent(hpTrack.transform, false);
                    RectTransform hpFillRt = hpFill.GetComponent<RectTransform>();
                    hpFillRt.anchorMin = Vector2.zero;
                    hpFillRt.anchorMax = Vector2.one;
                    hpFillRt.offsetMin = Vector2.zero;
                    hpFillRt.offsetMax = Vector2.zero;
                    _healthFillImage = hpFill.GetComponent<Image>();
                    _healthFillImage.sprite = energyFillImage.sprite;
                    _healthFillImage.type = Image.Type.Filled;
                    _healthFillImage.fillMethod = Image.FillMethod.Horizontal;
                    _healthFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                    _healthFillImage.fillAmount = 1f;
                    _healthFillImage.color = new Color(0.90f, 0.24f, 0.28f, 1f);
                    _healthFillImage.raycastTarget = false;
                }
            }

            // 1b. Compact 1-Tap Backpack ("Çanta") Pill in the unified Top-Right 4-Chip Toolbar!
            Transform safeArea = transform.Find("SafeAreaRoot") ?? transform;
            if (safeArea != null && safeArea.Find("Btn_Backpack") == null)
            {
                _backpackHudButton = OurWorldUiKit.CreatePillButton(
                    "Btn_Backpack",
                    safeArea,
                    LocalizationService.IsEnglish ? "Bag" : "Çanta",
                    15,
                    new Color(0.054f, 0.155f, 0.243f, 0.86f),
                    OurWorldUiKit.TextPrimary,
                    OurWorldUiKit.BorderSubtle,
                    out _backpackHudLabel,
                    () => BackpackPanelController.EnsureInstance().Toggle());
                _backpackHudBg = _backpackHudButton.GetComponent<Image>();
                RectTransform brt = (RectTransform)_backpackHudButton.transform;
                brt.anchorMin = new Vector2(1f, 1f);
                brt.anchorMax = new Vector2(1f, 1f);
                brt.pivot = new Vector2(1f, 1f);
                brt.anchoredPosition = new Vector2(-96f, -100f);
                brt.sizeDelta = new Vector2(73f, 46f);
                RefreshBackpackHudButton();
            }

            // 2. Full-screen peripheral red Damage Vignette overlay (transparent center, crimson edges)
            if (_damageVignetteImage == null)
            {
                const int sz = 128;
                _damageVignetteTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                _damageVignetteTex.wrapMode = TextureWrapMode.Clamp;
                Color[] pix = new Color[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    float ny = (y / (float)(sz - 1)) * 2f - 1f;
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x / (float)(sz - 1)) * 2f - 1f;
                        float dist = Mathf.Sqrt(nx * nx + ny * ny);
                        float edge = Mathf.SmoothStep(0.58f, 1.32f, dist);
                        pix[y * sz + x] = new Color(1f, 1f, 1f, edge);
                    }
                }
                _damageVignetteTex.SetPixels(pix);
                _damageVignetteTex.Apply();
                _damageVignetteSprite = Sprite.Create(_damageVignetteTex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));

                GameObject vigGo = new GameObject("DamageVignetteOverlay", typeof(RectTransform), typeof(Image));
                vigGo.transform.SetParent(transform, false);
                vigGo.transform.SetAsFirstSibling();
                RectTransform vrt = vigGo.GetComponent<RectTransform>();
                vrt.anchorMin = Vector2.zero;
                vrt.anchorMax = Vector2.one;
                vrt.offsetMin = Vector2.zero;
                vrt.offsetMax = Vector2.zero;
                _damageVignetteImage = vigGo.GetComponent<Image>();
                _damageVignetteImage.sprite = _damageVignetteSprite;
                _damageVignetteImage.color = new Color(0.86f, 0.08f, 0.10f, 0f);
                _damageVignetteImage.raycastTarget = false;
                vigGo.SetActive(false);
            }
        }

        private void HandleJobStateChanged()
        {
            JobManager jm = JobManager.Instance;
            bool hasJob = jm != null && jm.HasActiveJob && !string.IsNullOrEmpty(jm.CurrentJobHudText);
            if (_boardsShowQuit != (jm != null && jm.HasActiveJob)) RefreshJobBoardPrompts(jm);

            if (jobObjectiveText != null)
            {
                jobObjectiveText.gameObject.SetActive(hasJob);
                if (hasJob)
                {
                    jobObjectiveText.text = jm.CurrentJobHudText;
                }
                // A side job runs in free roam only: its line takes the place of the mission teaser, or addresses get cut off.
                if (missionObjectiveText != null) missionObjectiveText.gameObject.SetActive(!hasJob);
                ResponsiveTabletLayout.PlaceJobLine(jobObjectiveText.rectTransform, alone: hasJob);
            }

            RefreshCancelButtonState();
            RefreshMissionBoxLayout();
            _objectiveUnchangedSeconds = 0f;
        }

        private bool _boardsShowQuit;

        /// <summary>The board of the running job ends it, so it must not say "start".</summary>
        private void RefreshJobBoardPrompts(JobManager jm)
        {
            bool active = jm != null && jm.HasActiveJob;
            if (!active && !_boardsShowQuit) return;
            _boardsShowQuit = active;
            foreach (OurWorld.Jobs.JobBoardPoint b in FindObjectsByType<OurWorld.Jobs.JobBoardPoint>(FindObjectsInactive.Include))
            {
                InteractableTrigger t = b.GetComponentInChildren<InteractableTrigger>(true);
                if (t == null) continue;
                bool mine = active && b.Type == jm.ActiveJob;
                t.SetCustomPrompt(mine ? "İşi Bırak" : "", mine ? "Quit Job" : "");
            }
        }

        private void RefreshCancelButtonState()
        {
            if (cancelJobButton == null) return;
            JobManager jm = JobManager.Instance;
            bool hasJob = jm != null && jm.HasActiveJob && !string.IsNullOrEmpty(jm.CurrentJobHudText);
            MissionManager mm = MissionManager.Instance;
            bool hasActiveMission = !hasJob && mm != null && mm.ActiveMission != null && !mm.IsInFreeRoam && !mm.IsFailed;
            bool showCancel = hasJob || hasActiveMission;

            if (cancelJobButton.gameObject.activeSelf != showCancel)
            {
                cancelJobButton.gameObject.SetActive(showCancel);
            }

            if (showCancel && cancelJobButtonLabel != null)
            {
                bool en = LocalizationService.IsEnglish;
                cancelJobButtonLabel.text = hasJob
                    ? (en ? "Cancel Job" : "İşi İptal")
                    : (en ? "Cancel" : "Görevi İptal");
            }

            RefreshMissionBoxLayout();
        }

        private Button _cycleStyle;
        private readonly Button[] _cycleParts = new Button[5];
        private readonly Text[] _cycleLabels = new Text[5];
        private BicycleController _editingRide;
        private bool _cycleOpen;
        private int _shownOptions = -1;

        private void UpdateCycleStyle(BicycleController ride)
        {
            if (!ride || !ride.CanStyle)
            {
                if (_cycleStyle && _cycleStyle.gameObject.activeSelf) _cycleStyle.gameObject.SetActive(false);
                _editingRide = null;
                _cycleOpen = false;
                return;
            }
            if (!_cycleStyle)
            {
                _cycleStyle = OurWorldUiKit.CreatePillButton("RideStyle", drivingControlsRoot.transform,
                    LocalizationService.IsEnglish ? "CUSTOMIZE" : "MODİFİYE", 18, OurWorldUiKit.SurfaceActive,
                    OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () => _cycleOpen = !_cycleOpen);
                var root = (RectTransform)_cycleStyle.transform;
                root.anchorMin = root.anchorMax = new Vector2(.5f, 1);
                root.anchoredPosition = new Vector2(0, -105);
                root.sizeDelta = new Vector2(184, 48);
                for (int i = 0; i < 5; i++)
                {
                    int slot = i;
                    var b = _cycleParts[i] = OurWorldUiKit.CreatePillButton("CyclePart" + i, root, "", 18,
                        OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle,
                        out _cycleLabels[i], () => _editingRide?.CyclePart(slot));
                    var rect = (RectTransform)b.transform;
                    rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
                    rect.anchoredPosition = new Vector2(0, -54 * (i + 1));
                    rect.sizeDelta = new Vector2(254, 49);
                }
            }
            if (!_cycleStyle.gameObject.activeSelf) _cycleStyle.gameObject.SetActive(true);
            bool refresh = ride != _editingRide || ride.Styles != _shownOptions;
            _editingRide = ride;
            _shownOptions = ride.Styles;
            for (int i = 0; i < 5; i++)
                if (_cycleParts[i].gameObject.activeSelf != _cycleOpen) _cycleParts[i].gameObject.SetActive(_cycleOpen);
            if (!refresh) return;
            bool m = ride.IsMotorcycle;
            var labels = LocalizationService.IsEnglish
                ? new[] { "Paint", m ? "Fairing" : "Frame", "Bars", "Saddle", m ? "Accessories" : "Components" }
                : new[] { "Boya", m ? "Grenaj" : "Kadro", "Gidon", "Sele", m ? "Aksesuar" : "Parçalar" };
            int value = ride.Styles;
            for (int i = 0; i < 5; i++, value /= 10)
                _cycleLabels[i].text = labels[i] + "   " + (1 + value % 10) + "/" + (i == 0 ? 6 : 3) + "  ›";
        }

        private static bool RidingMotorcycle => PlayerModeController.Instance?.CurrentBicycle?.IsMotorcycle == true;

        private void CacheSportActionButtons()
        {
            if (onFootControlsRoot == null) return;
            if (_attackBtnLabel == null)
            {
                Transform atk = onFootControlsRoot.transform.Find("Btn_Attack");
                if (atk != null) _attackBtnLabel = atk.GetComponentInChildren<Text>(true);
            }
            if (_jumpBtnObject == null)
            {
                Transform jmp = onFootControlsRoot.transform.Find("Btn_Jump");
                if (jmp != null)
                {
                    _jumpBtnObject = jmp.gameObject;
                    _jumpBtnLabel = jmp.GetComponentInChildren<Text>(true);
                }
            }
        }

        private static bool IsInTacticalArena()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            return pm != null && pm.CurrentMode == ControlMode.ArenaSport && pm.CurrentArenaSport is TacticalArenaMatch;
        }

        private bool _tacticalArenaHudIsolated;
        private readonly System.Collections.Generic.List<(GameObject go, bool prevActive)> _tacticalHiddenOpenWorldObjs
            = new System.Collections.Generic.List<(GameObject, bool)>(16);

        private void SetTacticalArenaOpenWorldIsolation(bool isolate)
        {
            if (_tacticalArenaHudIsolated == isolate) return;
            _tacticalArenaHudIsolated = isolate;

            Transform safeArea = transform.Find("SafeAreaRoot") ?? transform;
            if (isolate)
            {
                _tacticalHiddenOpenWorldObjs.Clear();
                string[] openWorldHudNames =
                {
                    "Minimap_Container",
                    "Btn_Phone",
                    "Btn_WorldGuide",
                    "MissionBox",
                    "WaypointIndicator",
                    "TimerBox",
                    "TailWarningBox",
                    "StatusCard_TopRight",
                    "TiredBadge",
                    "Btn_MainMenu",
                    "Btn_Backpack",
                    "Btn_PhotoMode",
                    "Btn_OpenWorldCityHub",
                    "NextGoalCard",
                    "EditorControlsHint"
                };
                for (int i = 0; i < openWorldHudNames.Length; i++)
                {
                    Transform tf = safeArea.Find(openWorldHudNames[i]);
                    if (tf == null) continue;
                    _tacticalHiddenOpenWorldObjs.Add((tf.gameObject, tf.gameObject.activeSelf));
                    tf.gameObject.SetActive(false);
                }

                // Inside OnFootControls keep ONLY JoystickTouchZone active — TacticalArenaHud provides dedicated drag-to-aim Fire/ADS/Crouch/Jump/Reload!
                if (onFootControlsRoot != null)
                {
                    string[] footHide = { "Btn_Sprint", "Btn_Attack", "Btn_Jump", "MobileGtaTacticalBar" };
                    for (int i = 0; i < footHide.Length; i++)
                    {
                        Transform tf = onFootControlsRoot.transform.Find(footHide[i]);
                        if (tf == null) continue;
                        _tacticalHiddenOpenWorldObjs.Add((tf.gameObject, tf.gameObject.activeSelf));
                        tf.gameObject.SetActive(false);
                    }
                }

                if (interactButton != null)
                {
                    _interactDesiredVisible = false;
                    interactButton.gameObject.SetActive(false);
                }
            }
            else
            {
                for (int i = 0; i < _tacticalHiddenOpenWorldObjs.Count; i++)
                {
                    var entry = _tacticalHiddenOpenWorldObjs[i];
                    if (entry.go != null) entry.go.SetActive(entry.prevActive);
                }
                _tacticalHiddenOpenWorldObjs.Clear();
            }
        }

        private bool _divingLabels;

        private void ApplyFootActionLabels()
        {
            bool diving = _divingLabels = OurWorld.Diving.DiveSystem.Active;
            if (_attackBtnLabel != null) _attackBtnLabel.text = diving ? (LocalizationService.IsEnglish ? "Spear" : "Zıpkın") : LocalizationService.Tr("ui.btn.attack", "Vur");
            if (_jumpBtnLabel != null) _jumpBtnLabel.text = diving ? (LocalizationService.IsEnglish ? "Up" : "Yüksel") : LocalizationService.Tr("ui.btn.jump", "Atla");
        }

        private void HandleModeChanged(ControlMode mode)
        {
            bool driving = mode == ControlMode.Driving;
            bool cycling = mode == ControlMode.Cycling;
            bool tennis = mode == ControlMode.Tennis;
            bool arenaSport = mode == ControlMode.ArenaSport;
            bool inTacticalArena = IsInTacticalArena();
            bool inMatchSport = tennis || arenaSport;

            // Isolation must run BEFORE the per-mode button visibility below. It used to run after: entering the 4v4
            // arena it saved Sprint/Jump as "already hidden" (this method had just hidden them), so leaving the
            // arena restored them hidden and the sprint button was gone for the rest of the session.
            SetTacticalArenaOpenWorldIsolation(inTacticalArena);

            bool onBusMode = IslandBusSystem.Instance != null && IslandBusSystem.Instance.IsPlayerOnBus;
            if (onFootControlsRoot != null) onFootControlsRoot.SetActive(!driving && !cycling && !onBusMode);
            if (drivingControlsRoot != null) drivingControlsRoot.SetActive(driving || cycling);
            if (gearText != null) gearText.gameObject.SetActive(!cycling);
            if (fuelFillImage != null) fuelFillImage.transform.parent.gameObject.SetActive(!cycling);
            if (handbrakeButton != null) handbrakeButton.gameObject.SetActive(!cycling);
            if (exitCarLabel != null)
            {
                exitCarLabel.text = cycling ? LocalizationService.Tr(RidingMotorcycle ? "ui.btn.exit_motorcycle" : "ui.btn.exit_bike") :
                    LocalizationService.Tr("ui.btn.exit_car", "İn");
            }
            if (sprintButton != null) sprintButton.gameObject.SetActive(!tennis && !inTacticalArena);
            if (_backpackHudButton != null) _backpackHudButton.gameObject.SetActive(!driving && !cycling && !inMatchSport);

            CacheSportActionButtons();
            if (_jumpBtnObject != null)
            {
                bool showJump = !inTacticalArena && (
                    (tennis && (PlayerModeController.Instance?.CurrentTennisCourt?.HasSecondaryAction ?? false))
                    || (!tennis && (!arenaSport || (PlayerModeController.Instance?.CurrentArenaSport?.HasSecondaryAction ?? false))));
                _jumpBtnObject.SetActive(showJump);
            }

            if (!inMatchSport)
            {
                ApplyFootActionLabels();
            }

            // Tactical Arena has its own dedicated flagship 4v4 HUD — open-world HUD isolation ran at the top.
            SetTennisScoreVisible(inMatchSport && !inTacticalArena);

            if (PlayerModeController.Instance != null)
            {
                UpdateInteractPromptLabel(PlayerModeController.Instance.NearestInteractable);
            }

            HandleJobStateChanged();

            if (editorHintText != null)
            {
                string hintKey = mode switch
                {
                    ControlMode.Driving => "ui.hint.controls_drive",
                    ControlMode.Cycling => RidingMotorcycle ? "vehicle.motorcycle.controls" : "sports.bicycle.controls",
                    ControlMode.Tennis => "sports.tennis.controls",
                    ControlMode.ArenaSport => PlayerModeController.Instance?.CurrentArenaSport?.ControlsHintKey() ?? "sports.football.controls",
                    _ => "ui.hint.controls_foot"
                };
                editorHintText.text = LocalizationService.Tr(hintKey);
            }
        }

        private void SetTennisScoreVisible(bool visible)
        {
            if (visible && _tennisScoreText == null && interactButtonLabel != null && interactButton != null)
            {
                Transform uiParent = interactButton.transform.parent;
                Font uiFont = interactButtonLabel.font;

                GameObject panel = new GameObject("TennisScore", typeof(RectTransform), typeof(Image));
                RectTransform frame = (RectTransform)panel.transform;
                frame.SetParent(uiParent, false);
                frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 1f);
                frame.pivot = new Vector2(0.5f, 1f);
                frame.anchoredPosition = new Vector2(0f, -14f);
                frame.sizeDelta = new Vector2(660f, 92f);
                Image background = panel.GetComponent<Image>();
                OurWorldUiKit.ApplyRounded(background, OurWorldUiKit.SubCardSprite, OurWorldUiKit.CardBg);
                background.raycastTarget = false;
                OurWorldUiKit.AddCardDropShadow(frame, spread: 18f, offsetY: -8f, alpha: 0.48f);
                OurWorldUiKit.AddSoftTopGlow(frame, OurWorldUiKit.AccentTeal, heightPx: 54f, alpha: 0.14f);
                OurWorldUiKit.AddHairlineBorder(frame, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);

                GameObject label = new GameObject("Score and instructions", typeof(RectTransform), typeof(Text));
                RectTransform textRect = (RectTransform)label.transform;
                textRect.SetParent(frame, false);
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(16f, 6f);
                textRect.offsetMax = new Vector2(-16f, -6f);
                _tennisScoreText = label.GetComponent<Text>();
                _tennisScoreText.font = uiFont;
                _tennisScoreText.fontSize = 21;
                _tennisScoreText.fontStyle = FontStyle.Bold;
                _tennisScoreText.alignment = TextAnchor.MiddleCenter;
                _tennisScoreText.color = new Color(0.95f, 0.97f, 1.0f, 1f);
                _tennisScoreText.raycastTarget = false;
                Outline scoreOut = label.AddComponent<Outline>();
                scoreOut.effectColor = new Color(0.033f, 0.108f, 0.178f, 0.85f);
                scoreOut.effectDistance = new Vector2(1.1f, -1.1f);

                // Dynamic Sports Meter Strip (Power / Timing Sweet-Spot + Stamina + Highlight Callout Badge)
                _sportMeterRoot = new GameObject("SportDynamicMeterRoot", typeof(RectTransform));
                RectTransform mRoot = (RectTransform)_sportMeterRoot.transform;
                mRoot.SetParent(uiParent, false);
                mRoot.anchorMin = mRoot.anchorMax = new Vector2(0.5f, 1f);
                mRoot.pivot = new Vector2(0.5f, 1f);
                mRoot.anchoredPosition = new Vector2(0f, -112f);
                mRoot.sizeDelta = new Vector2(460f, 84f);

                // 1. Primary Power / Timing Bar Track
                _sportPrimaryTrackObj = new GameObject("PrimaryMeterTrack", typeof(RectTransform), typeof(Image));
                RectTransform pTrack = (RectTransform)_sportPrimaryTrackObj.transform;
                pTrack.SetParent(mRoot, false);
                pTrack.anchorMin = new Vector2(0f, 1f);
                pTrack.anchorMax = new Vector2(1f, 1f);
                pTrack.pivot = new Vector2(0.5f, 1f);
                pTrack.anchoredPosition = Vector2.zero;
                pTrack.sizeDelta = new Vector2(0f, 24f);
                Image pTrackImg = _sportPrimaryTrackObj.GetComponent<Image>();
                pTrackImg.color = new Color(0.051f, 0.147f, 0.232f, 0.88f);
                pTrackImg.raycastTarget = false;

                // Sweet-Spot Golden Zone highlight inside track
                GameObject sweetGo = new GameObject("SweetSpotZone", typeof(RectTransform), typeof(Image));
                _sportSweetSpotRect = (RectTransform)sweetGo.transform;
                _sportSweetSpotRect.SetParent(pTrack, false);
                _sportSweetSpotRect.anchorMin = new Vector2(0.55f, 0f);
                _sportSweetSpotRect.anchorMax = new Vector2(0.85f, 1f);
                _sportSweetSpotRect.offsetMin = Vector2.zero;
                _sportSweetSpotRect.offsetMax = Vector2.zero;
                Image sweetImg = sweetGo.GetComponent<Image>();
                sweetImg.color = new Color(1.0f, 0.86f, 0.22f, 0.34f);
                sweetImg.raycastTarget = false;

                // Primary Fill Bar
                GameObject pFillGo = new GameObject("PrimaryMeterFill", typeof(RectTransform), typeof(Image));
                _sportPrimaryFillRect = (RectTransform)pFillGo.transform;
                _sportPrimaryFillRect.SetParent(pTrack, false);
                _sportPrimaryFillRect.anchorMin = Vector2.zero;
                _sportPrimaryFillRect.anchorMax = new Vector2(0f, 1f);
                _sportPrimaryFillRect.offsetMin = new Vector2(2f, 2f);
                _sportPrimaryFillRect.offsetMax = new Vector2(-2f, -2f);
                _sportPrimaryFillImg = pFillGo.GetComponent<Image>();
                _sportPrimaryFillImg.color = AccentTealColor;
                _sportPrimaryFillImg.raycastTarget = false;

                // Primary Label centered over bar
                GameObject pLblGo = new GameObject("PrimaryMeterLabel", typeof(RectTransform), typeof(Text));
                RectTransform pLblRt = (RectTransform)pLblGo.transform;
                pLblRt.SetParent(pTrack, false);
                pLblRt.anchorMin = Vector2.zero;
                pLblRt.anchorMax = Vector2.one;
                pLblRt.offsetMin = Vector2.zero;
                pLblRt.offsetMax = Vector2.zero;
                _sportPrimaryLabel = pLblGo.GetComponent<Text>();
                _sportPrimaryLabel.font = uiFont;
                _sportPrimaryLabel.fontSize = 15;
                _sportPrimaryLabel.fontStyle = FontStyle.Bold;
                _sportPrimaryLabel.alignment = TextAnchor.MiddleCenter;
                _sportPrimaryLabel.color = Color.white;
                _sportPrimaryLabel.raycastTarget = false;
                Outline pLblOut = pLblGo.AddComponent<Outline>();
                pLblOut.effectColor = new Color(0.040f, 0.124f, 0.200f, 0.96f);
                pLblOut.effectDistance = new Vector2(1.5f, -1.5f);
                Shadow pLblShd = pLblGo.AddComponent<Shadow>();
                pLblShd.effectColor = new Color(0f, 0f, 0f, 0.85f);
                pLblShd.effectDistance = new Vector2(0f, -1.4f);

                // 2. Slim Stamina Bar right underneath
                _sportStaminaTrackObj = new GameObject("StaminaTrack", typeof(RectTransform), typeof(Image));
                RectTransform sTrack = (RectTransform)_sportStaminaTrackObj.transform;
                sTrack.SetParent(mRoot, false);
                sTrack.anchorMin = new Vector2(0.12f, 1f);
                sTrack.anchorMax = new Vector2(0.88f, 1f);
                sTrack.pivot = new Vector2(0.5f, 1f);
                sTrack.anchoredPosition = new Vector2(0f, -29f);
                sTrack.sizeDelta = new Vector2(0f, 8f);
                Image sTrackImg = _sportStaminaTrackObj.GetComponent<Image>();
                sTrackImg.color = new Color(0.051f, 0.147f, 0.232f, 0.76f);
                sTrackImg.raycastTarget = false;

                GameObject sFillGo = new GameObject("StaminaFill", typeof(RectTransform), typeof(Image));
                _sportStaminaFillRect = (RectTransform)sFillGo.transform;
                _sportStaminaFillRect.SetParent(sTrack, false);
                _sportStaminaFillRect.anchorMin = Vector2.zero;
                _sportStaminaFillRect.anchorMax = new Vector2(1f, 1f);
                _sportStaminaFillRect.offsetMin = new Vector2(1f, 1f);
                _sportStaminaFillRect.offsetMax = new Vector2(-1f, -1f);
                _sportStaminaFillImg = sFillGo.GetComponent<Image>();
                _sportStaminaFillImg.color = new Color(0.24f, 0.90f, 0.68f, 0.95f);
                _sportStaminaFillImg.raycastTarget = false;

                // 3. Crisp Callout Badge Pill ("⚡ 90'A FALSOLU FÜZE!", "🧱 DUVAR BLOK SAYISI!")
                _sportCalloutObj = new GameObject("SportCalloutBadge", typeof(RectTransform), typeof(Image));
                RectTransform cRt = (RectTransform)_sportCalloutObj.transform;
                cRt.SetParent(mRoot, false);
                cRt.anchorMin = new Vector2(0.5f, 1f);
                cRt.anchorMax = new Vector2(0.5f, 1f);
                cRt.pivot = new Vector2(0.5f, 1f);
                cRt.anchoredPosition = new Vector2(0f, -43f);
                cRt.sizeDelta = new Vector2(440f, 34f);
                _sportCalloutBg = _sportCalloutObj.GetComponent<Image>();
                OurWorldUiKit.ApplyRounded(_sportCalloutBg, OurWorldUiKit.PillSprite, OurWorldUiKit.CardBg);
                _sportCalloutBg.raycastTarget = false;
                OurWorldUiKit.AddHairlineBorder(cRt, OurWorldUiKit.PillOutlineSprite,
                    new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.40f));

                GameObject cTxtGo = new GameObject("CalloutText", typeof(RectTransform), typeof(Text));
                RectTransform cTxtRt = (RectTransform)cTxtGo.transform;
                cTxtRt.SetParent(cRt, false);
                cTxtRt.anchorMin = Vector2.zero;
                cTxtRt.anchorMax = Vector2.one;
                cTxtRt.offsetMin = new Vector2(10f, 2f);
                cTxtRt.offsetMax = new Vector2(-10f, -2f);
                _sportCalloutText = cTxtGo.GetComponent<Text>();
                _sportCalloutText.font = uiFont;
                _sportCalloutText.fontSize = 18;
                _sportCalloutText.fontStyle = FontStyle.Bold;
                _sportCalloutText.alignment = TextAnchor.MiddleCenter;
                _sportCalloutText.color = Color.white;
                _sportCalloutText.raycastTarget = false;
                Outline cTxtOut = cTxtGo.AddComponent<Outline>();
                cTxtOut.effectColor = new Color(0.037f, 0.116f, 0.189f, 0.92f);
                cTxtOut.effectDistance = new Vector2(1.2f, -1.2f);

                _sportMeterRoot.SetActive(false);
            }

            if (_tennisScoreText != null)
            {
                _tennisScoreText.transform.parent.gameObject.SetActive(visible);
                ResponsiveTabletLayout.SetMissionCardCovered(visible);
                _tennisHudRevision = -1;
            }
            if (_sportMeterRoot != null && !visible)
            {
                _sportMeterRoot.SetActive(false);
            }
        }

        private void UpdateSportMeterVisuals(SportHudMeterState state)
        {
            if (_sportMeterRoot == null) return;
            bool hasCallout = !string.IsNullOrEmpty(state.CalloutBadge);
            bool anyVisible = state.ShowPrimaryBar || state.ShowStaminaBar || hasCallout;
            if (_sportMeterRoot.activeSelf != anyVisible) _sportMeterRoot.SetActive(anyVisible);
            if (!anyVisible) return;

            if (_sportPrimaryTrackObj != null)
            {
                if (_sportPrimaryTrackObj.activeSelf != state.ShowPrimaryBar)
                    _sportPrimaryTrackObj.SetActive(state.ShowPrimaryBar);
                if (state.ShowPrimaryBar)
                {
                    float fill = Mathf.Clamp01(state.PrimaryFill01);
                    if (_sportPrimaryFillRect != null) _sportPrimaryFillRect.anchorMax = new Vector2(fill, 1f);
                    if (_sportPrimaryFillImg != null) _sportPrimaryFillImg.color = state.PrimaryColor;
                    if (_sportPrimaryLabel != null) _sportPrimaryLabel.text = state.PrimaryLabel ?? string.Empty;
                    if (_sportSweetSpotRect != null)
                    {
                        _sportSweetSpotRect.gameObject.SetActive(state.ShowSweetSpot);
                        if (state.ShowSweetSpot)
                        {
                            _sportSweetSpotRect.anchorMin = new Vector2(Mathf.Clamp01(state.SweetSpotMin01), 0f);
                            _sportSweetSpotRect.anchorMax = new Vector2(Mathf.Clamp01(state.SweetSpotMax01), 1f);
                        }
                    }
                }
            }

            if (_sportStaminaTrackObj != null)
            {
                if (_sportStaminaTrackObj.activeSelf != state.ShowStaminaBar)
                    _sportStaminaTrackObj.SetActive(state.ShowStaminaBar);
                if (state.ShowStaminaBar)
                {
                    float sFill = Mathf.Clamp01(state.StaminaFill01);
                    if (_sportStaminaFillRect != null) _sportStaminaFillRect.anchorMax = new Vector2(sFill, 1f);
                    if (_sportStaminaFillImg != null)
                    {
                        _sportStaminaFillImg.color = sFill < 0.25f
                            ? new Color(0.96f, 0.45f, 0.22f, 0.95f)
                            : new Color(0.24f, 0.92f, 0.68f, 0.95f);
                    }
                }
            }

            if (_sportCalloutObj != null)
            {
                if (_sportCalloutObj.activeSelf != hasCallout) _sportCalloutObj.SetActive(hasCallout);
                if (hasCallout && _sportCalloutText != null)
                {
                    _sportCalloutText.text = state.CalloutBadge;
                    _sportCalloutText.color = state.CalloutColor;
                }
            }
        }

        private void HandleInteractableChanged(InteractableTrigger trigger)
        {
            UpdateInteractPromptLabel(trigger);
        }

        public const int InteractMinFontSize = 22;
        public const int InteractPhoneMaxFontSize = 26;
        public const int InteractTabletMaxFontSize = 24;
        public const int InteractMaxLines = 2;

        public struct InteractPillLayout
        {
            public float Width;
            public float Height;
            public int FontSize;
            public int LineCount;
            public float MaxAllowedWidth;
            public bool FitsWithinTwoLines;
        }

        public struct MissionBoxLayout
        {
            public float Width;
            public float Height;
            public float TitleWidth;
            public float BodyWidth;
            public float ObjectiveY;
            public float ObjectiveHeight;
            public int ObjectiveFontSize;
            public int ObjectiveLineCount;
            public float JobY;
            public float JobHeight;
            public int JobFontSize;
            public int JobLineCount;
            public bool FitsWithoutOverflow;
        }

        private static readonly TextGenerator SharedTextGenerator = new TextGenerator();

        public static string StripKeyboardPrefix(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (s.StartsWith("E · ", System.StringComparison.Ordinal)) s = s.Substring(4);
            else if (s.StartsWith("[E] ", System.StringComparison.Ordinal)) s = s.Substring(4);
            return s.Trim();
        }

        private void HandleResponsiveLayoutChanged()
        {
            RefreshInteractPillLayout();
            RefreshMissionBoxLayout();
        }

        public void RefreshInteractPillLayout()
        {
            FitInteractPillWidth();
        }

        public void RefreshMissionBoxLayout()
        {
            FitMissionBoxLayout();
        }

        public static InteractPillLayout ComputeInteractPillLayout(
            string rawText,
            Font font,
            FontStyle fontStyle,
            float lineSpacing,
            float safeAreaWidth,
            bool tablet,
            bool driving,
            float leftTouchReserve = -1f,
            float rightTouchReserve = -1f,
            float horizontalChrome = 62f,
            bool richText = false)
        {
            string clean = StripKeyboardPrefix(rawText);
            float safeW = safeAreaWidth > 320f ? safeAreaWidth : 1459f;
            float leftRes = leftTouchReserve >= 0f ? leftTouchReserve : (driving ? (tablet ? 462f : 482f) : (tablet ? 318f : 336f));
            float rightRes = rightTouchReserve >= 0f ? rightTouchReserve : (driving ? (tablet ? 430f : 448f) : (tablet ? 358f : 378f));
            float sideReserve = Mathf.Max(leftRes, rightRes);

            float maxBySafeArea = Mathf.Max(220f, safeW - 48f);
            float maxByTouchClearance = Mathf.Max(240f, safeW - 2f * sideReserve);
            float maxAllowedW = Mathf.Clamp(Mathf.Min(maxBySafeArea, maxByTouchClearance), 240f, tablet ? 680f : 640f);

            float minW = tablet ? 184f : 172f;
            float singleLineH = tablet ? 64f : 56f;
            float maxPillH = tablet ? 82f : 76f;
            float chromeW = Mathf.Max(58f, horizontalChrome);
            const float verticalChrome = 12f;
            float innerMaxW = Mathf.Max(120f, maxAllowedW - chromeW);
            float minInnerW = Mathf.Max(80f, minW - chromeW);
            int maxFs = tablet ? InteractTabletMaxFontSize : InteractPhoneMaxFontSize;
            float spacing = lineSpacing > 0.5f ? lineSpacing : 1.0f;

            if (string.IsNullOrEmpty(clean))
            {
                return new InteractPillLayout
                {
                    Width = minW,
                    Height = singleLineH,
                    FontSize = maxFs,
                    LineCount = 1,
                    MaxAllowedWidth = maxAllowedW,
                    FitsWithinTwoLines = true
                };
            }

            // Pass 1: prefer a crisp 1-line pill at readable font sizes (maxFs down to 24px) if it fits inside safe width.
            int singleLineFloor = Mathf.Max(InteractMinFontSize, 24);
            for (int fs = maxFs; fs >= singleLineFloor; fs--)
            {
                float singleW = MeasureSingleLineWidth(clean, font, fontStyle, fs, spacing, richText);
                if (singleW <= innerMaxW)
                {
                    MeasureWrapped(clean, font, fontStyle, fs, spacing, richText, Mathf.Max(minInnerW, singleW + 4f), out int lines, out float h);
                    if (lines <= 1 && h + verticalChrome <= maxPillH)
                    {
                        float pillW = Mathf.Clamp(Mathf.Ceil(singleW + chromeW), minW, maxAllowedW);
                        float pillH = Mathf.Clamp(Mathf.Ceil(Mathf.Max(singleLineH, h + verticalChrome)), singleLineH, maxPillH);
                        return new InteractPillLayout
                        {
                            Width = pillW,
                            Height = pillH,
                            FontSize = fs,
                            LineCount = 1,
                            MaxAllowedWidth = maxAllowedW,
                            FitsWithinTwoLines = true
                        };
                    }
                }
            }

            // Pass 2: allow up to 2 lines and auto-shrink font size down to InteractMinFontSize (22px).
            for (int fs = maxFs; fs >= InteractMinFontSize; fs--)
            {
                MeasureWrapped(clean, font, fontStyle, fs, spacing, richText, innerMaxW, out int linesAtMax, out float hAtMax);
                if (linesAtMax <= InteractMaxLines && hAtMax + verticalChrome <= maxPillH)
                {
                    // Tighten width so a 2-line pill hugs its wrapped lines symmetrically without wasted empty margins.
                    float lo = minInnerW;
                    float hi = innerMaxW;
                    float bestInnerW = innerMaxW;
                    float bestH = hAtMax;
                    int bestLines = linesAtMax;
                    for (int iter = 0; iter < 7; iter++)
                    {
                        float mid = 0.5f * (lo + hi);
                        MeasureWrapped(clean, font, fontStyle, fs, spacing, richText, mid, out int midLines, out float midH);
                        if (midLines <= linesAtMax && midH + verticalChrome <= maxPillH)
                        {
                            bestInnerW = mid;
                            bestH = midH;
                            bestLines = midLines;
                            hi = mid;
                        }
                        else
                        {
                            lo = mid;
                        }
                    }

                    float pillW = Mathf.Clamp(Mathf.Ceil(bestInnerW + chromeW + 4f), minW, maxAllowedW);
                    float pillH = Mathf.Clamp(Mathf.Ceil(Mathf.Max(singleLineH, bestH + verticalChrome)), singleLineH, maxPillH);
                    return new InteractPillLayout
                    {
                        Width = pillW,
                        Height = pillH,
                        FontSize = fs,
                        LineCount = bestLines,
                        MaxAllowedWidth = maxAllowedW,
                        FitsWithinTwoLines = true
                    };
                }
            }

            // Pass 3: extreme fallback — clamp at min font size (22px) and max safe width/height (Text truncates cleanly).
            MeasureWrapped(clean, font, fontStyle, InteractMinFontSize, spacing, richText, innerMaxW, out int fallbackLines, out _);
            return new InteractPillLayout
            {
                Width = maxAllowedW,
                Height = maxPillH,
                FontSize = InteractMinFontSize,
                LineCount = fallbackLines,
                MaxAllowedWidth = maxAllowedW,
                FitsWithinTwoLines = fallbackLines <= InteractMaxLines
            };
        }

        public static MissionBoxLayout ComputeMissionBoxLayout(
            string titleText,
            string objectiveText,
            bool objectiveActive,
            string jobText,
            bool jobActive,
            bool cancelButtonVisible,
            Font bodyFont,
            FontStyle bodyFontStyle,
            float safeAreaWidth,
            bool tablet,
            bool richText = false)
        {
            float safeW = safeAreaWidth > 320f ? safeAreaWidth : 1459f;
            float maxSafeRight = (safeW * 0.5f) - 108f;
            const float missionLeft = 182f;
            float boxW = Mathf.Clamp(maxSafeRight - missionLeft, 296f, tablet ? 460f : 440f);
            float baseH = tablet ? 108f : 104f;
            const float maxH = 160f;

            float titleW = Mathf.Max(140f, boxW - 32f);
            float rightReserve = cancelButtonVisible ? 124f : 16f;
            float bodyW = Mathf.Max(140f, boxW - 16f - rightReserve);

            float cursorY = 44f; // below MissionTitle (y=-8, h=32) + 4px gap
            float objY = -cursorY;
            float objH = 0f;
            int objFs = 16;
            int objLines = 0;
            bool fits = true;

            if (objectiveActive && !string.IsNullOrEmpty(objectiveText))
            {
                float maxObjH = jobActive ? 54f : 100f;
                int maxObjLines = jobActive ? 2 : 5;
                bool objFit = false;
                for (int fs = 16; fs >= 12; fs--)
                {
                    MeasureWrapped(objectiveText, bodyFont, bodyFontStyle, fs, 1.0f, richText, bodyW, out int lines, out float h);
                    objFs = fs;
                    objLines = lines;
                    objH = Mathf.Ceil(Mathf.Max(34f, h + 6f));
                    if (lines <= maxObjLines && objH <= maxObjH)
                    {
                        objFit = true;
                        break;
                    }
                }
                if (!objFit)
                {
                    fits = false;
                    objH = Mathf.Min(objH, maxObjH);
                }
                cursorY += objH + 4f;
            }

            float jobY = -cursorY;
            float jobH = 0f;
            int jobFs = 15;
            int jobLines = 0;

            if (jobActive && !string.IsNullOrEmpty(jobText))
            {
                float maxJobH = objectiveActive ? 44f : 96f;
                int maxJobLines = objectiveActive ? 2 : 4;
                bool jobFit = false;
                for (int fs = 15; fs >= 12; fs--)
                {
                    MeasureWrapped(jobText, bodyFont, bodyFontStyle, fs, 1.0f, richText, bodyW, out int lines, out float h);
                    jobFs = fs;
                    jobLines = lines;
                    jobH = Mathf.Ceil(Mathf.Max(objectiveActive ? 24f : 44f, h + 6f));
                    if (lines <= maxJobLines && jobH <= maxJobH)
                    {
                        jobFit = true;
                        break;
                    }
                }
                if (!jobFit)
                {
                    fits = false;
                    jobH = Mathf.Min(jobH, maxJobH);
                }
                cursorY += jobH + 4f;
            }

            float minBottom = cancelButtonVisible ? 104f : baseH;
            float boxH = Mathf.Clamp(Mathf.Max(minBottom, cursorY + 8f), baseH, maxH);
            if (cursorY + 8f > maxH + 0.5f) fits = false;

            return new MissionBoxLayout
            {
                Width = boxW,
                Height = boxH,
                TitleWidth = titleW,
                BodyWidth = bodyW,
                ObjectiveY = objY,
                ObjectiveHeight = objH > 0f ? objH : 48f,
                ObjectiveFontSize = objFs,
                ObjectiveLineCount = objLines,
                JobY = jobY,
                JobHeight = jobH > 0f ? jobH : 24f,
                JobFontSize = jobFs,
                JobLineCount = jobLines,
                FitsWithoutOverflow = fits
            };
        }

        private static float MeasureSingleLineWidth(
            string text,
            Font font,
            FontStyle style,
            int fontSize,
            float lineSpacing,
            bool richText)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            if (font != null)
            {
                TextGenerationSettings s = new TextGenerationSettings
                {
                    font = font,
                    fontSize = fontSize,
                    fontStyle = style,
                    scaleFactor = 1f,
                    lineSpacing = lineSpacing,
                    richText = richText,
                    resizeTextForBestFit = false,
                    horizontalOverflow = HorizontalWrapMode.Overflow,
                    verticalOverflow = VerticalWrapMode.Overflow,
                    textAnchor = TextAnchor.MiddleCenter,
                    alignByGeometry = false,
                    updateBounds = false,
                    generationExtents = new Vector2(4096f, 256f),
                    pivot = new Vector2(0.5f, 0.5f)
                };
                float w = SharedTextGenerator.GetPreferredWidth(text, s);
                if (w > 0.5f) return w;
            }

            return EstimateStringWidth(text, fontSize, style);
        }

        private static void MeasureWrapped(
            string text,
            Font font,
            FontStyle style,
            int fontSize,
            float lineSpacing,
            bool richText,
            float maxWidth,
            out int lineCount,
            out float preferredHeight)
        {
            if (string.IsNullOrEmpty(text))
            {
                lineCount = 1;
                preferredHeight = fontSize * 1.25f;
                return;
            }

            if (font != null)
            {
                TextGenerationSettings s = new TextGenerationSettings
                {
                    font = font,
                    fontSize = fontSize,
                    fontStyle = style,
                    scaleFactor = 1f,
                    lineSpacing = lineSpacing,
                    richText = richText,
                    resizeTextForBestFit = false,
                    horizontalOverflow = HorizontalWrapMode.Wrap,
                    verticalOverflow = VerticalWrapMode.Overflow,
                    textAnchor = TextAnchor.MiddleCenter,
                    alignByGeometry = false,
                    updateBounds = false,
                    generationExtents = new Vector2(Mathf.Max(20f, maxWidth), 2048f),
                    pivot = new Vector2(0.5f, 0.5f)
                };
                float singleW = MeasureSingleLineWidth(text, font, style, fontSize, lineSpacing, richText);
                if (singleW > 0.5f && SharedTextGenerator.Populate(text, s) && SharedTextGenerator.lineCount > 0)
                {
                    lineCount = SharedTextGenerator.lineCount;
                    float prefH = SharedTextGenerator.GetPreferredHeight(text, s);
                    preferredHeight = prefH > 0.5f ? prefH : lineCount * fontSize * 1.30f * lineSpacing;
                    return;
                }
            }

            EstimateWrappedLayout(text, fontSize, style, lineSpacing, maxWidth, out lineCount, out preferredHeight);
        }

        private static float EstimateStringWidth(string text, int fontSize, FontStyle style)
        {
            float boldFactor = (style == FontStyle.Bold || style == FontStyle.BoldAndItalic) ? 1.05f : 1.0f;
            float sum = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsSurrogate(c)) { sum += fontSize * 0.55f; continue; }
                if (c == ' ') sum += fontSize * 0.28f;
                else if (c == 'i' || c == 'ı' || c == 'l' || c == 'I' || c == 'İ' || c == '.' || c == ',' || c == ':' || c == ';' || c == '!' || c == '|' || c == '·' || c == '\'' || c == '(' || c == ')')
                    sum += fontSize * 0.30f;
                else if (c == 'm' || c == 'w' || c == 'M' || c == 'W' || c == '₺' || c == '&' || c == '%')
                    sum += fontSize * 0.78f;
                else if (char.IsUpper(c))
                    sum += fontSize * 0.62f;
                else
                    sum += fontSize * 0.52f;
            }
            return sum * boldFactor;
        }

        private static void EstimateWrappedLayout(
            string text,
            int fontSize,
            FontStyle style,
            float lineSpacing,
            float maxWidth,
            out int lineCount,
            out float preferredHeight)
        {
            float spaceW = fontSize * 0.28f;
            float curW = 0f;
            int lines = 1;
            int i = 0;
            int n = text.Length;

            while (i < n)
            {
                if (text[i] == '\n')
                {
                    lines++;
                    curW = 0f;
                    i++;
                    continue;
                }

                while (i < n && text[i] == ' ') i++;
                if (i >= n) break;

                int start = i;
                while (i < n && text[i] != ' ' && text[i] != '\n') i++;
                string word = text.Substring(start, i - start);
                float wordW = EstimateStringWidth(word, fontSize, style);

                if (curW > 0f && curW + spaceW + wordW > maxWidth)
                {
                    lines++;
                    curW = wordW;
                }
                else
                {
                    curW = curW > 0f ? curW + spaceW + wordW : wordW;
                }

                while (curW > maxWidth && maxWidth > 1f)
                {
                    curW -= maxWidth;
                    lines++;
                }
            }

            lineCount = Mathf.Max(1, lines);
            preferredHeight = lineCount * fontSize * 1.30f * lineSpacing;
        }

        private void FitInteractPillWidth()
        {
            if (_interactRect == null || interactButtonLabel == null) return;
            string clean = StripKeyboardPrefix(interactButtonLabel.text);
            if (!string.Equals(interactButtonLabel.text, clean, System.StringComparison.Ordinal))
            {
                interactButtonLabel.text = clean;
            }

            RectTransform lrt = interactButtonLabel.rectTransform;
            float horizontalChrome = 62f;
            if (lrt != null)
            {
                // Keep clean vertical padding inside the pill border; preserve leading-icon left inset.
                lrt.offsetMin = new Vector2(lrt.offsetMin.x, 5f);
                lrt.offsetMax = new Vector2(lrt.offsetMax.x, -5f);
                float insetW = Mathf.Max(0f, lrt.offsetMin.x) + Mathf.Max(0f, -lrt.offsetMax.x);
                horizontalChrome = Mathf.Max(58f, insetW + 6f);
            }

            bool tablet = ResponsiveTabletLayout.IsTabletLayoutActive;
            bool driving = PlayerModeController.Instance != null &&
                           PlayerModeController.Instance.CurrentMode == ControlMode.Driving;
            float safeW = ResponsiveTabletLayout.EffectiveSafeWidth;

            InteractPillLayout layout = ComputeInteractPillLayout(
                clean,
                interactButtonLabel.font,
                interactButtonLabel.fontStyle,
                1.0f,
                safeW,
                tablet,
                driving,
                horizontalChrome: horizontalChrome,
                richText: interactButtonLabel.supportRichText);

            interactButtonLabel.resizeTextForBestFit = false;
            interactButtonLabel.fontSize = layout.FontSize;
            interactButtonLabel.lineSpacing = 1.0f;
            interactButtonLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            interactButtonLabel.verticalOverflow = VerticalWrapMode.Truncate;
            _interactRect.sizeDelta = new Vector2(layout.Width, layout.Height);
        }

        private void FitMissionBoxLayout()
        {
            if (objectiveCardCanvasGroup == null) return;
            RectTransform boxRt = objectiveCardCanvasGroup.transform as RectTransform;
            if (boxRt == null) return;

            bool tablet = ResponsiveTabletLayout.IsTabletLayoutActive;
            float safeW = ResponsiveTabletLayout.EffectiveSafeWidth;
            bool objActive = missionObjectiveText != null && missionObjectiveText.gameObject.activeSelf;
            bool jobActive = jobObjectiveText != null && jobObjectiveText.gameObject.activeSelf;
            bool cancelVisible = cancelJobButton != null && cancelJobButton.gameObject.activeSelf;

            Font bodyFont = missionObjectiveText != null ? missionObjectiveText.font : (jobObjectiveText != null ? jobObjectiveText.font : null);
            FontStyle bodyStyle = missionObjectiveText != null ? missionObjectiveText.fontStyle : FontStyle.Normal;
            bool richText = missionObjectiveText != null && missionObjectiveText.supportRichText;

            MissionBoxLayout layout = ComputeMissionBoxLayout(
                missionTitleText != null ? missionTitleText.text : string.Empty,
                missionObjectiveText != null ? missionObjectiveText.text : string.Empty,
                objActive,
                jobObjectiveText != null ? jobObjectiveText.text : string.Empty,
                jobActive,
                cancelVisible,
                bodyFont,
                bodyStyle,
                safeW,
                tablet,
                richText);

            boxRt.sizeDelta = new Vector2(layout.Width, layout.Height);

            if (missionTitleText != null)
            {
                RectTransform titleRt = missionTitleText.rectTransform;
                titleRt.anchoredPosition = new Vector2(16f, -8f);
                titleRt.sizeDelta = new Vector2(layout.TitleWidth, 34f);
                missionTitleText.resizeTextForBestFit = true;
                missionTitleText.resizeTextMinSize = 14;
                missionTitleText.resizeTextMaxSize = 19;
                missionTitleText.horizontalOverflow = HorizontalWrapMode.Wrap;
                missionTitleText.verticalOverflow = VerticalWrapMode.Truncate;
            }

            if (missionObjectiveText != null && objActive)
            {
                RectTransform objRt = missionObjectiveText.rectTransform;
                objRt.anchoredPosition = new Vector2(16f, layout.ObjectiveY);
                objRt.sizeDelta = new Vector2(layout.BodyWidth, layout.ObjectiveHeight);
                missionObjectiveText.resizeTextForBestFit = false;
                missionObjectiveText.fontSize = layout.ObjectiveFontSize;
                missionObjectiveText.lineSpacing = 1.0f;
                missionObjectiveText.horizontalOverflow = HorizontalWrapMode.Wrap;
                missionObjectiveText.verticalOverflow = VerticalWrapMode.Truncate;
            }

            if (jobObjectiveText != null && jobActive)
            {
                RectTransform jobRt = jobObjectiveText.rectTransform;
                jobRt.anchoredPosition = new Vector2(16f, layout.JobY);
                jobRt.sizeDelta = new Vector2(layout.BodyWidth, layout.JobHeight);
                jobObjectiveText.resizeTextForBestFit = false;
                jobObjectiveText.fontSize = layout.JobFontSize;
                jobObjectiveText.lineSpacing = 1.0f;
                jobObjectiveText.horizontalOverflow = HorizontalWrapMode.Wrap;
                jobObjectiveText.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        private void UpdateInteractPromptLabel(InteractableTrigger trigger)
        {
            if (interactButton == null) return;

            ControlMode mode = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.CurrentMode : ControlMode.OnFoot;
            if (mode == ControlMode.Cycling || IsInTacticalArena())
            {
                _interactDesiredVisible = false;
                return;
            }
            if (mode == ControlMode.Driving)
            {
                bool validDriveTrigger = trigger != null &&
                                         (PlayerModeController.Instance == null ||
                                          PlayerModeController.Instance.CurrentVehicle == null ||
                                          !trigger.transform.IsChildOf(PlayerModeController.Instance.CurrentVehicle.transform));
                _interactDesiredVisible = validDriveTrigger;
                if (validDriveTrigger)
                {
                    if (!interactButton.gameObject.activeSelf) interactButton.gameObject.SetActive(true);
                    if (interactButtonLabel != null)
                    {
                        interactButtonLabel.text = StripKeyboardPrefix(trigger.GetLocalizedPrompt());
                        FitInteractPillWidth();
                    }
                }
                return;
            }
            if (mode == ControlMode.Seated || mode == ControlMode.Tennis || mode == ControlMode.ArenaSport)
            {
                _interactDesiredVisible = true;
                if (!interactButton.gameObject.activeSelf) interactButton.gameObject.SetActive(true);
                if (interactButtonLabel != null)
                {
                    string key = mode == ControlMode.Tennis
                        ? "ui.btn.leave_tennis"
                        : (mode == ControlMode.ArenaSport ? "ui.btn.leave_sport" : "ui.btn.stand");
                    interactButtonLabel.text = StripKeyboardPrefix(LocalizationService.Tr(key));
                    FitInteractPillWidth();
                }
                return;
            }

            bool hasTrigger = trigger != null;
            _interactDesiredVisible = hasTrigger;
            if (hasTrigger)
            {
                if (!interactButton.gameObject.activeSelf) interactButton.gameObject.SetActive(true);
                if (interactButtonLabel != null)
                {
                    interactButtonLabel.text = StripKeyboardPrefix(trigger.GetLocalizedPrompt());
                    FitInteractPillWidth();
                }
            }
            else if (interactButtonLabel != null)
            {
                interactButtonLabel.text = StripKeyboardPrefix(interactButtonLabel.text);
                FitInteractPillWidth();
            }
        }

        private void HandleObjectiveChanged(MissionData mission, MissionStepData step)
        {
            if (failedPanel != null) failedPanel.SetActive(false);
            if (tailWarningContainer != null) tailWarningContainer.SetActive(false);
            _objectiveUnchangedSeconds = 0f;
            RefreshCancelButtonState();

            if (mission == null || step == null)
            {
                bool en = LocalizationService.IsEnglish;
                if (KuzeyyakaStoryChainController.TryGetAvailableMissionMarker(
                        out _, out string mTr, out string mEn, out _, out _, out int reward))
                {
                    if (missionTitleText != null)
                        missionTitleText.text = en ? "Free Roam · 🎯 Missions" : "Serbest Dolaşım · 🎯 Görevler";
                    if (missionObjectiveText != null)
                        missionObjectiveText.text = en
                            ? $"★ {mEn} (+{reward} ₺) · Tap to Play"
                            : $"★ {mTr} (+{reward} ₺) · Dokun & Başla";
                }
                else
                {
                    if (missionTitleText != null) missionTitleText.text = en ? "Free Roam · 🎯 Missions" : "Serbest Dolaşım · 🎯 Görevler";
                    if (missionObjectiveText != null) missionObjectiveText.text = en ? "Tap to choose from 38 missions" : "38 görevden seçmek için buraya dokun";
                }
                RefreshMissionBoxLayout();
                return;
            }

            if (missionTitleText != null)
            {
                string rawTitle = LocalizationService.Tr(mission.titleKey, mission.missionId);
                int bestMedal = MissionGameplayDirector.GetBestMedal(mission.missionId);
                string medalBadge = bestMedal > 0 ? $" · {MissionGameplayDirector.GetMedalShortBadge(bestMedal)}" : string.Empty;
                MissionManager mm = MissionManager.Instance;
                missionTitleText.resizeTextForBestFit = true;
                missionTitleText.resizeTextMinSize = 14;
                missionTitleText.resizeTextMaxSize = 19;
                missionTitleText.verticalOverflow = VerticalWrapMode.Truncate;
                if (mm != null && mm.ActiveMissionIndex > 0 && mm.TotalMissionCount > 0)
                {
                    missionTitleText.text = $"{mm.ActiveMissionIndex}/{mm.TotalMissionCount} · {rawTitle}{medalBadge}";
                }
                else
                {
                    missionTitleText.text = $"{rawTitle}{medalBadge}";
                }
            }
            if (missionObjectiveText != null)
            {
                string rawObj = LocalizationService.Tr(step.objectiveKey, string.Empty);
                MissionManager mm = MissionManager.Instance;
                if (mm != null && mm.CurrentStepNumber > 0 && mm.ActiveMissionStepCount > 1)
                {
                    missionObjectiveText.text = $"({mm.CurrentStepNumber}/{mm.ActiveMissionStepCount}) {rawObj}";
                }
                else
                {
                    missionObjectiveText.text = rawObj;
                }
            }

            RefreshMissionBoxLayout();
        }

        private void HandleDialogueLineShown(string speaker, string body)
        {
            ClearDialogueChoices();
            ApplySubtitleSize();
            if (dialogueSpeakerText != null) dialogueSpeakerText.text = speaker;
            if (dialogueBodyText != null) dialogueBodyText.text = body;
            if (dialoguePanel != null && !dialoguePanel.activeSelf)
            {
                AnimateOverlayPanel(dialoguePanel, opening: true, ref _dlgAnimRoutine);
            }
        }

        // Story dialogues that end in a decision (Ch.6 finale, Ch.8 finale, GTA chain M4/M6) wait for
        // MissionManager.SelectDialogueChoice — without these buttons the player was soft-locked in the dialogue.
        private void HandleDialogueChoicesShown(DialogueData data)
        {
            ClearDialogueChoices();
            if (data == null || data.choices == null || data.choices.Count == 0 || dialoguePanel == null) return;

            if (!dialoguePanel.activeSelf) AnimateOverlayPanel(dialoguePanel, opening: true, ref _dlgAnimRoutine);
            if (dialogueContinueButton != null) dialogueContinueButton.gameObject.SetActive(false);
            if (_dialogueSkipButton != null) _dialogueSkipButton.gameObject.SetActive(false);

            Transform host = dialogueContinueButton != null ? dialogueContinueButton.transform.parent : dialoguePanel.transform;
            _dlgChoiceRow = new GameObject("DialogueChoiceRow", typeof(RectTransform), typeof(VerticalLayoutGroup));
            _dlgChoiceRow.transform.SetParent(host, false);
            RectTransform rowRt = (RectTransform)_dlgChoiceRow.transform;
            if (dialogueContinueButton != null)
            {
                RectTransform contRt = (RectTransform)dialogueContinueButton.transform;
                rowRt.anchorMin = contRt.anchorMin;
                rowRt.anchorMax = contRt.anchorMax;
                rowRt.pivot = contRt.pivot;
                rowRt.anchoredPosition = contRt.anchoredPosition;
            }
            else
            {
                rowRt.anchorMin = rowRt.anchorMax = rowRt.pivot = new Vector2(0.5f, 0f);
                rowRt.anchoredPosition = new Vector2(0f, 16f);
            }
            rowRt.sizeDelta = new Vector2(560f, 64f * data.choices.Count);
            VerticalLayoutGroup vl = _dlgChoiceRow.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 8f;
            vl.childAlignment = TextAnchor.LowerCenter;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            for (int i = 0; i < data.choices.Count; i++)
            {
                DialogueChoice choice = data.choices[i];
                string label = LocalizationService.Tr(choice.labelKey, choice.labelKey);
                Button b = OurWorldUiKit.CreatePillButton(
                    "DialogueChoice_" + (i + 1), _dlgChoiceRow.transform, $"{i + 1}. {label}", 20,
                    i == 0 ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceBg,
                    OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _,
                    () =>
                    {
                        ClearDialogueChoices();
                        MissionManager.Instance?.SelectDialogueChoice(choice);
                    });
                LayoutElement le = b.gameObject.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
                le.minHeight = le.preferredHeight = 56f;
            }
        }

        private void ClearDialogueChoices()
        {
            if (_dlgChoiceRow != null)
            {
                Destroy(_dlgChoiceRow);
                _dlgChoiceRow = null;
            }
            if (dialogueContinueButton != null && !dialogueContinueButton.gameObject.activeSelf)
                dialogueContinueButton.gameObject.SetActive(true);
            if (_dialogueSkipButton != null && !_dialogueSkipButton.gameObject.activeSelf)
                _dialogueSkipButton.gameObject.SetActive(true);
        }

        private void HandleDialogueClosed()
        {
            ClearDialogueChoices();
            if (dialoguePanel != null && dialoguePanel.activeSelf)
            {
                AnimateOverlayPanel(dialoguePanel, opening: false, ref _dlgAnimRoutine);
            }
        }

        private void HandleMissionCompletedBanner(string missionTitle)
        {
            if (bannerPanel == null || bannerText == null) return;
            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(ShowBannerRoutine(
                $"{LocalizationService.Tr("ui.hud.mission_complete", "Görev Tamamlandı")}\n{missionTitle}"));
        }

        private void HandleMissionFailed(string reason)
        {
            RefreshCancelButtonState();
            if (failedReasonText != null) failedReasonText.text = reason;
            AnimateOverlayPanel(failedPanel, opening: true, ref _failAnimRoutine);
        }

        private void HandleTailStatusChanged(TailWarningState state, float distance)
        {
            if (tailWarningContainer == null || tailWarningText == null) return;

            bool show = state != TailWarningState.None;
            tailWarningContainer.SetActive(show);
            if (!show) return;

            switch (state)
            {
                case TailWarningState.TooClose:
                    tailWarningText.text = $"{LocalizationService.Tr("ui.hud.tail_too_close")} ({Mathf.RoundToInt(distance)}m)";
                    if (tailWarningBackground != null) tailWarningBackground.color = DangerRedColor;
                    break;
                case TailWarningState.TooFar:
                    tailWarningText.text = $"{LocalizationService.Tr("ui.hud.tail_too_far")} ({Mathf.RoundToInt(distance)}m)";
                    if (tailWarningBackground != null) tailWarningBackground.color = new Color(0.76f, 0.48f, 0.18f, 0.85f);
                    break;
                default:
                    tailWarningText.text = $"{LocalizationService.Tr("ui.hud.tail_good")} ({Mathf.RoundToInt(distance)}m)";
                    if (tailWarningBackground != null) tailWarningBackground.color = new Color(0.18f, 0.46f, 0.42f, 0.80f);
                    break;
            }
        }

        private void HandleGraphicsTierChanged(GraphicsTier tier)
        {
            if (graphicsTierLabel != null)
            {
                graphicsTierLabel.text = tier switch
                {
                    GraphicsTier.Low => LocalizationService.Tr("ui.btn.gfx_low", "Kalite: Düşük"),
                    GraphicsTier.High => LocalizationService.Tr("ui.btn.gfx_high", "Kalite: Yüksek"),
                    GraphicsTier.Ultra => LocalizationService.Tr("ui.btn.gfx_ultra", "Kalite: Ultra"),
                    _ => LocalizationService.Tr("ui.btn.gfx_med", "Kalite: Orta")
                };
            }
        }

        private void HandleTelemetryUpdated(string summary)
        {
            if (telemetryText != null)
            {
                telemetryText.text = summary;
            }
        }

        private void ToggleTelemetryPanel()
        {
            if (telemetryPanel != null)
            {
                telemetryPanel.SetActive(!telemetryPanel.activeSelf);
            }
        }

        private void HandleExportPerfReport()
        {
            if (PerformanceMonitor.Instance == null) return;
            PerformanceMonitor.Instance.ExportBenchmarkReport();
            ShowToast(LocalizationService.Tr("ui.hud.perf_saved", "Performans raporu kaydedildi (ourworld_perf_log.txt)"));
        }

        private void ShowToast(string message)
        {
            if (statusToastText == null) return;
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            statusToastText.text = UiArt.Clean(message);
            statusToastText.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(2.8f);
            statusToastText.gameObject.SetActive(false);
        }

        private IEnumerator ShowBannerRoutine(string message)
        {
            bannerText.text = message;
            CanvasGroup cg = EnsureCanvasGroup(bannerPanel);
            RectTransform rt = bannerPanel.GetComponent<RectTransform>();
            float fit = ResponsiveTabletLayout.ComputeModalFitScale(rt);
            bannerPanel.SetActive(true);

            float t = 0f;
            while (t < 0.2f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.2f));
                cg.alpha = k;
                if (rt != null) rt.localScale = Vector3.one * (Mathf.Lerp(0.94f, 1f, k) * fit);
                yield return null;
            }
            cg.alpha = 1f;
            if (rt != null) rt.localScale = Vector3.one * fit;

            yield return new WaitForSecondsRealtime(2.2f);

            t = 0f;
            while (t < 0.2f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(t / 0.2f));
                cg.alpha = k;
                if (rt != null) rt.localScale = Vector3.one * (Mathf.Lerp(0.94f, 1f, k) * fit);
                yield return null;
            }
            bannerPanel.SetActive(false);
        }

        private void AnimateOverlayPanel(GameObject panel, bool opening, ref Coroutine routineSlot)
        {
            if (panel == null) return;
            if (routineSlot != null) StopCoroutine(routineSlot);
            routineSlot = StartCoroutine(PanelFadeScaleRoutine(panel, opening));
        }

        private static IEnumerator PanelFadeScaleRoutine(GameObject panel, bool opening)
        {
            CanvasGroup cg = EnsureCanvasGroup(panel);
            RectTransform rt = panel.GetComponent<RectTransform>();
            float fit = ResponsiveTabletLayout.ComputeModalFitScale(rt);

            if (opening)
            {
                panel.SetActive(true);
                cg.alpha = 0f;
            }

            const float duration = 0.20f;
            float startAlpha = cg.alpha;
            float endAlpha = opening ? 1f : 0f;
            Vector3 startScale = Vector3.one * ((opening ? 0.94f : 1f) * fit);
            Vector3 endScale = Vector3.one * ((opening ? 1f : 0.94f) * fit);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                cg.alpha = Mathf.Lerp(startAlpha, endAlpha, t);
                if (rt != null) rt.localScale = Vector3.Lerp(startScale, endScale, t);
                yield return null;
            }

            cg.alpha = endAlpha;
            if (rt != null) rt.localScale = opening ? Vector3.one * fit : endScale;
            if (!opening)
            {
                panel.SetActive(false);
            }
        }

        private static CanvasGroup EnsureCanvasGroup(GameObject go)
        {
            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = go.AddComponent<CanvasGroup>();
            }
            return cg;
        }
    }
}
