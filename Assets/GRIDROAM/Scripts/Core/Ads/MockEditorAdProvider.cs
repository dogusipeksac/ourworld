using System;

namespace OurWorld.Core.Ads
{
    /// <summary>
    /// Deterministic in-memory provider used in the Unity Editor, Standalone builds, and EditMode/PlayMode tests.
    /// Simulates consent, ATT, rewarded/interstitial/banner lifecycles without requiring mobile native libraries.
    /// </summary>
    public sealed class MockEditorAdProvider : IAdProvider
    {
        public string ProviderName => "MockEditorAdMob";
        public bool IsInitialized { get; private set; }
        public bool IsRewardedReady { get; private set; }
        public bool IsInterstitialReady { get; private set; }
        public bool IsRewardedInterstitialReady { get; private set; }
        public bool IsBannerVisible { get; private set; }
        public bool CanRequestAds { get; private set; } = true;
        public bool IsPrivacyOptionsRequired { get; set; }
        public AdConsentStatus ConsentStatus { get; private set; } = AdConsentStatus.Unknown;
        public AdAttStatus AttStatus { get; private set; } = AdAttStatus.NotApplicable;

        // Test knobs
        public bool SimulateRewardedFill { get; set; } = true;
        public bool SimulateInterstitialFill { get; set; } = true;
        public bool SimulateRewardedInterstitialFill { get; set; } = true;
        public bool SimulateBannerFill { get; set; } = true;
        public bool SimulateRewardEarned { get; set; } = true;
        public bool SimulateReversedRewardOrder { get; set; }
        public bool SimulateShowFailure { get; set; }
        public string LastLoadedRewardedUnitId { get; private set; } = string.Empty;
        public string LastLoadedInterstitialUnitId { get; private set; } = string.Empty;
        public string LastLoadedRewardedInterstitialUnitId { get; private set; } = string.Empty;
        public string LastBannerUnitId { get; private set; } = string.Empty;
        public AdBannerPosition LastBannerPosition { get; private set; } = AdBannerPosition.Bottom;

        public event Action<bool, string> OnInitialized;
        public event Action<AdConsentStatus, bool, bool> OnConsentUpdated;
        public event Action<AdAttStatus> OnAttUpdated;

        public event Action OnRewardedLoaded;
        public event Action<string> OnRewardedFailedToLoad;
        public event Action OnRewardedOpened;
        public event Action<string, int> OnRewardedEarned;
        public event Action OnRewardedClosed;
        public event Action<string> OnRewardedFailedToShow;

        public event Action OnInterstitialLoaded;
        public event Action<string> OnInterstitialFailedToLoad;
        public event Action OnInterstitialOpened;
        public event Action OnInterstitialClosed;
        public event Action<string> OnInterstitialFailedToShow;

        public event Action OnRewardedInterstitialLoaded;
        public event Action<string> OnRewardedInterstitialFailedToLoad;
        public event Action OnRewardedInterstitialOpened;
        public event Action<string, int> OnRewardedInterstitialEarned;
        public event Action OnRewardedInterstitialClosed;
        public event Action<string> OnRewardedInterstitialFailedToShow;

        public event Action OnBannerLoaded;
        public event Action<string> OnBannerFailedToLoad;
        public event Action OnBannerClicked;

        public void RequestConsent(AdMobConfig config, bool forceDebugGeographyEea = false)
        {
            ConsentStatus = (config != null && config.enableConsentUmp)
                ? AdConsentStatus.Obtained
                : AdConsentStatus.NotRequired;
            CanRequestAds = true;
            IsPrivacyOptionsRequired = forceDebugGeographyEea;
            OnConsentUpdated?.Invoke(ConsentStatus, CanRequestAds, IsPrivacyOptionsRequired);
        }

        public void ShowPrivacyOptionsForm(Action<string> onClosed = null)
        {
            onClosed?.Invoke(string.Empty);
        }

        public void RequestIosAttIfNeeded(AdMobConfig config)
        {
            AttStatus = AdAttStatus.NotApplicable;
            OnAttUpdated?.Invoke(AttStatus);
        }

        public void InitializeSdk(AdMobConfig config)
        {
            IsInitialized = true;
            OnInitialized?.Invoke(true, "MockEditorInitialized");
        }

        public void LoadRewarded(string adUnitId)
        {
            LastLoadedRewardedUnitId = adUnitId ?? string.Empty;
            if (SimulateRewardedFill)
            {
                IsRewardedReady = true;
                OnRewardedLoaded?.Invoke();
            }
            else
            {
                IsRewardedReady = false;
                OnRewardedFailedToLoad?.Invoke("MockNoFill");
            }
        }

        public bool ShowRewarded()
        {
            if (!IsRewardedReady) return false;
            IsRewardedReady = false;

            if (SimulateShowFailure)
            {
                OnRewardedFailedToShow?.Invoke("MockShowFailure");
                return true;
            }

            OnRewardedOpened?.Invoke();
            if (SimulateReversedRewardOrder)
            {
                OnRewardedClosed?.Invoke();
                if (SimulateRewardEarned) OnRewardedEarned?.Invoke("coins", 1);
            }
            else
            {
                if (SimulateRewardEarned) OnRewardedEarned?.Invoke("coins", 1);
                OnRewardedClosed?.Invoke();
            }
            return true;
        }

        public void LoadInterstitial(string adUnitId)
        {
            LastLoadedInterstitialUnitId = adUnitId ?? string.Empty;
            if (SimulateInterstitialFill)
            {
                IsInterstitialReady = true;
                OnInterstitialLoaded?.Invoke();
            }
            else
            {
                IsInterstitialReady = false;
                OnInterstitialFailedToLoad?.Invoke("MockNoFill");
            }
        }

        public bool ShowInterstitial()
        {
            if (!IsInterstitialReady) return false;
            IsInterstitialReady = false;

            if (SimulateShowFailure)
            {
                OnInterstitialFailedToShow?.Invoke("MockShowFailure");
                return true;
            }

            OnInterstitialOpened?.Invoke();
            OnInterstitialClosed?.Invoke();
            return true;
        }

        public void LoadRewardedInterstitial(string adUnitId)
        {
            LastLoadedRewardedInterstitialUnitId = adUnitId ?? string.Empty;
            if (SimulateRewardedInterstitialFill)
            {
                IsRewardedInterstitialReady = true;
                OnRewardedInterstitialLoaded?.Invoke();
            }
            else
            {
                IsRewardedInterstitialReady = false;
                OnRewardedInterstitialFailedToLoad?.Invoke("MockNoFill");
            }
        }

        public bool ShowRewardedInterstitial()
        {
            if (!IsRewardedInterstitialReady) return false;
            IsRewardedInterstitialReady = false;

            if (SimulateShowFailure)
            {
                OnRewardedInterstitialFailedToShow?.Invoke("MockShowFailure");
                return true;
            }

            OnRewardedInterstitialOpened?.Invoke();
            if (SimulateReversedRewardOrder)
            {
                OnRewardedInterstitialClosed?.Invoke();
                if (SimulateRewardEarned) OnRewardedInterstitialEarned?.Invoke("coins", 1);
            }
            else
            {
                if (SimulateRewardEarned) OnRewardedInterstitialEarned?.Invoke("coins", 1);
                OnRewardedInterstitialClosed?.Invoke();
            }
            return true;
        }

        public void ShowBanner(string adUnitId, AdBannerPosition position)
        {
            LastBannerUnitId = adUnitId ?? string.Empty;
            LastBannerPosition = position;
            if (SimulateBannerFill)
            {
                IsBannerVisible = true;
                OnBannerLoaded?.Invoke();
            }
            else
            {
                IsBannerVisible = false;
                OnBannerFailedToLoad?.Invoke("MockBannerNoFill");
            }
        }

        public void HideBanner()
        {
            IsBannerVisible = false;
        }

        public void DestroyBanner()
        {
            IsBannerVisible = false;
        }

        public void SimulateBannerClick() => OnBannerClicked?.Invoke();

        public void Dispose()
        {
            IsBannerVisible = false;
            IsRewardedReady = false;
            IsInterstitialReady = false;
            IsRewardedInterstitialReady = false;
        }
    }
}
