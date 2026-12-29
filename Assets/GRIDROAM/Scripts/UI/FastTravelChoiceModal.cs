using System;
using OurWorld.Core;
using OurWorld.Core.Ads;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Shared mobile-ergonomic travel choice modal shown whenever the player selects a destination
    /// from the Main/Pause Menu (Districts, Sports, Jobs/Career), Phone Map, Activity List, or Hub.
    ///
    /// Offers three clear choices:
    /// 1. Watch a Rewarded Ad to teleport for free (AdPlacements.RewardedFastTravel).
    /// 2. Ride a taxi for 200 TL, charged upon boarding.
    /// 3. Get free GPS directions (street-following waypoint route).
    /// </summary>
    public sealed class FastTravelChoiceModal : MonoBehaviour
    {
        public const int CashTeleportCost = IslandTaxiSystem.PassengerFare;
        public const int CanvasSortingOrder = 340;

        public static FastTravelChoiceModal Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._root != null && Instance._root.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private Canvas _canvas;
        private GameObject _root;
        private Text _titleText;
        private Text _subtitleText;
        private Text _feedbackText;
        private Button _adBtn;
        private Text _adBtnLabel;
        private Button _cashBtn;
        private Text _cashBtnLabel;
        private Button _routeBtn;
        private Text _routeBtnLabel;
        private Text _cancelBtnLabel;

        private Vector3 _targetPos;
        private float? _targetYaw;
        private string _destinationName = string.Empty;
        private Action<bool> _onFinished; // arg: true for taxi or teleport, false if GPS route set
        private bool _adFlowInFlight;
        private readonly object _modalLockToken = new object();

        public static FastTravelChoiceModal EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_FastTravelChoiceModal");
            DontDestroyOnLoad(go);
            return go.AddComponent<FastTravelChoiceModal>();
        }

        /// <summary>
        /// Opens the 3-choice fast travel dialog for <paramref name="destinationName"/> at <paramref name="targetPos"/>.
        /// <paramref name="onFinished"/> receives true for taxi or teleport, or false when free GPS directions were chosen.
        /// </summary>
        public static void Show(Vector3 targetPos, string destinationName, float? targetYaw = null, Action<bool> onFinished = null)
        {
            FastTravelChoiceModal modal = EnsureInstance();
            modal.OpenInternal(targetPos, destinationName, targetYaw, onFinished);
        }

        public static void CloseIfOpen()
        {
            if (Instance != null) Instance.Close();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUi();
        }

        private void OnDestroy()
        {
            PlayerModeController.Instance?.SetModalLock(_modalLockToken, false);
            if (Instance == this) Instance = null;
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();

            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CanvasSortingOrder; // Above MainMenu (300), PremiumStore (320) & PhonePanel; below WhatsNew (900)
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(scaler);
            gameObject.AddComponent<GraphicRaycaster>();

            // Root container (hosts sibling dim scrim + safe-area card so tapping inside card never bubbles to scrim cancel)
            _root = new GameObject("ModalRoot", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            RectTransform rootRt = (RectTransform)_root.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Dim scrim sibling behind card (tap outside card to close)
            GameObject scrim = new GameObject("ScrimBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            scrim.transform.SetParent(_root.transform, false);
            RectTransform scrimRt = (RectTransform)scrim.transform;
            scrimRt.anchorMin = Vector2.zero;
            scrimRt.anchorMax = Vector2.one;
            scrimRt.offsetMin = Vector2.zero;
            scrimRt.offsetMax = Vector2.zero;
            scrim.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.78f);
            Button scrimBtn = scrim.GetComponent<Button>();
            scrimBtn.transition = Selectable.Transition.None;
            scrimBtn.onClick.AddListener(HandleCancel);

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(_root.transform);

            // Centered Card
            GameObject card = new GameObject("TravelCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            RectTransform cardRt = (RectTransform)card.transform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(720f, 520f);
            ResponsiveTabletLayout.FitModalToSafeArea(cardRt);
            Image cardImg = card.GetComponent<Image>();
            cardImg.sprite = OurWorldUiKit.SubCardSprite;
            cardImg.type = Image.Type.Sliced;
            cardImg.color = new Color(0.09f, 0.11f, 0.15f, 0.98f);
            cardImg.raycastTarget = true;
            OurWorldUiKit.AddCardDropShadow(card.transform, 28f, -12f, 0.62f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(1.0f, 0.80f, 0.24f, 0.42f));

            // Gold accent header bar
            GameObject bar = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(card.transform, false);
            RectTransform barRt = (RectTransform)bar.transform;
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(0f, 6f);
            bar.GetComponent<Image>().color = OurWorldUiKit.AccentGold;

            // Title & Subtitle
            _titleText = OurWorldUiKit.CreateText("Title", card.transform, "", 30, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            OurWorldUiKit.UseDisplayFont(_titleText);
            Place(_titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -72f), new Vector2(-28f, -20f));
            _titleText.resizeTextForBestFit = true;
            _titleText.resizeTextMinSize = 18;
            _titleText.resizeTextMaxSize = 30;

            _subtitleText = OurWorldUiKit.CreateText("Subtitle", card.transform, "", 19, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleCenter);
            Place(_subtitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -112f), new Vector2(-28f, -74f));
            _subtitleText.resizeTextForBestFit = true;
            _subtitleText.resizeTextMinSize = 14;
            _subtitleText.resizeTextMaxSize = 19;

            // Button Stack
            GameObject stack = new GameObject("ButtonsStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stack.transform.SetParent(card.transform, false);
            Place((RectTransform)stack.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(36f, 108f), new Vector2(-36f, -126f));
            VerticalLayoutGroup vlg = stack.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            // 1. Rewarded Ad Teleport (Free)
            _adBtn = OurWorldUiKit.CreatePillButton("Btn_TeleportAd", stack.transform, "", 22,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _adBtnLabel, HandleAdTeleport);

            // 2. Taxi ride
            _cashBtn = OurWorldUiKit.CreatePillButton("Btn_TeleportCash", stack.transform, "", 22,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _cashBtnLabel, HandleTaxi);

            // 3. Free GPS Directions
            _routeBtn = OurWorldUiKit.CreatePillButton("Btn_GpsRoute", stack.transform, "", 22,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _routeBtnLabel, HandleGpsDirections);

            // Feedback line
            _feedbackText = OurWorldUiKit.CreateText("Feedback", card.transform, "", 17, FontStyle.Bold, OurWorldUiKit.AccentCoral, TextAnchor.MiddleCenter);
            Place(_feedbackText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(28f, 62f), new Vector2(-28f, 100f));

            // Cancel button
            Button cancelBtn = OurWorldUiKit.CreatePillButton("Btn_Cancel", card.transform, "", 18,
                new Color(0.16f, 0.18f, 0.23f, 0.95f), OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out _cancelBtnLabel, HandleCancel);
            Place((RectTransform)cancelBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-120f, 14f), new Vector2(120f, 56f));

            _root.SetActive(false);
        }

        private void OpenInternal(Vector3 targetPos, string destinationName, float? targetYaw, Action<bool> onFinished)
        {
            _targetPos = targetPos;
            _targetYaw = targetYaw;
            _destinationName = string.IsNullOrWhiteSpace(destinationName)
                ? (LocalizationService.IsEnglish ? "Selected Destination" : "Seçilen Hedef")
                : destinationName;
            _onFinished = onFinished;
            _adFlowInFlight = false;

            // Ensure ads manager is initialized & rewarded ad preloaded
            OurWorldAdsManager ads = OurWorldAdsManager.EnsureInstance();
            if (ads.IsEnabled)
            {
                if (!ads.IsInitialized) ads.RequestConsentAndInitialize();
                else ads.PreloadRewarded(AdPlacements.RewardedFastTravel);
            }

            RefreshLabels(feedback: string.Empty);
            SetButtonsInteractable(true);
            PlayerModeController.Instance?.SetModalLock(_modalLockToken, true);
            _root.SetActive(true);
            transform.SetAsLastSibling();
        }

        private void SetButtonsInteractable(bool interactable)
        {
            if (_adBtn != null) _adBtn.interactable = interactable;
            if (_cashBtn != null) _cashBtn.interactable = interactable;
            if (_routeBtn != null) _routeBtn.interactable = interactable;
        }

        private void RefreshLabels(string feedback)
        {
            bool en = LocalizationService.IsEnglish;
            Vector3 from = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            float dist = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(_targetPos.x, 0f, _targetPos.z));
            string distTxt = dist >= 1000f ? $"{dist / 1000f:0.0} km" : $"{Mathf.RoundToInt(dist / 10f) * 10} m";
            int balance = SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.money : 0;

            if (_titleText != null) _titleText.text = _destinationName;
            if (_subtitleText != null)
            {
                _subtitleText.text = en
                    ? $"Distance: {distTxt}   ·   Wallet: {balance:N0} ₺   ·   Choose how to travel"
                    : $"Mesafe: {distTxt}   ·   Cüzdan: {balance:N0} ₺   ·   Nasıl gitmek istersin?";
            }

            if (_adBtnLabel != null)
            {
                _adBtnLabel.text = en
                    ? "Watch Rewarded Ad · Teleport (Free)"
                    : "Ödüllü Reklam İzle · Işınlan (Ücretsiz)";
            }

            if (_cashBtnLabel != null)
            {
                _cashBtnLabel.text = en
                    ? $"Take a Taxi ({CashTeleportCost} ₺)"
                    : $"Taksiyle Git ({CashTeleportCost} ₺)";
            }

            if (_routeBtnLabel != null)
            {
                _routeBtnLabel.text = en
                    ? "Get GPS Directions (Free)"
                    : "Yol Tarifi Al · GPS Rotası (Ücretsiz)";
            }

            if (_cancelBtnLabel != null) _cancelBtnLabel.text = en ? "Cancel" : "Vazgeç";
            if (_feedbackText != null) _feedbackText.text = feedback ?? string.Empty;
        }

        private void HandleAdTeleport()
        {
            if (_adFlowInFlight) return;
            GameFeelAudio.PlayUiClick();
            bool en = LocalizationService.IsEnglish;

            // Validate gameplay rules BEFORE showing an ad so the player never wastes an ad watch!
            if (!PhonePanelController.TryValidateFastTravel(_targetPos, out string err, out bool isDriving, out Vector3 safeDest))
            {
                RefreshLabels(err);
                return;
            }

            OurWorldAdsManager ads = OurWorldAdsManager.EnsureInstance();
            if (!ads.IsEnabled)
            {
                RefreshLabels(en
                    ? "Rewarded ads are currently disabled. Use 200 ₺ or GPS Directions."
                    : "Ödüllü reklam şu an kapalı. 200 ₺ ile taksiye binebilir veya Yol Tarifi alabilirsin.");
                return;
            }

            if (!ads.IsInitialized)
            {
                ads.RequestConsentAndInitialize();
                RefreshLabels(en
                    ? "Loading ad service... Try again in a moment, or use 200 ₺ / GPS."
                    : "Reklam hazırlanıyor... Birkaç saniye sonra tekrar dene veya 200 ₺ / Yol Tarifi kullan.");
                return;
            }

            _adFlowInFlight = true;
            SetButtonsInteractable(false);
            bool rewarded = false;
            bool closed = false;
            bool teleported = false;
            ads.ShowRewarded(
                AdPlacements.RewardedFastTravel,
                onRewarded: _ =>
                {
                    rewarded = true;
                    // Reversed SDK callback order (Close arrived before Reward): complete teleport now!
                    if (closed && !teleported && _root != null && _root.activeSelf)
                    {
                        teleported = true;
                        _adFlowInFlight = false;
                        SetButtonsInteractable(true);
                        CompleteTeleport(safeDest, isDriving);
                    }
                },
                onCompleted: result =>
                {
                    closed = true;
                    _adFlowInFlight = false;
                    SetButtonsInteractable(true);
                    if (teleported) return;
                    if (rewarded || result == AdShowResult.Rewarded)
                    {
                        teleported = true;
                        CompleteTeleport(safeDest, isDriving);
                    }
                    else if (result == AdShowResult.DismissedWithoutReward)
                    {
                        RefreshLabels(en
                            ? "Watch the full ad to teleport for free!"
                            : "Ücretsiz ışınlanmak için reklamı sonuna kadar izlemelisin!");
                    }
                    else if (result == AdShowResult.NotReady || result == AdShowResult.BlockedByPacing)
                    {
                        ads.PreloadRewarded(AdPlacements.RewardedFastTravel);
                        RefreshLabels(en
                            ? "Ad is loading — try again shortly, or use 200 ₺ / GPS Directions."
                            : "Reklam yükleniyor — birazdan tekrar dene ya da 200 ₺ / Yol Tarifi seç.");
                    }
                    else
                    {
                        RefreshLabels(en
                            ? "Ad unavailable right now. Use 200 ₺ or free GPS Directions."
                            : "Şu an reklam bulunamadı. 200 ₺ ile taksiye binebilir veya Yol Tarifi alabilirsin.");
                    }
                });
        }

        private void HandleTaxi()
        {
            if (_adFlowInFlight) return;
            GameFeelAudio.PlayUiClick();
            bool en = LocalizationService.IsEnglish;

            if (!PhonePanelController.TryValidateFastTravel(_targetPos, out string err, out bool isDriving, out Vector3 safeDest))
            {
                RefreshLabels(err);
                return;
            }

            if (isDriving || IslandBusSystem.Instance?.IsPlayerOnBus == true)
            {
                RefreshLabels(en ? "Step out of your vehicle first." : "Önce araçtan in.");
                return;
            }
            if (!IslandTaxiSystem.EnsureInstance().RequestRide(safeDest, _destinationName, out err))
            {
                RefreshLabels(err);
                return;
            }
            Action<bool> finished = _onFinished;
            Close();
            finished?.Invoke(true);
        }

        private void CompleteTeleport(Vector3 safeDest, bool isDriving)
        {
            PhonePanelController.ExecuteFastTravelLanding(safeDest, _targetPos, _targetYaw, isDriving);
            GameFeelAudio.PlayCoinChime();
            PlayerModeController.Instance?.RaiseStatusMessage(LocalizationService.IsEnglish
                ? $"Teleported to {_destinationName} (Rewarded Ad)" : $"Işınlandın: {_destinationName} (Ödüllü Reklam)");
            AnalyticsService.LogEvent("fast_travel_teleport", ("method", "rewarded_ad"), ("destination", _destinationName));

            Action<bool> cb = _onFinished;
            Close();
            cb?.Invoke(true);
        }

        private void HandleGpsDirections()
        {
            if (_adFlowInFlight) return;
            GameFeelAudio.PlayUiClick();
            bool en = LocalizationService.IsEnglish;

            PhonePanelController.Instance?.SetCustomWaypoint(_targetPos, _destinationName);
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"GPS Route Set: {_destinationName} — Follow the radar!"
                : $"Yol Tarifi Çizildi: {_destinationName} — GPS rotasını takip et!");

            AnalyticsService.LogEvent("fast_travel_gps_route", ("destination", _destinationName));

            Action<bool> cb = _onFinished;
            Close();
            cb?.Invoke(false);
        }

        private void HandleCancel()
        {
            if (_adFlowInFlight) return;
            GameFeelAudio.PlayUiClick();
            Close();
        }

        public void Close()
        {
            _adFlowInFlight = false;
            _onFinished = null;
            SetButtonsInteractable(true);
            PlayerModeController.Instance?.SetModalLock(_modalLockToken, false);
            if (_root != null) _root.SetActive(false);
        }

        private static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }
    }
}
