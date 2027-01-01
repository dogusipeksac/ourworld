using System;
using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Gentle, completely optional &amp; dismissible 4-step Starter Onboarding Guide for a player's first 3 minutes:
    ///   Step 0: Hop in a car or visit Auto Gallery (+50 ₺)
    ///   Step 1: Open the City Guide / set a GPS route (+75 ₺)
    ///   Step 2: Try any job, auto service, farm, sport, or sea activity (+100 ₺)
    ///   Step 3: Explore a new district (+150 ₺)
    /// Never locks input, auto-skips for veteran saves, yields below NextGoalCard if visible,
    /// and hides completely on Main Menu, Wanted chases, Tactical Arena, Sport matches, and Photo Mode.
    /// </summary>
    public sealed class StarterOnboardingGuide : MonoBehaviour
    {
        public const int TotalSteps = 4;
        private static readonly int[] StepRewards = { 50, 75, 100, 150 };

        public static StarterOnboardingGuide Instance { get; private set; }

        private Canvas _canvas;
        private RectTransform _cardRect;
        private Text _eyebrowText;
        private Text _promptText;
        private Text _actionBtnLabel;
        private Image _progressFill;

        private bool _initializedStartPos;
        private Vector3 _initialPlayerPos;
        private string _initialDistrictId = string.Empty;
        private float _checkTimer = 0.5f;
        private int _renderedStep = -2;
        private bool _renderedLangEn;
        private RectTransform _cachedNextGoalCard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_StarterOnboardingGuide");
            DontDestroyOnLoad(go);
            go.AddComponent<StarterOnboardingGuide>();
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

        private void OnEnable()
        {
            WorldGuidePanel.OnGuideOpened += HandleGuideOpened;
            WorldGuidePanel.OnPlaceRouted += HandlePlaceRouted;
            PhonePanelController.OnCustomWaypointSet += HandleCustomWaypointSet;
            WorldWaypointBeaconAndMarker.OnCustomWaypointArrived += HandleCustomWaypointArrived;
            DistrictActivityBanner.OnDistrictEntered += HandleDistrictEntered;
        }

        private void OnDisable()
        {
            WorldGuidePanel.OnGuideOpened -= HandleGuideOpened;
            WorldGuidePanel.OnPlaceRouted -= HandlePlaceRouted;
            PhonePanelController.OnCustomWaypointSet -= HandleCustomWaypointSet;
            WorldWaypointBeaconAndMarker.OnCustomWaypointArrived -= HandleCustomWaypointArrived;
            DistrictActivityBanner.OnDistrictEntered -= HandleDistrictEntered;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static SaveData Data => SaveManager.Instance != null ? SaveManager.Instance.Data : null;

        private bool ShouldRun()
        {
            SaveData d = Data;
            if (d == null) return false;
            if (d.starterGuideDismissed || d.starterGuideStep >= TotalSteps) return false;

            // Auto-skip for experienced/veteran players who already know the city
            if (d.starterGuideStep == 0 &&
                (d.totalPlayTimeSeconds > 600f ||
                 (d.completedMissionIds != null && d.completedMissionIds.Count >= 3) ||
                 (d.discoveredLandmarkIds != null && d.discoveredLandmarkIds.Count >= 6)))
            {
                d.starterGuideStep = TotalSteps;
                return false;
            }

            return true;
        }

        private void HandleGuideOpened()
        {
            if (ShouldRun() && Data.starterGuideStep == 1)
            {
                CompleteCurrentStep();
            }
        }

        private void HandlePlaceRouted(GuidePlace _)
        {
            if (ShouldRun() && Data.starterGuideStep == 1)
            {
                CompleteCurrentStep();
            }
        }

        private void HandleCustomWaypointSet(Vector3 _, string __)
        {
            if (ShouldRun() && Data.starterGuideStep == 1)
            {
                CompleteCurrentStep();
            }
        }

        private void HandleCustomWaypointArrived(Vector3 _, string __)
        {
            if (ShouldRun() && Data.starterGuideStep == 2)
            {
                CompleteCurrentStep();
            }
        }

        private void HandleDistrictEntered(WorldDistrictDef district)
        {
            if (!ShouldRun()) return;
            if (string.IsNullOrEmpty(_initialDistrictId))
            {
                _initialDistrictId = district.Id;
                return;
            }
            if (Data.starterGuideStep == 3 && !string.Equals(district.Id, _initialDistrictId, StringComparison.Ordinal))
            {
                CompleteCurrentStep();
            }
        }

        private void Update()
        {
            if (!ShouldRun())
            {
                SetVisible(false);
                return;
            }

            PlayerModeController pm = PlayerModeController.Instance;
            bool wanted = PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsWanted;
            bool blocked = pm == null ||
                           wanted ||
                           MainMenuController.IsMenuActive ||
                           StoryIntroOverlay.IsShowing ||
                           pm.IsModalLocked ||
                           (MobileDrivingAndPhotoHud.Instance != null && MobileDrivingAndPhotoHud.Instance.IsPhotoModeActive) ||
                           pm.CurrentMode == ControlMode.ArenaSport ||
                           pm.CurrentMode == ControlMode.Tennis ||
                           (TableTennisMiniGame.Instance != null && TableTennisMiniGame.Instance.IsPlaying) ||
                           (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing);

            if (blocked)
            {
                SetVisible(false);
                return;
            }

            if (!_initializedStartPos)
            {
                _initializedStartPos = true;
                _initialPlayerPos = pm.ActiveWorldPosition;
                if (WorldGuideDirectory.TryGetDistrictAt(_initialPlayerPos, out WorldDistrictDef startDist))
                {
                    _initialDistrictId = startDist.Id;
                }
            }

            EnsureUiBuilt();
            SetVisible(true);
            PositionBelowGoalCardIfNeeded();
            RefreshCardContent();

            _checkTimer -= Time.unscaledDeltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = 0.55f;

            EvaluateAutomaticStepCompletion(pm);
        }

        private void EvaluateAutomaticStepCompletion(PlayerModeController pm)
        {
            SaveData d = Data;
            if (d == null) return;
            Vector3 p = pm.ActiveWorldPosition;

            switch (d.starterGuideStep)
            {
                case 0:
                {
                    // Step 0: Hop into a vehicle OR reach Auto Gallery
                    bool nearGallery = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(-115f, 56f)) <= 28f;
                    if (pm.IsDriving || pm.CurrentMode == ControlMode.Driving || nearGallery)
                    {
                        CompleteCurrentStep();
                    }
                    break;
                }
                case 2:
                {
                    // Step 2: Try any job, farm, auto service, fishing, boating, or earn money
                    bool hasJob = JobManager.Instance != null && JobManager.Instance.HasActiveJob;
                    bool nearService = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(130f, 28f)) <= 24f;
                    bool nearFarm = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(182f, 0f)) <= 32f;
                    bool nearValet = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(ValetParkingJob.StandPosition.x, ValetParkingJob.StandPosition.z)) <= 22f;
                    bool boating = LakeBoatingManager.Instance != null && LakeBoatingManager.Instance.IsBoating;
                    if (hasJob || nearService || nearFarm || nearValet || boating ||
                        d.deliveriesDone > 0 || d.taxiFaresDone > 0 || d.litterCollectedCount > 0 || d.totalCropsHarvested > 0)
                    {
                        CompleteCurrentStep();
                    }
                    break;
                }
                case 3:
                {
                    // Step 3: Explore a new district or travel > 140m away from start
                    float moved = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(_initialPlayerPos.x, _initialPlayerPos.z));
                    if (moved >= 140f || LandmarkDiscoverySystem.DiscoveredCount >= 2)
                    {
                        CompleteCurrentStep();
                    }
                    break;
                }
            }
        }

        public void CompleteCurrentStep()
        {
            SaveData d = Data;
            if (d == null || d.starterGuideStep >= TotalSteps) return;

            int finishedStep = d.starterGuideStep;
            int reward = finishedStep < StepRewards.Length ? StepRewards[finishedStep] : 50;
            d.starterGuideStep = finishedStep + 1;

            SaveManager sm = SaveManager.Instance;
            if (sm != null)
            {
                sm.AddMoney(reward);
                sm.Save();
            }

            bool en = LocalizationService.IsEnglish;
            PlayerModeController pm = PlayerModeController.Instance;
            if (d.starterGuideStep >= TotalSteps)
            {
                GameFeelAudio.PlayMilestoneFanfare();
                pm?.RaiseStatusMessage(en
                    ? $"★ Starter Guide Complete! +{reward} ₺ — The whole city is yours!"
                    : $"★ Başlangıç Rehberi Tamamlandı! +{reward} ₺ — Tüm şehir senin!");
                SetVisible(false);
            }
            else
            {
                GameFeelAudio.PlayCoinChime();
                pm?.RaiseStatusMessage(en
                    ? $"✓ Guide Step {finishedStep + 1}/{TotalSteps} complete! +{reward} ₺"
                    : $"✓ Rehber Adımı {finishedStep + 1}/{TotalSteps} tamam! +{reward} ₺");
            }

            if (pm != null)
            {
                VisualEffectsManager.SpawnFloatingText(pm.ActiveWorldPosition + Vector3.up * 2.4f, $"+{reward} ₺", OurWorldUiKit.AccentGold, scale: 1.3f, duration: 1.6f);
            }
            _renderedStep = -2;
        }

        private void HandleActionClicked()
        {
            GameFeelAudio.PlayUiClick();
            SaveData d = Data;
            if (d == null) return;

            switch (d.starterGuideStep)
            {
                case 0:
                {
                    // Route to nearest parked vehicle or Auto Gallery
                    Vector3 target = new Vector3(-115f, 0.2f, 56f);
                    string label = LocalizationService.IsEnglish ? "Auto Gallery" : "Oto Galeri";
                    PlayerModeController pm = PlayerModeController.Instance;
                    if (pm != null)
                    {
                        Vector3 p = pm.ActiveWorldPosition;
                        SedanVehicleController[] cars = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude);
                        float bestSq = 95f * 95f;
                        for (int i = 0; i < cars.Length; i++)
                        {
                            if (cars[i] == null) continue;
                            float dSq = (cars[i].transform.position - p).sqrMagnitude;
                            if (dSq < bestSq)
                            {
                                bestSq = dSq;
                                target = cars[i].transform.position;
                                label = LocalizationService.IsEnglish ? "Nearby Car" : "Yakındaki Araç";
                            }
                        }
                    }
                    PhonePanelController.Instance?.SetCustomWaypoint(target, label, WorldGuideDirectory.CategoryColor(GuideCategory.Vehicles));
                    break;
                }
                case 1:
                    WorldGuidePanel.OpenGuide(-1);
                    break;
                case 2:
                    WorldGuidePanel.OpenGuide((int)GuideCategory.Jobs);
                    break;
                case 3:
                    PhonePanelController.Instance?.OpenToMapAndRecenter();
                    break;
            }
        }

        private void HandleDismissClicked()
        {
            GameFeelAudio.PlayUiClick();
            SaveData d = Data;
            if (d != null)
            {
                d.starterGuideDismissed = true;
                SaveManager.Instance?.Save();
            }
            SetVisible(false);
        }

        private void PositionBelowGoalCardIfNeeded()
        {
            if (_cardRect == null) return;
            if (_cachedNextGoalCard == null)
            {
                GameHUDController hud = FindAnyObjectByType<GameHUDController>();
                if (hud != null)
                {
                    Transform safe = hud.transform.Find("SafeAreaRoot") ?? hud.transform;
                    _cachedNextGoalCard = safe.Find("NextGoalCard") as RectTransform;
                }
            }

            bool goalVisible = _cachedNextGoalCard != null && _cachedNextGoalCard.gameObject.activeInHierarchy;
            float targetY = goalVisible ? -236f : -176f;
            if (Mathf.Abs(_cardRect.anchoredPosition.y - targetY) > 0.5f)
            {
                _cardRect.anchoredPosition = new Vector2(-18f, targetY);
            }
        }

        private void RefreshCardContent()
        {
            SaveData d = Data;
            if (d == null) return;
            bool en = LocalizationService.IsEnglish;
            if (_renderedStep == d.starterGuideStep && _renderedLangEn == en) return;

            _renderedStep = d.starterGuideStep;
            _renderedLangEn = en;

            int step = Mathf.Clamp(d.starterGuideStep, 0, TotalSteps - 1);
            int reward = StepRewards[step];

            string prompt;
            string btnText;
            switch (step)
            {
                case 0:
                    prompt = en ? "Hop in a nearby car or visit Auto Gallery" : "Bir araca bin veya Oto Galeri'ye uğra";
                    btnText = en ? "Route" : "Rota";
                    break;
                case 1:
                    prompt = en ? "Open the City Guide to see everything" : "Rehber'i aç ve tüm aktiviteleri gör";
                    btnText = en ? "Guide" : "Rehber";
                    break;
                case 2:
                    prompt = en ? "Try a job, Auto Service, Farm or Sport" : "Bir iş, Oto Servis, Çiftlik veya Spor dene";
                    btnText = en ? "Pick" : "Seç";
                    break;
                default:
                    prompt = en ? "Drive or walk into a new district" : "Haritadan yeni bir mahalleye git";
                    btnText = en ? "Map" : "Harita";
                    break;
            }

            if (_eyebrowText != null)
            {
                _eyebrowText.text = en
                    ? $"QUICK START {step + 1}/{TotalSteps}  ·  +{reward} ₺"
                    : $"BAŞLANGIÇ REHBERİ {step + 1}/{TotalSteps}  ·  +{reward} ₺";
            }
            if (_promptText != null) _promptText.text = prompt;
            if (_actionBtnLabel != null) _actionBtnLabel.text = btnText;
            if (_progressFill != null)
            {
                float frac = Mathf.Clamp01((step + 0.25f) / TotalSteps);
                _progressFill.rectTransform.anchorMax = new Vector2(frac, 1f);
            }
        }

        private void SetVisible(bool v)
        {
            if (_cardRect != null && _cardRect.gameObject.activeSelf != v)
            {
                _cardRect.gameObject.SetActive(v);
            }
        }

        private void EnsureUiBuilt()
        {
            if (_canvas != null) return;
            OurWorldUiKit.EnsureInitialized();

            GameObject cGo = new GameObject("Canvas_StarterOnboardingGuide", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 14;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            GameObject card = new GameObject("StarterOnboardingCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            _cardRect = (RectTransform)card.transform;
            _cardRect.anchorMin = _cardRect.anchorMax = _cardRect.pivot = new Vector2(1f, 1f);
            _cardRect.anchoredPosition = new Vector2(-18f, -176f);
            _cardRect.sizeDelta = new Vector2(362f, 76f);

            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.052f, 0.145f, 0.228f, 0.90f));
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(OurWorldUiKit.AccentTeal.r, OurWorldUiKit.AccentTeal.g, OurWorldUiKit.AccentTeal.b, 0.50f));

            // Progress bar along top edge
            GameObject track = new GameObject("Track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(card.transform, false);
            RectTransform trRt = (RectTransform)track.transform;
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.offsetMin = new Vector2(10f, -6f);
            trRt.offsetMax = new Vector2(-10f, -2f);
            Image trImg = track.GetComponent<Image>();
            trImg.color = new Color(1f, 1f, 1f, 0.12f);
            trImg.raycastTarget = false;

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform flRt = (RectTransform)fill.transform;
            flRt.anchorMin = Vector2.zero;
            flRt.anchorMax = new Vector2(0.25f, 1f);
            flRt.offsetMin = flRt.offsetMax = Vector2.zero;
            _progressFill = fill.GetComponent<Image>();
            _progressFill.color = OurWorldUiKit.AccentTeal;
            _progressFill.raycastTarget = false;

            _eyebrowText = OurWorldUiKit.CreateText("Eyebrow", card.transform, "", 12, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.MiddleLeft);
            _eyebrowText.raycastTarget = false;
            _eyebrowText.rectTransform.anchorMin = new Vector2(0f, 0.56f);
            _eyebrowText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _eyebrowText.rectTransform.offsetMin = new Vector2(12f, 0f);
            _eyebrowText.rectTransform.offsetMax = new Vector2(-132f, -8f);

            _promptText = OurWorldUiKit.CreateText("Prompt", card.transform, "", 14, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            _promptText.raycastTarget = false;
            _promptText.resizeTextForBestFit = true;
            _promptText.resizeTextMinSize = 11;
            _promptText.resizeTextMaxSize = 14;
            _promptText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _promptText.rectTransform.anchorMax = new Vector2(1f, 0.58f);
            _promptText.rectTransform.offsetMin = new Vector2(12f, 6f);
            _promptText.rectTransform.offsetMax = new Vector2(-132f, 0f);

            // Quick Action Pill Button
            Button actBtn = OurWorldUiKit.CreatePillButton("Btn_StarterAction", card.transform, "Rehber", 14,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _actionBtnLabel, HandleActionClicked);
            RectTransform aRt = (RectTransform)actBtn.transform;
            aRt.anchorMin = aRt.anchorMax = new Vector2(1f, 0.5f);
            aRt.pivot = new Vector2(1f, 0.5f);
            aRt.anchoredPosition = new Vector2(-46f, -2f);
            aRt.sizeDelta = new Vector2(82f, 44f);

            // Dismiss (X) Button
            Button closeBtn = OurWorldUiKit.CreatePillButton("Btn_StarterDismiss", card.transform, "✕", 15,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out _, HandleDismissClicked);
            RectTransform cRt = (RectTransform)closeBtn.transform;
            cRt.anchorMin = cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-8f, -2f);
            cRt.sizeDelta = new Vector2(32f, 44f);

            card.SetActive(false);
        }
    }
}
