using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.Core.Ads
{
    /// <summary>
    /// Central cross-platform Google AdMob manager for Our World (Android + iOS + Editor simulator).
    ///
    /// Dormant by default while <see cref="AdMobConfig.enabled"/> is false in Resources/AdMobConfig.json:
    /// no SDK init, no consent popups, and no ad requests occur until enabled and explicitly wired.
    ///
    /// Features built in:
    /// - Google UMP (GDPR/CCPA) consent + iOS ATT sequencing before SDK initialization.
    /// - Rewarded, Interstitial, and Adaptive Banner APIs with placement IDs.
    /// - Idempotent <see cref="AdRewardGate"/> (never double-grants, never grants on close alone).
    /// - <see cref="AdPacingController"/> (10-minute onboarding protection, interstitial cooldown & daily cap, Remove Ads support).
    /// - Automatic exponential backoff reloads and audio/timeScale pause restoration around full-screen ads.
    /// </summary>
    public sealed class OurWorldAdsManager : MonoBehaviour
    {
        public static OurWorldAdsManager Instance { get; private set; }

        public static OurWorldAdsManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_AdsManager");
            DontDestroyOnLoad(go);
            return go.AddComponent<OurWorldAdsManager>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            AdMobConfig cfg = AdMobConfig.LoadFromResources();
            // Do not even create a boot GameObject while ads are disabled & autoInitializeOnBoot is off.
            if (!cfg.enabled || !cfg.autoInitializeOnBoot) return;
            OurWorldAdsManager mgr = EnsureInstance();
            mgr.StartCoroutine(mgr.DelayedBootConsentAndInitRoutine());
        }

        private IEnumerator DelayedBootConsentAndInitRoutine()
        {
            // Wait ~1.2s real time so iOS launch screen finishes and UIApplicationStateActive is active for UMP + ATT.
            yield return new WaitForSecondsRealtime(1.2f);
            RequestConsentAndInitialize();
        }

        public AdMobConfig Config { get; private set; }
        public IAdProvider Provider { get; private set; }
        public AdPacingController Pacing { get; } = new AdPacingController();
        public AdRewardGate RewardGate { get; } = new AdRewardGate();

        public bool IsEnabled => Config != null && Config.enabled;
        public bool IsInitialized => Provider != null && Provider.IsInitialized;
        public bool IsFullscreenAdShowing => _isShowingFullscreen;
        public bool CanShowPrivacyOptions => IsEnabled && Provider != null && Provider.IsPrivacyOptionsRequired;
        public AdConsentStatus ConsentStatus => Provider != null ? Provider.ConsentStatus : AdConsentStatus.Unknown;
        public AdAttStatus AttStatus => Provider != null ? Provider.AttStatus : AdAttStatus.NotApplicable;

        public event Action<bool> OnAdsInitialized;
        public event Action<AdConsentStatus> OnConsentStatusChanged;
        public event Action<AdReward> OnAnyRewardEarned;
        public event Action<AdFormat, string, AdShowResult> OnAdFlowFinished;

        private bool _consentInFlight;
        private bool _initRequested;
        private bool _isShowingFullscreen;
        private bool _audioPausedByAd;
        private bool _prevAudioPaused;
        private bool _timePausedByAd;
        private float _prevTimeScale = 1f;

        private string _activeRewardedPlacement = string.Empty;
        private Action<AdReward> _pendingRewardGrant;
        private Action<AdShowResult> _pendingRewardComplete;
        private int _rewardedRetryAttempt;
        private float _nextRewardedRetryAt = -1f;

        private string _activeInterstitialPlacement = string.Empty;
        private Action<AdShowResult> _pendingInterstitialComplete;
        private int _interstitialRetryAttempt;
        private float _nextInterstitialRetryAt = -1f;

        private string _activeRewardedInterstitialPlacement = string.Empty;
        private Action<AdReward> _pendingRewardedInterstitialGrant;
        private Action<AdShowResult> _pendingRewardedInterstitialComplete;
        private int _rewardedInterstitialRetryAttempt;
        private float _nextRewardedInterstitialRetryAt = -1f;

        private string _activeBannerPlacement = string.Empty;
        private AdBannerPosition _activeBannerPosition = AdBannerPosition.Bottom;
        private bool _bannerAwaited;

        private readonly HashSet<AdFormat> _testAdAsked = new HashSet<AdFormat>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Config = AdMobConfig.LoadFromResources();
            Pacing.Configure(Config);
            AttachProvider(CreateDefaultProvider());
        }

        private void OnDestroy()
        {
            RestoreAudioAndTimeScale();
            DetachProvider();
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Allows EditMode/PlayMode tests or custom bootstrapping to inject a config and provider cleanly.
        /// </summary>
        public void ConfigureForTesting(AdMobConfig config, IAdProvider customProvider)
        {
            Config = config ?? new AdMobConfig();
            Pacing.Configure(Config);
            DetachProvider();
            _consentInFlight = false;
            _initRequested = false;
            _isShowingFullscreen = false;
            _bannerAwaited = false;
            _testAdAsked.Clear();
            _rewardedRetryAttempt = 0;
            _interstitialRetryAttempt = 0;
            _rewardedInterstitialRetryAttempt = 0;
            _nextRewardedRetryAt = -1f;
            _nextInterstitialRetryAt = -1f;
            _nextRewardedInterstitialRetryAt = -1f;
            AttachProvider(customProvider ?? new MockEditorAdProvider());
        }

        private IAdProvider CreateDefaultProvider()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            return new AdMobNativeProvider(gameObject);
#else
            return new MockEditorAdProvider();
#endif
        }

        private void AttachProvider(IAdProvider provider)
        {
            Provider = provider;
            if (Provider == null) return;

            Provider.OnInitialized += HandleProviderInitialized;
            Provider.OnConsentUpdated += HandleConsentUpdated;
            Provider.OnAttUpdated += HandleAttUpdated;

            Provider.OnRewardedLoaded += HandleRewardedLoaded;
            Provider.OnRewardedFailedToLoad += HandleRewardedFailedToLoad;
            Provider.OnRewardedOpened += HandleRewardedOpened;
            Provider.OnRewardedEarned += HandleRewardedEarned;
            Provider.OnRewardedClosed += HandleRewardedClosed;
            Provider.OnRewardedFailedToShow += HandleRewardedFailedToShow;

            Provider.OnInterstitialLoaded += HandleInterstitialLoaded;
            Provider.OnInterstitialFailedToLoad += HandleInterstitialFailedToLoad;
            Provider.OnInterstitialOpened += HandleInterstitialOpened;
            Provider.OnInterstitialClosed += HandleInterstitialClosed;
            Provider.OnInterstitialFailedToShow += HandleInterstitialFailedToShow;

            Provider.OnRewardedInterstitialLoaded += HandleRewardedInterstitialLoaded;
            Provider.OnRewardedInterstitialFailedToLoad += HandleRewardedInterstitialFailedToLoad;
            Provider.OnRewardedInterstitialOpened += HandleRewardedInterstitialOpened;
            Provider.OnRewardedInterstitialEarned += HandleRewardedInterstitialEarned;
            Provider.OnRewardedInterstitialClosed += HandleRewardedInterstitialClosed;
            Provider.OnRewardedInterstitialFailedToShow += HandleRewardedInterstitialFailedToShow;

            Provider.OnBannerLoaded += HandleBannerLoaded;
            Provider.OnBannerFailedToLoad += HandleBannerFailedToLoad;
            Provider.OnBannerClicked += HandleBannerClicked;
        }

        private void DetachProvider()
        {
            if (Provider == null) return;

            Provider.OnInitialized -= HandleProviderInitialized;
            Provider.OnConsentUpdated -= HandleConsentUpdated;
            Provider.OnAttUpdated -= HandleAttUpdated;

            Provider.OnRewardedLoaded -= HandleRewardedLoaded;
            Provider.OnRewardedFailedToLoad -= HandleRewardedFailedToLoad;
            Provider.OnRewardedOpened -= HandleRewardedOpened;
            Provider.OnRewardedEarned -= HandleRewardedEarned;
            Provider.OnRewardedClosed -= HandleRewardedClosed;
            Provider.OnRewardedFailedToShow -= HandleRewardedFailedToShow;

            Provider.OnInterstitialLoaded -= HandleInterstitialLoaded;
            Provider.OnInterstitialFailedToLoad -= HandleInterstitialFailedToLoad;
            Provider.OnInterstitialOpened -= HandleInterstitialOpened;
            Provider.OnInterstitialClosed -= HandleInterstitialClosed;
            Provider.OnInterstitialFailedToShow -= HandleInterstitialFailedToShow;

            Provider.OnRewardedInterstitialLoaded -= HandleRewardedInterstitialLoaded;
            Provider.OnRewardedInterstitialFailedToLoad -= HandleRewardedInterstitialFailedToLoad;
            Provider.OnRewardedInterstitialOpened -= HandleRewardedInterstitialOpened;
            Provider.OnRewardedInterstitialEarned -= HandleRewardedInterstitialEarned;
            Provider.OnRewardedInterstitialClosed -= HandleRewardedInterstitialClosed;
            Provider.OnRewardedInterstitialFailedToShow -= HandleRewardedInterstitialFailedToShow;

            Provider.OnBannerLoaded -= HandleBannerLoaded;
            Provider.OnBannerFailedToLoad -= HandleBannerFailedToLoad;
            Provider.OnBannerClicked -= HandleBannerClicked;

            Provider.Dispose();
            Provider = null;
        }

        // ==================== CONSENT & INITIALIZATION ====================

        /// <summary>
        /// Runs the compliant consent sequence (Google UMP -> iOS ATT -> MobileAds.initialize -> preload).
        /// Safely no-ops while <see cref="IsEnabled"/> is false.
        /// </summary>
        public void RequestConsentAndInitialize(bool forceDebugGeographyEea = false)
        {
            if (!IsEnabled || Provider == null) return;
            if (Provider.IsInitialized || _consentInFlight || _initRequested) return;

            _consentInFlight = true;
            Provider.RequestConsent(Config, forceDebugGeographyEea);
        }

        public void ShowPrivacyOptionsForm(Action<string> onClosed = null)
        {
            if (!IsEnabled || Provider == null)
            {
                onClosed?.Invoke("AdsDisabled");
                return;
            }
            Provider.ShowPrivacyOptionsForm(onClosed);
        }

        public void SetAdsRemoved(bool removed)
        {
            Pacing.SetAdsRemoved(removed);
            if (removed)
            {
                DestroyBanner();
            }
        }

        public void MarkMilestoneReached()
        {
            Pacing.SetMilestoneReached(true);
        }

        // ==================== REWARDED ADS ====================

        public bool IsRewardedReady(string placement = AdPlacements.RewardedDefault)
        {
            if (!IsEnabled || Provider == null || !Provider.IsInitialized || _isShowingFullscreen) return false;
            AdShowResult eval = Pacing.EvaluateRewarded(placement, NowSeconds(), Provider.IsRewardedReady);
            return eval == AdShowResult.Rewarded;
        }

        public void PreloadRewarded(string placement = AdPlacements.RewardedDefault)
        {
            if (!IsEnabled || Provider == null || !Provider.IsInitialized || Provider.IsRewardedReady) return;
            string unitId = Config.ResolveUnitId(AdFormat.Rewarded, placement, Application.platform);
            Provider.LoadRewarded(unitId);
        }

        /// <summary>
        /// Shows an opt-in rewarded ad. <paramref name="onRewarded"/> fires at most once per show ONLY
        /// when the ad network confirms the user earned the reward (never on early close).
        /// </summary>
        public void ShowRewarded(string placement, Action<AdReward> onRewarded, Action<AdShowResult> onCompleted = null)
        {
            string safePlacement = string.IsNullOrEmpty(placement) ? AdPlacements.RewardedDefault : placement;
            if (!IsEnabled || Provider == null)
            {
                FinishRewardedImmediate(safePlacement, AdShowResult.Disabled, onCompleted);
                return;
            }
            if (_isShowingFullscreen)
            {
                FinishRewardedImmediate(safePlacement, AdShowResult.AlreadyShowing, onCompleted);
                return;
            }
            if (!Provider.IsInitialized)
            {
                RequestConsentAndInitialize();
                FinishRewardedImmediate(safePlacement, AdShowResult.NotReady, onCompleted);
                return;
            }

            AdShowResult eval = Pacing.EvaluateRewarded(safePlacement, NowSeconds(), Provider.IsRewardedReady);
            if (eval != AdShowResult.Rewarded)
            {
                if (eval == AdShowResult.NotReady) PreloadRewarded(safePlacement);
                FinishRewardedImmediate(safePlacement, eval, onCompleted);
                return;
            }

            _activeRewardedPlacement = safePlacement;
            _pendingRewardGrant = onRewarded;
            _pendingRewardComplete = onCompleted;
            RewardGate.BeginShow();

            PauseAudioAndTimeScale();
            _isShowingFullscreen = true;

            if (!Provider.ShowRewarded())
            {
                _isShowingFullscreen = false;
                RestoreAudioAndTimeScale();
                Action<AdShowResult> cb = _pendingRewardComplete;
                _pendingRewardGrant = null;
                _pendingRewardComplete = null;
                PreloadRewarded(safePlacement);
                FinishRewardedImmediate(safePlacement, AdShowResult.NotReady, cb);
            }
        }

        // ==================== INTERSTITIAL ADS ====================

        public bool CanShowInterstitial(string placement = AdPlacements.InterstitialDefault)
        {
            if (!IsEnabled || Provider == null || !Provider.IsInitialized || _isShowingFullscreen) return false;
            AdShowResult eval = Pacing.EvaluateInterstitial(NowSeconds(), GetTotalPlaySeconds(), GetUtcDayStamp(), Provider.IsInterstitialReady);
            return eval == AdShowResult.Completed;
        }

        public void PreloadInterstitial(string placement = AdPlacements.InterstitialDefault)
        {
            if (!IsEnabled || Provider == null || !Provider.IsInitialized || Pacing.AdsRemoved || Provider.IsInterstitialReady) return;
            string unitId = Config.ResolveUnitId(AdFormat.Interstitial, placement, Application.platform);
            Provider.LoadInterstitial(unitId);
        }

        public void ShowInterstitial(string placement = AdPlacements.InterstitialDefault, Action<AdShowResult> onCompleted = null)
        {
            string safePlacement = string.IsNullOrEmpty(placement) ? AdPlacements.InterstitialDefault : placement;
            if (!IsEnabled || Provider == null)
            {
                FinishInterstitialImmediate(safePlacement, AdShowResult.Disabled, onCompleted);
                return;
            }
            if (_isShowingFullscreen)
            {
                FinishInterstitialImmediate(safePlacement, AdShowResult.AlreadyShowing, onCompleted);
                return;
            }
            if (!Provider.IsInitialized)
            {
                RequestConsentAndInitialize();
                FinishInterstitialImmediate(safePlacement, AdShowResult.NotReady, onCompleted);
                return;
            }

            AdShowResult eval = Pacing.EvaluateInterstitial(NowSeconds(), GetTotalPlaySeconds(), GetUtcDayStamp(), Provider.IsInterstitialReady);
            if (eval != AdShowResult.Completed)
            {
                if (eval == AdShowResult.NotReady) PreloadInterstitial(safePlacement);
                FinishInterstitialImmediate(safePlacement, eval, onCompleted);
                return;
            }

            _activeInterstitialPlacement = safePlacement;
            _pendingInterstitialComplete = onCompleted;

            PauseAudioAndTimeScale();
            _isShowingFullscreen = true;

            if (!Provider.ShowInterstitial())
            {
                _isShowingFullscreen = false;
                RestoreAudioAndTimeScale();
                Action<AdShowResult> cb = _pendingInterstitialComplete;
                _pendingInterstitialComplete = null;
                PreloadInterstitial(safePlacement);
                FinishInterstitialImmediate(safePlacement, AdShowResult.NotReady, cb);
            }
        }

        // ==================== REWARDED INTERSTITIAL ADS ====================

        public bool IsRewardedInterstitialReady(string placement = AdPlacements.RewardedInterstitialDefault)
        {
            if (!IsEnabled || Provider == null || !Provider.IsInitialized || _isShowingFullscreen) return false;
            AdShowResult eval = Pacing.EvaluateRewarded(placement, NowSeconds(), Provider.IsRewardedInterstitialReady);
            return eval == AdShowResult.Rewarded;
        }

        public void PreloadRewardedInterstitial(string placement = AdPlacements.RewardedInterstitialDefault)
        {
            if (!IsEnabled || Provider == null || !Provider.IsInitialized || Provider.IsRewardedInterstitialReady) return;
            string unitId = Config.ResolveUnitId(AdFormat.RewardedInterstitial, placement, Application.platform);
            Provider.LoadRewardedInterstitial(unitId);
        }

        public void ShowRewardedInterstitial(string placement, Action<AdReward> onRewarded, Action<AdShowResult> onCompleted = null)
        {
            string safePlacement = string.IsNullOrEmpty(placement) ? AdPlacements.RewardedInterstitialDefault : placement;
            if (!IsEnabled || Provider == null)
            {
                FinishRewardedInterstitialImmediate(safePlacement, AdShowResult.Disabled, onCompleted);
                return;
            }
            if (_isShowingFullscreen)
            {
                FinishRewardedInterstitialImmediate(safePlacement, AdShowResult.AlreadyShowing, onCompleted);
                return;
            }
            if (!Provider.IsInitialized)
            {
                RequestConsentAndInitialize();
                FinishRewardedInterstitialImmediate(safePlacement, AdShowResult.NotReady, onCompleted);
                return;
            }

            AdShowResult eval = Pacing.EvaluateRewarded(safePlacement, NowSeconds(), Provider.IsRewardedInterstitialReady);
            if (eval != AdShowResult.Rewarded)
            {
                if (eval == AdShowResult.NotReady) PreloadRewardedInterstitial(safePlacement);
                FinishRewardedInterstitialImmediate(safePlacement, eval, onCompleted);
                return;
            }

            _activeRewardedInterstitialPlacement = safePlacement;
            _pendingRewardedInterstitialGrant = onRewarded;
            _pendingRewardedInterstitialComplete = onCompleted;
            RewardGate.BeginShow();

            PauseAudioAndTimeScale();
            _isShowingFullscreen = true;

            if (!Provider.ShowRewardedInterstitial())
            {
                _isShowingFullscreen = false;
                RestoreAudioAndTimeScale();
                Action<AdShowResult> cb = _pendingRewardedInterstitialComplete;
                _pendingRewardedInterstitialGrant = null;
                _pendingRewardedInterstitialComplete = null;
                PreloadRewardedInterstitial(safePlacement);
                FinishRewardedInterstitialImmediate(safePlacement, AdShowResult.NotReady, cb);
            }
        }

        // ==================== BANNER ADS ====================

        public bool IsBannerVisible => Provider != null && Provider.IsBannerVisible;

        public void ShowBanner(string placement = AdPlacements.BannerDefault, AdBannerPosition position = AdBannerPosition.Bottom)
        {
            if (!IsEnabled || Provider == null || !Pacing.CanShowBanner()) return;
            if (!Provider.IsInitialized)
            {
                RequestConsentAndInitialize();
                return;
            }

            _activeBannerPlacement = string.IsNullOrEmpty(placement) ? AdPlacements.BannerDefault : placement;
            _activeBannerPosition = position;
            string unitId = Config.ResolveUnitId(AdFormat.Banner, _activeBannerPlacement, Application.platform);
            _bannerAwaited = true;
            _testAdAsked.Remove(AdFormat.Banner);
            Provider.ShowBanner(unitId, position);
        }

        public void HideBanner()
        {
            _bannerAwaited = false;
            Provider?.HideBanner();
        }

        public void DestroyBanner()
        {
            _bannerAwaited = false;
            Provider?.DestroyBanner();
        }

        // ==================== UPDATE (EXPONENTIAL RETRY) ====================

        private void Update()
        {
            if (!IsEnabled || Provider == null || !Provider.IsInitialized) return;
            float now = Time.realtimeSinceStartup;

            if (_nextRewardedRetryAt > 0f && now >= _nextRewardedRetryAt)
            {
                _nextRewardedRetryAt = -1f;
                PreloadRewarded(AdPlacements.RewardedDefault);
            }

            if (_nextInterstitialRetryAt > 0f && now >= _nextInterstitialRetryAt && !Pacing.AdsRemoved)
            {
                _nextInterstitialRetryAt = -1f;
                PreloadInterstitial(AdPlacements.InterstitialDefault);
            }

            if (_nextRewardedInterstitialRetryAt > 0f && now >= _nextRewardedInterstitialRetryAt)
            {
                _nextRewardedInterstitialRetryAt = -1f;
                PreloadRewardedInterstitial(AdPlacements.RewardedInterstitialDefault);
            }
        }

        // ==================== PROVIDER CALLBACK HANDLERS ====================

        /// <summary>
        /// A real ad did not load: ask once for Google's test ad of that format, on Android and iOS alike.
        /// When that one does not load either, false is returned and the usual wait follows; the next try starts with the real ad again.
        /// </summary>
        private bool AskForTestAd(AdFormat format)
        {
            if (Config == null || !Config.fallbackToTestAds || Config.useTestIds || Provider == null) return false;
            if (_testAdAsked.Remove(format)) return false;
            _testAdAsked.Add(format);
            string unitId = AdMobConfig.GetTestUnitId(format, Application.platform == RuntimePlatform.IPhonePlayer);
            switch (format)
            {
                case AdFormat.Rewarded: Provider.LoadRewarded(unitId); break;
                case AdFormat.Interstitial: Provider.LoadInterstitial(unitId); break;
                case AdFormat.RewardedInterstitial: Provider.LoadRewardedInterstitial(unitId); break;
                case AdFormat.Banner: Provider.ShowBanner(unitId, _activeBannerPosition); break;
            }
            return true;
        }

        private void HandleConsentUpdated(AdConsentStatus status, bool canRequestAds, bool privacyOptionsRequired)
        {
            _consentInFlight = false;
            OnConsentStatusChanged?.Invoke(status);

            if (!AdInitGate.CanInitializeSdk(IsEnabled, Config.enableConsentUmp, status))
            {
                return;
            }

            // On iOS, request ATT after UMP consent dialog completes (Apple & Google recommended order).
            Provider.RequestIosAttIfNeeded(Config);
        }

        private void HandleAttUpdated(AdAttStatus status)
        {
            if (!IsEnabled || Provider == null || _initRequested || Provider.IsInitialized) return;
            _initRequested = true;
            Provider.InitializeSdk(Config);
        }

        private void HandleProviderInitialized(bool success, string message)
        {
            _initRequested = false;
            OnAdsInitialized?.Invoke(success);
            if (!success)
            {
                Debug.LogWarning($"[OurWorldAds] SDK initialization failed: {message}");
                return;
            }

            // Preload full-screen formats ready for future placement triggers (never auto-shown).
            PreloadRewarded(AdPlacements.RewardedDefault);
            PreloadRewardedInterstitial(AdPlacements.RewardedInterstitialDefault);
            if (!Pacing.AdsRemoved)
            {
                PreloadInterstitial(AdPlacements.InterstitialDefault);
            }
        }

        private void HandleRewardedLoaded()
        {
            _testAdAsked.Remove(AdFormat.Rewarded);
            _rewardedRetryAttempt = 0;
            _nextRewardedRetryAt = -1f;
        }

        private void HandleRewardedFailedToLoad(string error)
        {
            if (AskForTestAd(AdFormat.Rewarded)) return;
            _rewardedRetryAttempt++;
            float delay = AdInitGate.ComputeRetryDelaySeconds(_rewardedRetryAttempt, Config != null ? Config.maxLoadRetryDelaySeconds : 64f);
            _nextRewardedRetryAt = Time.realtimeSinceStartup + delay;
            LogAdAnalytics("ad_load_failed", AdFormat.Rewarded, AdPlacements.RewardedDefault, error);
        }

        private void HandleRewardedOpened()
        {
            LogAdAnalytics("ad_impression", AdFormat.Rewarded, _activeRewardedPlacement, "opened");
        }

        private void HandleRewardedEarned(string rewardType, int amount)
        {
            AdReward reward = new AdReward(rewardType, amount, _activeRewardedPlacement, RewardGate.CurrentShowId);
            bool granted = RewardGate.TryGrantReward(() =>
            {
                Pacing.RecordRewardedShown(_activeRewardedPlacement, NowSeconds());
                Action<AdReward> grantCb = _pendingRewardGrant;
                _pendingRewardGrant = null;
                grantCb?.Invoke(reward);
                OnAnyRewardEarned?.Invoke(reward);
            });

            if (granted)
            {
                LogAdAnalytics("ad_rewarded", AdFormat.Rewarded, _activeRewardedPlacement, rewardType);
                // If OnAdClosed arrived BEFORE OnAdRewarded, complete the flow now as Rewarded.
                if (RewardGate.ClosedThisShow && _pendingRewardComplete != null)
                {
                    Action<AdShowResult> doneCb = _pendingRewardComplete;
                    _pendingRewardComplete = null;
                    doneCb.Invoke(AdShowResult.Rewarded);
                    OnAdFlowFinished?.Invoke(AdFormat.Rewarded, _activeRewardedPlacement, AdShowResult.Rewarded);
                }
            }
        }

        private void HandleRewardedClosed()
        {
            RewardGate.MarkClosed();
            _isShowingFullscreen = false;
            RestoreAudioAndTimeScale();

            AdShowResult result = RewardGate.RewardGrantedThisShow
                ? AdShowResult.Rewarded
                : AdShowResult.DismissedWithoutReward;

            Action<AdShowResult> doneCb = _pendingRewardComplete;
            if (RewardGate.RewardGrantedThisShow)
            {
                _pendingRewardComplete = null;
                _pendingRewardGrant = null;
                doneCb?.Invoke(result);
                OnAdFlowFinished?.Invoke(AdFormat.Rewarded, _activeRewardedPlacement, result);
            }
            else
            {
                // Keep _pendingRewardGrant alive briefly in case a late OnAdRewarded arrives after OnAdClosed,
                // while notifying completion immediately so UI never freezes.
                _pendingRewardComplete = null;
                doneCb?.Invoke(result);
                OnAdFlowFinished?.Invoke(AdFormat.Rewarded, _activeRewardedPlacement, result);
            }

            PreloadRewarded(AdPlacements.RewardedDefault);
        }

        private void HandleRewardedFailedToShow(string error)
        {
            _isShowingFullscreen = false;
            RestoreAudioAndTimeScale();
            _pendingRewardGrant = null;
            Action<AdShowResult> doneCb = _pendingRewardComplete;
            _pendingRewardComplete = null;
            LogAdAnalytics("ad_show_failed", AdFormat.Rewarded, _activeRewardedPlacement, error);
            doneCb?.Invoke(AdShowResult.Failed);
            OnAdFlowFinished?.Invoke(AdFormat.Rewarded, _activeRewardedPlacement, AdShowResult.Failed);
            PreloadRewarded(AdPlacements.RewardedDefault);
        }

        private void HandleInterstitialLoaded()
        {
            _testAdAsked.Remove(AdFormat.Interstitial);
            _interstitialRetryAttempt = 0;
            _nextInterstitialRetryAt = -1f;
        }

        private void HandleInterstitialFailedToLoad(string error)
        {
            if (!Pacing.AdsRemoved && AskForTestAd(AdFormat.Interstitial)) return;
            _interstitialRetryAttempt++;
            float delay = AdInitGate.ComputeRetryDelaySeconds(_interstitialRetryAttempt, Config != null ? Config.maxLoadRetryDelaySeconds : 64f);
            _nextInterstitialRetryAt = Time.realtimeSinceStartup + delay;
            LogAdAnalytics("ad_load_failed", AdFormat.Interstitial, AdPlacements.InterstitialDefault, error);
        }

        private void HandleInterstitialOpened()
        {
            Pacing.RecordInterstitialShown(NowSeconds(), GetUtcDayStamp());
            LogAdAnalytics("ad_impression", AdFormat.Interstitial, _activeInterstitialPlacement, "opened");
        }

        private void HandleInterstitialClosed()
        {
            _isShowingFullscreen = false;
            RestoreAudioAndTimeScale();
            Action<AdShowResult> doneCb = _pendingInterstitialComplete;
            _pendingInterstitialComplete = null;
            doneCb?.Invoke(AdShowResult.Completed);
            OnAdFlowFinished?.Invoke(AdFormat.Interstitial, _activeInterstitialPlacement, AdShowResult.Completed);
            PreloadInterstitial(AdPlacements.InterstitialDefault);
        }

        private void HandleInterstitialFailedToShow(string error)
        {
            _isShowingFullscreen = false;
            RestoreAudioAndTimeScale();
            Action<AdShowResult> doneCb = _pendingInterstitialComplete;
            _pendingInterstitialComplete = null;
            LogAdAnalytics("ad_show_failed", AdFormat.Interstitial, _activeInterstitialPlacement, error);
            doneCb?.Invoke(AdShowResult.Failed);
            OnAdFlowFinished?.Invoke(AdFormat.Interstitial, _activeInterstitialPlacement, AdShowResult.Failed);
            PreloadInterstitial(AdPlacements.InterstitialDefault);
        }

        private void HandleRewardedInterstitialLoaded()
        {
            _testAdAsked.Remove(AdFormat.RewardedInterstitial);
            _rewardedInterstitialRetryAttempt = 0;
            _nextRewardedInterstitialRetryAt = -1f;
        }

        private void HandleRewardedInterstitialFailedToLoad(string error)
        {
            if (AskForTestAd(AdFormat.RewardedInterstitial)) return;
            _rewardedInterstitialRetryAttempt++;
            float delay = AdInitGate.ComputeRetryDelaySeconds(_rewardedInterstitialRetryAttempt, Config != null ? Config.maxLoadRetryDelaySeconds : 64f);
            _nextRewardedInterstitialRetryAt = Time.realtimeSinceStartup + delay;
            LogAdAnalytics("ad_load_failed", AdFormat.RewardedInterstitial, AdPlacements.RewardedInterstitialDefault, error);
        }

        private void HandleRewardedInterstitialOpened()
        {
            LogAdAnalytics("ad_impression", AdFormat.RewardedInterstitial, _activeRewardedInterstitialPlacement, "opened");
        }

        private void HandleRewardedInterstitialEarned(string rewardType, int amount)
        {
            AdReward reward = new AdReward(rewardType, amount, _activeRewardedInterstitialPlacement, RewardGate.CurrentShowId);
            bool granted = RewardGate.TryGrantReward(() =>
            {
                Pacing.RecordRewardedShown(_activeRewardedInterstitialPlacement, NowSeconds());
                Action<AdReward> grantCb = _pendingRewardedInterstitialGrant;
                _pendingRewardedInterstitialGrant = null;
                grantCb?.Invoke(reward);
                OnAnyRewardEarned?.Invoke(reward);
            });

            if (granted)
            {
                LogAdAnalytics("ad_rewarded", AdFormat.RewardedInterstitial, _activeRewardedInterstitialPlacement, rewardType);
                if (RewardGate.ClosedThisShow && _pendingRewardedInterstitialComplete != null)
                {
                    Action<AdShowResult> doneCb = _pendingRewardedInterstitialComplete;
                    _pendingRewardedInterstitialComplete = null;
                    doneCb.Invoke(AdShowResult.Rewarded);
                    OnAdFlowFinished?.Invoke(AdFormat.RewardedInterstitial, _activeRewardedInterstitialPlacement, AdShowResult.Rewarded);
                }
            }
        }

        private void HandleRewardedInterstitialClosed()
        {
            RewardGate.MarkClosed();
            _isShowingFullscreen = false;
            RestoreAudioAndTimeScale();

            AdShowResult result = RewardGate.RewardGrantedThisShow
                ? AdShowResult.Rewarded
                : AdShowResult.DismissedWithoutReward;

            Action<AdShowResult> doneCb = _pendingRewardedInterstitialComplete;
            _pendingRewardedInterstitialComplete = null;
            if (RewardGate.RewardGrantedThisShow)
            {
                _pendingRewardedInterstitialGrant = null;
            }
            doneCb?.Invoke(result);
            OnAdFlowFinished?.Invoke(AdFormat.RewardedInterstitial, _activeRewardedInterstitialPlacement, result);
            PreloadRewardedInterstitial(AdPlacements.RewardedInterstitialDefault);
        }

        private void HandleRewardedInterstitialFailedToShow(string error)
        {
            _isShowingFullscreen = false;
            RestoreAudioAndTimeScale();
            _pendingRewardedInterstitialGrant = null;
            Action<AdShowResult> doneCb = _pendingRewardedInterstitialComplete;
            _pendingRewardedInterstitialComplete = null;
            LogAdAnalytics("ad_show_failed", AdFormat.RewardedInterstitial, _activeRewardedInterstitialPlacement, error);
            doneCb?.Invoke(AdShowResult.Failed);
            OnAdFlowFinished?.Invoke(AdFormat.RewardedInterstitial, _activeRewardedInterstitialPlacement, AdShowResult.Failed);
            PreloadRewardedInterstitial(AdPlacements.RewardedInterstitialDefault);
        }

        private void HandleBannerLoaded()
        {
            _bannerAwaited = false;     // a later failed refresh leaves the shown ad where it is
            LogAdAnalytics("ad_impression", AdFormat.Banner, _activeBannerPlacement, _activeBannerPosition.ToString());
        }

        private void HandleBannerFailedToLoad(string error)
        {
            if (_bannerAwaited && Pacing.CanShowBanner() && AskForTestAd(AdFormat.Banner)) return;
            LogAdAnalytics("ad_load_failed", AdFormat.Banner, _activeBannerPlacement, error);
        }

        private void HandleBannerClicked()
        {
            LogAdAnalytics("ad_click", AdFormat.Banner, _activeBannerPlacement, _activeBannerPosition.ToString());
        }

        // ==================== AUDIO / TIMESCALE / HELPERS ====================

        private void PauseAudioAndTimeScale()
        {
            if (!_audioPausedByAd)
            {
                _prevAudioPaused = AudioListener.pause;
                AudioListener.pause = true;
                _audioPausedByAd = true;
            }
            if (!_timePausedByAd)
            {
                _prevTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                _timePausedByAd = true;
            }
        }

        private void RestoreAudioAndTimeScale()
        {
            if (_audioPausedByAd)
            {
                AudioListener.pause = _prevAudioPaused;
                _audioPausedByAd = false;
            }
            if (_timePausedByAd)
            {
                Time.timeScale = _prevTimeScale;
                _timePausedByAd = false;
            }
        }

        private void FinishRewardedImmediate(string placement, AdShowResult result, Action<AdShowResult> cb)
        {
            cb?.Invoke(result);
            OnAdFlowFinished?.Invoke(AdFormat.Rewarded, placement, result);
        }

        private void FinishInterstitialImmediate(string placement, AdShowResult result, Action<AdShowResult> cb)
        {
            cb?.Invoke(result);
            OnAdFlowFinished?.Invoke(AdFormat.Interstitial, placement, result);
        }

        private void FinishRewardedInterstitialImmediate(string placement, AdShowResult result, Action<AdShowResult> cb)
        {
            cb?.Invoke(result);
            OnAdFlowFinished?.Invoke(AdFormat.RewardedInterstitial, placement, result);
        }

        private static double NowSeconds() => Time.realtimeSinceStartupAsDouble;

        private static double GetTotalPlaySeconds()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null ? d.totalPlayTimeSeconds : Time.realtimeSinceStartupAsDouble;
        }

        private static int GetUtcDayStamp()
        {
            DateTime utc = DateTime.UtcNow;
            return utc.Year * 1000 + utc.DayOfYear;
        }

        private static void LogAdAnalytics(string eventName, AdFormat format, string placement, string detail)
        {
            if (!Application.isPlaying) return;
            AnalyticsService.LogEvent(
                eventName,
                ("ad_format", format.ToString().ToLowerInvariant()),
                ("placement", string.IsNullOrEmpty(placement) ? "default" : placement),
                ("detail", detail ?? string.Empty));
        }
    }
}
