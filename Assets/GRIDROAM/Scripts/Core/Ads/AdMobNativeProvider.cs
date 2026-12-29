using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace OurWorld.Core.Ads
{
    /// <summary>
    /// Native Google AdMob + Google UMP + iOS ATT provider:
    /// - Android: calls com.dogusipeksac.ourworld.ads.OurWorldAdMobBridge (injected by OurWorldAndroidPostprocess when enabled).
    /// - iOS: calls Assets/Plugins/iOS/OurWorldAdMob.mm (linked against GoogleMobileAds SPM when enabled).
    /// All asynchronous native SDK callbacks arrive via <see cref="UnitySendMessage"/> on Unity's main thread.
    /// </summary>
    public sealed class AdMobNativeProvider : IAdProvider
    {
        public const string CallbackObjectName = "OurWorld_AdsCallbackBridge";

        public string ProviderName => "GoogleAdMobNative";
        public bool IsInitialized { get; private set; }
        public bool IsRewardedReady { get; private set; }
        public bool IsInterstitialReady { get; private set; }
        public bool IsRewardedInterstitialReady { get; private set; }
        public bool IsBannerVisible { get; private set; }
        public bool CanRequestAds { get; private set; }
        public bool IsPrivacyOptionsRequired { get; private set; }
        public AdConsentStatus ConsentStatus { get; private set; } = AdConsentStatus.Unknown;
        public AdAttStatus AttStatus { get; private set; } = AdAttStatus.NotApplicable;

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

        private readonly CallbackReceiver _receiver;
        private Action<string> _pendingPrivacyFormCallback;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void OurWorld_AdMobSetCallbackObject(string gameObjectName);
        [DllImport("__Internal")] private static extern void OurWorld_AdMobRequestConsent(bool tagUnderAge, bool debugEea, string testDevicesCsv);
        [DllImport("__Internal")] private static extern void OurWorld_AdMobShowPrivacyOptionsForm();
        [DllImport("__Internal")] private static extern void OurWorld_AdMobRequestAtt();
        [DllImport("__Internal")] private static extern void OurWorld_AdMobInitialize(string maxRating, bool tagChildDirected, bool tagUnderAge, string testDevicesCsv);
        [DllImport("__Internal")] private static extern void OurWorld_AdMobLoadRewarded(string adUnitId);
        [DllImport("__Internal")] private static extern bool OurWorld_AdMobShowRewarded();
        [DllImport("__Internal")] private static extern void OurWorld_AdMobLoadInterstitial(string adUnitId);
        [DllImport("__Internal")] private static extern bool OurWorld_AdMobShowInterstitial();
        [DllImport("__Internal")] private static extern void OurWorld_AdMobLoadRewardedInterstitial(string adUnitId);
        [DllImport("__Internal")] private static extern bool OurWorld_AdMobShowRewardedInterstitial();
        [DllImport("__Internal")] private static extern void OurWorld_AdMobShowBanner(string adUnitId, int position);
        [DllImport("__Internal")] private static extern void OurWorld_AdMobHideBanner();
        [DllImport("__Internal")] private static extern void OurWorld_AdMobDestroyBanner();
#elif UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaClass _bridgeClass;
#endif

        public AdMobNativeProvider(GameObject hostObject)
        {
            if (hostObject == null) throw new ArgumentNullException(nameof(hostObject));
            GameObject bridgeGo = new GameObject(CallbackObjectName);
            bridgeGo.transform.SetParent(hostObject.transform, false);
            _receiver = bridgeGo.AddComponent<CallbackReceiver>();
            _receiver.Bind(this);

            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobSetCallbackObject(CallbackObjectName);
#elif UNITY_ANDROID && !UNITY_EDITOR
                _bridgeClass = new AndroidJavaClass("com.dogusipeksac.ourworld.ads.OurWorldAdMobBridge");
                _bridgeClass.CallStatic("setCallbackObject", CallbackObjectName);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] Native AdMob bridge unavailable: {ex.Message}");
            }
        }

        public void RequestConsent(AdMobConfig config, bool forceDebugGeographyEea = false)
        {
            if (config == null || !config.enableConsentUmp)
            {
                ConsentStatus = AdConsentStatus.NotRequired;
                CanRequestAds = true;
                IsPrivacyOptionsRequired = false;
                OnConsentUpdated?.Invoke(ConsentStatus, CanRequestAds, IsPrivacyOptionsRequired);
                return;
            }

            string testCsv = config.testDeviceIds != null && config.testDeviceIds.Length > 0
                ? string.Join(",", config.testDeviceIds)
                : string.Empty;

            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobRequestConsent(config.tagForUnderAgeOfConsent, forceDebugGeographyEea, testCsv);
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass != null)
                {
                    _bridgeClass.CallStatic("requestConsent", config.tagForUnderAgeOfConsent, forceDebugGeographyEea, testCsv);
                }
                else
                {
                    FallbackConsentUnavailable();
                }
#else
                FallbackConsentUnavailable();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] RequestConsent failed: {ex.Message}");
                FallbackConsentUnavailable();
            }
        }

        public void ShowPrivacyOptionsForm(Action<string> onClosed = null)
        {
            _pendingPrivacyFormCallback = onClosed;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobShowPrivacyOptionsForm();
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass != null)
                {
                    _bridgeClass.CallStatic("showPrivacyOptionsForm");
                }
                else
                {
                    FlushPrivacyFormCallback("NativeBridgeUnavailable");
                }
#else
                FlushPrivacyFormCallback("UnsupportedPlatform");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] ShowPrivacyOptionsForm failed: {ex.Message}");
                FlushPrivacyFormCallback(ex.Message);
            }
        }

        public void RequestIosAttIfNeeded(AdMobConfig config)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (config != null && config.requestIosAtt)
            {
                try
                {
                    OurWorld_AdMobRequestAtt();
                    return;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[OurWorldAds] RequestIosAtt failed: {ex.Message}");
                }
            }
#endif
            AttStatus = AdAttStatus.NotApplicable;
            OnAttUpdated?.Invoke(AttStatus);
        }

        public void InitializeSdk(AdMobConfig config)
        {
            string maxRating = config != null && !string.IsNullOrWhiteSpace(config.maxAdContentRating)
                ? config.maxAdContentRating.Trim().ToUpperInvariant()
                : "PG";
            bool childDirected = config != null && config.tagForChildDirectedTreatment;
            bool underAge = config != null && config.tagForUnderAgeOfConsent;
            string testCsv = config?.testDeviceIds != null && config.testDeviceIds.Length > 0
                ? string.Join(",", config.testDeviceIds)
                : string.Empty;

            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobInitialize(maxRating, childDirected, underAge, testCsv);
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass != null)
                {
                    _bridgeClass.CallStatic("initialize", maxRating, childDirected, underAge, testCsv);
                }
                else
                {
                    OnInitialized?.Invoke(false, "NativeBridgeUnavailable");
                }
#else
                OnInitialized?.Invoke(false, "UnsupportedPlatform");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] InitializeSdk failed: {ex.Message}");
                OnInitialized?.Invoke(false, ex.Message);
            }
        }

        public void LoadRewarded(string adUnitId)
        {
            if (string.IsNullOrWhiteSpace(adUnitId))
            {
                OnRewardedFailedToLoad?.Invoke("EmptyAdUnitId");
                return;
            }
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobLoadRewarded(adUnitId);
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass != null) _bridgeClass.CallStatic("loadRewarded", adUnitId);
                else OnRewardedFailedToLoad?.Invoke("NativeBridgeUnavailable");
#else
                OnRewardedFailedToLoad?.Invoke("UnsupportedPlatform");
#endif
            }
            catch (Exception ex)
            {
                OnRewardedFailedToLoad?.Invoke(ex.Message);
            }
        }

        public bool ShowRewarded()
        {
            if (!IsRewardedReady) return false;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                bool started = OurWorld_AdMobShowRewarded();
                if (started) IsRewardedReady = false;
                return started;
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass == null) return false;
                bool started = _bridgeClass.CallStatic<bool>("showRewarded");
                if (started) IsRewardedReady = false;
                return started;
#else
                return false;
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] ShowRewarded failed: {ex.Message}");
                IsRewardedReady = false;
                OnRewardedFailedToShow?.Invoke(ex.Message);
                return false;
            }
        }

        public void LoadInterstitial(string adUnitId)
        {
            if (string.IsNullOrWhiteSpace(adUnitId))
            {
                OnInterstitialFailedToLoad?.Invoke("EmptyAdUnitId");
                return;
            }
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobLoadInterstitial(adUnitId);
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass != null) _bridgeClass.CallStatic("loadInterstitial", adUnitId);
                else OnInterstitialFailedToLoad?.Invoke("NativeBridgeUnavailable");
#else
                OnInterstitialFailedToLoad?.Invoke("UnsupportedPlatform");
#endif
            }
            catch (Exception ex)
            {
                OnInterstitialFailedToLoad?.Invoke(ex.Message);
            }
        }

        public bool ShowInterstitial()
        {
            if (!IsInterstitialReady) return false;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                bool started = OurWorld_AdMobShowInterstitial();
                if (started) IsInterstitialReady = false;
                return started;
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass == null) return false;
                bool started = _bridgeClass.CallStatic<bool>("showInterstitial");
                if (started) IsInterstitialReady = false;
                return started;
#else
                return false;
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] ShowInterstitial failed: {ex.Message}");
                IsInterstitialReady = false;
                OnInterstitialFailedToShow?.Invoke(ex.Message);
                return false;
            }
        }

        public void LoadRewardedInterstitial(string adUnitId)
        {
            if (string.IsNullOrWhiteSpace(adUnitId))
            {
                OnRewardedInterstitialFailedToLoad?.Invoke("EmptyAdUnitId");
                return;
            }
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobLoadRewardedInterstitial(adUnitId);
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass != null) _bridgeClass.CallStatic("loadRewardedInterstitial", adUnitId);
                else OnRewardedInterstitialFailedToLoad?.Invoke("NativeBridgeUnavailable");
#else
                OnRewardedInterstitialFailedToLoad?.Invoke("UnsupportedPlatform");
#endif
            }
            catch (Exception ex)
            {
                OnRewardedInterstitialFailedToLoad?.Invoke(ex.Message);
            }
        }

        public bool ShowRewardedInterstitial()
        {
            if (!IsRewardedInterstitialReady) return false;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                bool started = OurWorld_AdMobShowRewardedInterstitial();
                if (started) IsRewardedInterstitialReady = false;
                return started;
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass == null) return false;
                bool started = _bridgeClass.CallStatic<bool>("showRewardedInterstitial");
                if (started) IsRewardedInterstitialReady = false;
                return started;
#else
                return false;
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] ShowRewardedInterstitial failed: {ex.Message}");
                IsRewardedInterstitialReady = false;
                OnRewardedInterstitialFailedToShow?.Invoke(ex.Message);
                return false;
            }
        }

        public void ShowBanner(string adUnitId, AdBannerPosition position)
        {
            if (string.IsNullOrWhiteSpace(adUnitId))
            {
                OnBannerFailedToLoad?.Invoke("EmptyAdUnitId");
                return;
            }
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobShowBanner(adUnitId, (int)position);
#elif UNITY_ANDROID && !UNITY_EDITOR
                if (_bridgeClass != null) _bridgeClass.CallStatic("showBanner", adUnitId, (int)position);
                else OnBannerFailedToLoad?.Invoke("NativeBridgeUnavailable");
#else
                OnBannerFailedToLoad?.Invoke("UnsupportedPlatform");
#endif
            }
            catch (Exception ex)
            {
                OnBannerFailedToLoad?.Invoke(ex.Message);
            }
        }

        public void HideBanner()
        {
            IsBannerVisible = false;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobHideBanner();
#elif UNITY_ANDROID && !UNITY_EDITOR
                _bridgeClass?.CallStatic("hideBanner");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] HideBanner failed: {ex.Message}");
            }
        }

        public void DestroyBanner()
        {
            IsBannerVisible = false;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AdMobDestroyBanner();
#elif UNITY_ANDROID && !UNITY_EDITOR
                _bridgeClass?.CallStatic("destroyBanner");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] DestroyBanner failed: {ex.Message}");
            }
        }

        public void Dispose()
        {
            DestroyBanner();
#if UNITY_ANDROID && !UNITY_EDITOR
            _bridgeClass?.Dispose();
            _bridgeClass = null;
#endif
            if (_receiver != null)
            {
                UnityEngine.Object.Destroy(_receiver.gameObject);
            }
        }

        private void FallbackConsentUnavailable()
        {
            ConsentStatus = AdConsentStatus.NotRequired;
            CanRequestAds = false;
            IsPrivacyOptionsRequired = false;
            OnConsentUpdated?.Invoke(ConsentStatus, CanRequestAds, IsPrivacyOptionsRequired);
        }

        private void FlushPrivacyFormCallback(string error)
        {
            Action<string> cb = _pendingPrivacyFormCallback;
            _pendingPrivacyFormCallback = null;
            cb?.Invoke(error ?? string.Empty);
        }

        // --- Native callback dispatch helpers (always called on Unity main thread via UnitySendMessage) ---

        private void HandleNativeConsent(string payload)
        {
            // Format: "<statusInt>|<canRequest01>|<privacyOptions01>"
            string[] parts = (payload ?? string.Empty).Split('|');
            int st = parts.Length > 0 && int.TryParse(parts[0], out int s) ? s : 0;
            bool canReq = parts.Length > 1 && parts[1] == "1";
            bool privReq = parts.Length > 2 && parts[2] == "1";

            ConsentStatus = Enum.IsDefined(typeof(AdConsentStatus), st) ? (AdConsentStatus)st : AdConsentStatus.Unknown;
            CanRequestAds = canReq;
            IsPrivacyOptionsRequired = privReq;
            OnConsentUpdated?.Invoke(ConsentStatus, CanRequestAds, IsPrivacyOptionsRequired);
        }

        private void HandleNativePrivacyFormClosed(string error)
        {
            FlushPrivacyFormCallback(error);
        }

        private void HandleNativeAtt(string payload)
        {
            int st = int.TryParse(payload, out int parsed) ? parsed : (int)AdAttStatus.NotApplicable;
            AttStatus = Enum.IsDefined(typeof(AdAttStatus), st) ? (AdAttStatus)st : AdAttStatus.NotApplicable;
            OnAttUpdated?.Invoke(AttStatus);
        }

        private void HandleNativeInit(string payload)
        {
            // Format: "1|message" or "0|error"
            string[] parts = (payload ?? string.Empty).Split(new[] { '|' }, 2);
            bool ok = parts.Length > 0 && parts[0] == "1";
            string msg = parts.Length > 1 ? parts[1] : string.Empty;
            IsInitialized = ok;
            OnInitialized?.Invoke(ok, msg);
        }

        private void HandleNativeRewardedLoaded()
        {
            IsRewardedReady = true;
            OnRewardedLoaded?.Invoke();
        }

        private void HandleNativeRewardedFailedToLoad(string err)
        {
            IsRewardedReady = false;
            OnRewardedFailedToLoad?.Invoke(err ?? string.Empty);
        }

        private void HandleNativeRewardedOpened() => OnRewardedOpened?.Invoke();

        private void HandleNativeRewardedEarned(string payload)
        {
            // Format: "<type>|<amount>"
            string[] parts = (payload ?? string.Empty).Split('|');
            string type = parts.Length > 0 ? parts[0] : "reward";
            int amount = parts.Length > 1 && int.TryParse(parts[1], out int a) ? a : 1;
            OnRewardedEarned?.Invoke(type, amount);
        }

        private void HandleNativeRewardedClosed()
        {
            IsRewardedReady = false;
            OnRewardedClosed?.Invoke();
        }

        private void HandleNativeRewardedFailedToShow(string err)
        {
            IsRewardedReady = false;
            OnRewardedFailedToShow?.Invoke(err ?? string.Empty);
        }

        private void HandleNativeInterstitialLoaded()
        {
            IsInterstitialReady = true;
            OnInterstitialLoaded?.Invoke();
        }

        private void HandleNativeInterstitialFailedToLoad(string err)
        {
            IsInterstitialReady = false;
            OnInterstitialFailedToLoad?.Invoke(err ?? string.Empty);
        }

        private void HandleNativeInterstitialOpened() => OnInterstitialOpened?.Invoke();

        private void HandleNativeInterstitialClosed()
        {
            IsInterstitialReady = false;
            OnInterstitialClosed?.Invoke();
        }

        private void HandleNativeInterstitialFailedToShow(string err)
        {
            IsInterstitialReady = false;
            OnInterstitialFailedToShow?.Invoke(err ?? string.Empty);
        }

        private void HandleNativeRewardedInterstitialLoaded()
        {
            IsRewardedInterstitialReady = true;
            OnRewardedInterstitialLoaded?.Invoke();
        }

        private void HandleNativeRewardedInterstitialFailedToLoad(string err)
        {
            IsRewardedInterstitialReady = false;
            OnRewardedInterstitialFailedToLoad?.Invoke(err ?? string.Empty);
        }

        private void HandleNativeRewardedInterstitialOpened() => OnRewardedInterstitialOpened?.Invoke();

        private void HandleNativeRewardedInterstitialEarned(string payload)
        {
            string[] parts = (payload ?? string.Empty).Split('|');
            string type = parts.Length > 0 ? parts[0] : "reward";
            int amount = parts.Length > 1 && int.TryParse(parts[1], out int a) ? a : 1;
            OnRewardedInterstitialEarned?.Invoke(type, amount);
        }

        private void HandleNativeRewardedInterstitialClosed()
        {
            IsRewardedInterstitialReady = false;
            OnRewardedInterstitialClosed?.Invoke();
        }

        private void HandleNativeRewardedInterstitialFailedToShow(string err)
        {
            IsRewardedInterstitialReady = false;
            OnRewardedInterstitialFailedToShow?.Invoke(err ?? string.Empty);
        }

        private void HandleNativeBannerLoaded()
        {
            IsBannerVisible = true;
            OnBannerLoaded?.Invoke();
        }

        private void HandleNativeBannerFailedToLoad(string err)
        {
            IsBannerVisible = false;
            OnBannerFailedToLoad?.Invoke(err ?? string.Empty);
        }

        private void HandleNativeBannerClicked() => OnBannerClicked?.Invoke();

        /// <summary>
        /// Dedicated MonoBehaviour target for Android/iOS UnitySendMessage callbacks.
        /// Method names match those invoked in OurWorldAdMobBridge.java and OurWorldAdMob.mm.
        /// </summary>
        private sealed class CallbackReceiver : MonoBehaviour
        {
            private AdMobNativeProvider _owner;
            public void Bind(AdMobNativeProvider owner) => _owner = owner;

            public void OnNativeConsent(string payload) => _owner?.HandleNativeConsent(payload);
            public void OnNativePrivacyFormClosed(string error) => _owner?.HandleNativePrivacyFormClosed(error);
            public void OnNativeAtt(string payload) => _owner?.HandleNativeAtt(payload);
            public void OnNativeInitialized(string payload) => _owner?.HandleNativeInit(payload);

            public void OnNativeRewardedLoaded(string _) => _owner?.HandleNativeRewardedLoaded();
            public void OnNativeRewardedFailedToLoad(string err) => _owner?.HandleNativeRewardedFailedToLoad(err);
            public void OnNativeRewardedOpened(string _) => _owner?.HandleNativeRewardedOpened();
            public void OnNativeRewardedEarned(string payload) => _owner?.HandleNativeRewardedEarned(payload);
            public void OnNativeRewardedClosed(string _) => _owner?.HandleNativeRewardedClosed();
            public void OnNativeRewardedFailedToShow(string err) => _owner?.HandleNativeRewardedFailedToShow(err);

            public void OnNativeInterstitialLoaded(string _) => _owner?.HandleNativeInterstitialLoaded();
            public void OnNativeInterstitialFailedToLoad(string err) => _owner?.HandleNativeInterstitialFailedToLoad(err);
            public void OnNativeInterstitialOpened(string _) => _owner?.HandleNativeInterstitialOpened();
            public void OnNativeInterstitialClosed(string _) => _owner?.HandleNativeInterstitialClosed();
            public void OnNativeInterstitialFailedToShow(string err) => _owner?.HandleNativeInterstitialFailedToShow(err);

            public void OnNativeRewardedInterstitialLoaded(string _) => _owner?.HandleNativeRewardedInterstitialLoaded();
            public void OnNativeRewardedInterstitialFailedToLoad(string err) => _owner?.HandleNativeRewardedInterstitialFailedToLoad(err);
            public void OnNativeRewardedInterstitialOpened(string _) => _owner?.HandleNativeRewardedInterstitialOpened();
            public void OnNativeRewardedInterstitialEarned(string payload) => _owner?.HandleNativeRewardedInterstitialEarned(payload);
            public void OnNativeRewardedInterstitialClosed(string _) => _owner?.HandleNativeRewardedInterstitialClosed();
            public void OnNativeRewardedInterstitialFailedToShow(string err) => _owner?.HandleNativeRewardedInterstitialFailedToShow(err);

            public void OnNativeBannerLoaded(string _) => _owner?.HandleNativeBannerLoaded();
            public void OnNativeBannerFailedToLoad(string err) => _owner?.HandleNativeBannerFailedToLoad(err);
            public void OnNativeBannerClicked(string _) => _owner?.HandleNativeBannerClicked();
        }
    }
}
