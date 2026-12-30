using System;
using UnityEngine;

namespace OurWorld.Core.Ads
{
    [Serializable]
    public sealed class AdPlacementUnitOverride
    {
        public string placement = string.Empty;
        public string androidUnitId = string.Empty;
        public string iosUnitId = string.Empty;
    }

    /// <summary>
    /// Single source of truth for Google AdMob configuration (Resources/AdMobConfig.json).
    /// Ships with enabled=false and useTestIds=true so the infrastructure stays completely dormant
    /// until real placements and AdMob unit IDs are ready.
    /// </summary>
    [Serializable]
    public sealed class AdMobConfig
    {
        // Official Google Mobile Ads SDK test IDs (safe for development & QA, never trigger invalid traffic).
        public const string TestAndroidAppId          = "ca-app-pub-3940256099942544~3347511713";
        public const string TestIosAppId              = "ca-app-pub-3940256099942544~1458002511";
        public const string TestAndroidRewardedUnit         = "ca-app-pub-3940256099942544/5224354917";
        public const string TestAndroidInterstitial         = "ca-app-pub-3940256099942544/1033173712";
        public const string TestAndroidRewardedInterstitial = "ca-app-pub-3940256099942544/5354046379";
        public const string TestAndroidBannerUnit           = "ca-app-pub-3940256099942544/9214589741";
        public const string TestIosRewardedUnit             = "ca-app-pub-3940256099942544/1712485313";
        public const string TestIosInterstitialUnit         = "ca-app-pub-3940256099942544/4411468910";
        public const string TestIosRewardedInterstitial     = "ca-app-pub-3940256099942544/6978759866";
        public const string TestIosBannerUnit               = "ca-app-pub-3940256099942544/2435281174";

        public const string ResourceName = "AdMobConfig";

        public bool enabled;
        public bool useTestIds = true;
        /// <summary>When a real ad does not load, Google's own test ad is asked for in its place (it earns nothing).</summary>
        public bool fallbackToTestAds;
        public bool autoInitializeOnBoot;
        public bool enableConsentUmp = true;
        public bool requestIosAtt = true;
        public bool tagForChildDirectedTreatment;
        public bool tagForUnderAgeOfConsent;
        public string maxAdContentRating = "PG";

        public string androidAppId = string.Empty;
        public string iosAppId = string.Empty;

        public string androidRewardedUnitId = string.Empty;
        public string androidInterstitialUnitId = string.Empty;
        public string androidRewardedInterstitialUnitId = string.Empty;
        public string androidBannerUnitId = string.Empty;

        public string iosRewardedUnitId = string.Empty;
        public string iosInterstitialUnitId = string.Empty;
        public string iosRewardedInterstitialUnitId = string.Empty;
        public string iosBannerUnitId = string.Empty;

        public float monetizationFreeSeconds = 600f;
        public float interstitialMinIntervalSeconds = 180f;
        public int interstitialDailyCap = 12;
        public float rewardedCooldownSeconds = 30f;
        public float maxLoadRetryDelaySeconds = 64f;
        public bool requireMilestoneForInterstitial = true;
        public bool allowRewardedWhenAdsRemoved = true;

        public string attDescriptionTr = "Our World, size daha ilgili reklamlar gösterebilmek ve reklam performansını ölçebilmek için izninizi ister. İzin vermezseniz de oyunu tam olarak oynayabilirsiniz.";
        public string attDescriptionEn = "Our World uses this identifier to deliver more relevant ads and measure ad performance. You can still play the full game without allowing tracking.";

        public string[] testDeviceIds = Array.Empty<string>();
        public AdPlacementUnitOverride[] placementOverrides = Array.Empty<AdPlacementUnitOverride>();

        public static AdMobConfig LoadFromResources()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                return new AdMobConfig();
            }

            try
            {
                AdMobConfig cfg = JsonUtility.FromJson<AdMobConfig>(asset.text);
                return cfg ?? new AdMobConfig();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldAds] Failed parsing AdMobConfig.json: {ex.Message}");
                return new AdMobConfig();
            }
        }

        public string ResolveAppId(RuntimePlatform platform)
        {
            bool isIos = platform == RuntimePlatform.IPhonePlayer;
            if (useTestIds) return isIos ? TestIosAppId : TestAndroidAppId;
            string configured = isIos ? iosAppId : androidAppId;
            return string.IsNullOrWhiteSpace(configured)
                ? (isIos ? TestIosAppId : TestAndroidAppId)
                : configured.Trim();
        }

        public string ResolveUnitId(AdFormat format, string placement, RuntimePlatform platform)
        {
            bool isIos = platform == RuntimePlatform.IPhonePlayer;
            if (useTestIds)
            {
                return GetTestUnitId(format, isIos);
            }

            if (!string.IsNullOrEmpty(placement) && placementOverrides != null)
            {
                for (int i = 0; i < placementOverrides.Length; i++)
                {
                    AdPlacementUnitOverride ov = placementOverrides[i];
                    if (ov == null || !string.Equals(ov.placement, placement, StringComparison.OrdinalIgnoreCase)) continue;
                    string ovId = isIos ? ov.iosUnitId : ov.androidUnitId;
                    if (!string.IsNullOrWhiteSpace(ovId)) return ovId.Trim();
                }
            }

            string unitId = format switch
            {
                AdFormat.Rewarded => isIos ? iosRewardedUnitId : androidRewardedUnitId,
                AdFormat.Interstitial => isIos ? iosInterstitialUnitId : androidInterstitialUnitId,
                AdFormat.RewardedInterstitial => isIos ? iosRewardedInterstitialUnitId : androidRewardedInterstitialUnitId,
                AdFormat.Banner => isIos ? iosBannerUnitId : androidBannerUnitId,
                _ => string.Empty
            };

            return string.IsNullOrWhiteSpace(unitId) ? GetTestUnitId(format, isIos) : unitId.Trim();
        }

        public static string GetTestUnitId(AdFormat format, bool isIos)
        {
            return format switch
            {
                AdFormat.Rewarded => isIos ? TestIosRewardedUnit : TestAndroidRewardedUnit,
                AdFormat.Interstitial => isIos ? TestIosInterstitialUnit : TestAndroidInterstitial,
                AdFormat.RewardedInterstitial => isIos ? TestIosRewardedInterstitial : TestAndroidRewardedInterstitial,
                AdFormat.Banner => isIos ? TestIosBannerUnit : TestAndroidBannerUnit,
                _ => string.Empty
            };
        }

        public bool HasProductionAppId(bool isIos)
        {
            string id = isIos ? iosAppId : androidAppId;
            return !string.IsNullOrWhiteSpace(id) && id.Trim().StartsWith("ca-app-pub-", StringComparison.Ordinal) && id.Contains("~");
        }

        public bool HasProductionUnitId(AdFormat format, bool isIos)
        {
            string id = format switch
            {
                AdFormat.Rewarded => isIos ? iosRewardedUnitId : androidRewardedUnitId,
                AdFormat.Interstitial => isIos ? iosInterstitialUnitId : androidInterstitialUnitId,
                AdFormat.RewardedInterstitial => isIos ? iosRewardedInterstitialUnitId : androidRewardedInterstitialUnitId,
                AdFormat.Banner => isIos ? iosBannerUnitId : androidBannerUnitId,
                _ => string.Empty
            };
            return !string.IsNullOrWhiteSpace(id) && id.Trim().StartsWith("ca-app-pub-", StringComparison.Ordinal) && id.Contains("/");
        }
    }
}
