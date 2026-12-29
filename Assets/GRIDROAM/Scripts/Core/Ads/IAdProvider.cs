using System;

namespace OurWorld.Core.Ads
{
    /// <summary>
    /// Platform-agnostic ad network provider contract implemented by <see cref="AdMobNativeProvider"/>
    /// on Android/iOS and <see cref="MockEditorAdProvider"/> in the Unity Editor or headless tests.
    /// </summary>
    public interface IAdProvider
    {
        string ProviderName { get; }
        bool IsInitialized { get; }
        bool IsRewardedReady { get; }
        bool IsInterstitialReady { get; }
        bool IsRewardedInterstitialReady { get; }
        bool IsBannerVisible { get; }
        bool CanRequestAds { get; }
        bool IsPrivacyOptionsRequired { get; }
        AdConsentStatus ConsentStatus { get; }
        AdAttStatus AttStatus { get; }

        event Action<bool, string> OnInitialized;
        event Action<AdConsentStatus, bool, bool> OnConsentUpdated; // status, canRequestAds, privacyOptionsRequired
        event Action<AdAttStatus> OnAttUpdated;

        event Action OnRewardedLoaded;
        event Action<string> OnRewardedFailedToLoad;
        event Action OnRewardedOpened;
        event Action<string, int> OnRewardedEarned;
        event Action OnRewardedClosed;
        event Action<string> OnRewardedFailedToShow;

        event Action OnInterstitialLoaded;
        event Action<string> OnInterstitialFailedToLoad;
        event Action OnInterstitialOpened;
        event Action OnInterstitialClosed;
        event Action<string> OnInterstitialFailedToShow;

        event Action OnRewardedInterstitialLoaded;
        event Action<string> OnRewardedInterstitialFailedToLoad;
        event Action OnRewardedInterstitialOpened;
        event Action<string, int> OnRewardedInterstitialEarned;
        event Action OnRewardedInterstitialClosed;
        event Action<string> OnRewardedInterstitialFailedToShow;

        event Action OnBannerLoaded;
        event Action<string> OnBannerFailedToLoad;
        event Action OnBannerClicked;

        void RequestConsent(AdMobConfig config, bool forceDebugGeographyEea = false);
        void ShowPrivacyOptionsForm(Action<string> onClosed = null);
        void RequestIosAttIfNeeded(AdMobConfig config);
        void InitializeSdk(AdMobConfig config);

        void LoadRewarded(string adUnitId);
        bool ShowRewarded();

        void LoadInterstitial(string adUnitId);
        bool ShowInterstitial();

        void LoadRewardedInterstitial(string adUnitId);
        bool ShowRewardedInterstitial();

        void ShowBanner(string adUnitId, AdBannerPosition position);
        void HideBanner();
        void DestroyBanner();

        void Dispose();
    }
}
