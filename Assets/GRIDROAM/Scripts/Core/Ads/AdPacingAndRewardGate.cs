using System;
using System.Collections.Generic;

namespace OurWorld.Core.Ads
{
    /// <summary>
    /// Idempotent rewarded-ad grant gate: grants at most once per ad show regardless of whether
    /// OnUserEarnedReward arrives before or after OnAdDismissedFullScreenContent.
    /// Never grants solely on ad close.
    /// </summary>
    public sealed class AdRewardGate
    {
        private int _showId;
        private bool _rewarded;
        private bool _closed;

        public int CurrentShowId => _showId;
        public bool RewardGrantedThisShow => _rewarded;
        public bool ClosedThisShow => _closed;
        public int TotalGrants { get; private set; }

        public int BeginShow()
        {
            _showId++;
            _rewarded = false;
            _closed = false;
            return _showId;
        }

        public bool TryGrantReward(Action grant)
        {
            if (_showId == 0 || _rewarded) return false;
            _rewarded = true;
            TotalGrants++;
            grant?.Invoke();
            return true;
        }

        public void MarkClosed()
        {
            _closed = true;
        }
    }

    /// <summary>
    /// Pure deterministic pacing controller: protects new players during the onboarding window,
    /// enforces interstitial intervals and daily caps, tracks per-placement rewarded cooldowns,
    /// and respects Remove Ads entitlements.
    /// </summary>
    public sealed class AdPacingController
    {
        public float MonetizationFreeSeconds = 600f;
        public float InterstitialMinIntervalSeconds = 180f;
        public int InterstitialDailyCap = 12;
        public float RewardedCooldownSeconds = 30f;
        public bool RequireMilestoneForInterstitial = true;
        public bool AllowRewardedWhenAdsRemoved = true;

        public bool MilestoneReached { get; private set; }
        public bool AdsRemoved { get; private set; }
        public int InterstitialsShownToday { get; private set; }

        private double _lastInterstitialTime = double.NegativeInfinity;
        private int _lastInterstitialDayStamp = -1;
        private readonly Dictionary<string, double> _lastRewardedByPlacement = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        public void Configure(AdMobConfig config)
        {
            if (config == null) return;
            MonetizationFreeSeconds = Math.Max(0f, config.monetizationFreeSeconds);
            InterstitialMinIntervalSeconds = Math.Max(0f, config.interstitialMinIntervalSeconds);
            InterstitialDailyCap = Math.Max(0, config.interstitialDailyCap);
            RewardedCooldownSeconds = Math.Max(0f, config.rewardedCooldownSeconds);
            RequireMilestoneForInterstitial = config.requireMilestoneForInterstitial;
            AllowRewardedWhenAdsRemoved = config.allowRewardedWhenAdsRemoved;
        }

        public void SetMilestoneReached(bool reached) => MilestoneReached = reached;

        public void SetAdsRemoved(bool removed) => AdsRemoved = removed;

        public bool InMonetizationFreeWindow(double totalPlaySeconds) => totalPlaySeconds < MonetizationFreeSeconds;

        public bool CanShowBanner() => !AdsRemoved;

        public AdShowResult EvaluateInterstitial(double nowSeconds, double totalPlaySeconds, int utcDayStamp, bool isAdReady)
        {
            if (AdsRemoved) return AdShowResult.AdsRemoved;
            if (RequireMilestoneForInterstitial && !MilestoneReached) return AdShowResult.BlockedByPacing;
            if (InMonetizationFreeWindow(totalPlaySeconds)) return AdShowResult.BlockedByPacing;

            RolloverDayIfNeeded(utcDayStamp);
            if (InterstitialDailyCap > 0 && InterstitialsShownToday >= InterstitialDailyCap)
            {
                return AdShowResult.BlockedByPacing;
            }
            if (nowSeconds - _lastInterstitialTime < InterstitialMinIntervalSeconds)
            {
                return AdShowResult.BlockedByPacing;
            }
            return isAdReady ? AdShowResult.Completed : AdShowResult.NotReady;
        }

        public void RecordInterstitialShown(double nowSeconds, int utcDayStamp)
        {
            RolloverDayIfNeeded(utcDayStamp);
            _lastInterstitialTime = nowSeconds;
            InterstitialsShownToday++;
        }

        public AdShowResult EvaluateRewarded(string placement, double nowSeconds, bool isAdReady)
        {
            if (AdsRemoved && !AllowRewardedWhenAdsRemoved) return AdShowResult.AdsRemoved;
            string key = string.IsNullOrEmpty(placement) ? AdPlacements.RewardedDefault : placement;
            if (RewardedCooldownSeconds > 0f &&
                _lastRewardedByPlacement.TryGetValue(key, out double lastTime) &&
                nowSeconds - lastTime < RewardedCooldownSeconds)
            {
                return AdShowResult.BlockedByPacing;
            }
            return isAdReady ? AdShowResult.Rewarded : AdShowResult.NotReady;
        }

        public void RecordRewardedShown(string placement, double nowSeconds)
        {
            string key = string.IsNullOrEmpty(placement) ? AdPlacements.RewardedDefault : placement;
            _lastRewardedByPlacement[key] = nowSeconds;
        }

        public float GetRewardedCooldownRemaining(string placement, double nowSeconds)
        {
            if (RewardedCooldownSeconds <= 0f) return 0f;
            string key = string.IsNullOrEmpty(placement) ? AdPlacements.RewardedDefault : placement;
            if (!_lastRewardedByPlacement.TryGetValue(key, out double lastTime)) return 0f;
            double remaining = RewardedCooldownSeconds - (nowSeconds - lastTime);
            return remaining > 0d ? (float)remaining : 0f;
        }

        private void RolloverDayIfNeeded(int utcDayStamp)
        {
            if (_lastInterstitialDayStamp != utcDayStamp)
            {
                _lastInterstitialDayStamp = utcDayStamp;
                InterstitialsShownToday = 0;
            }
        }
    }

    /// <summary>
    /// Ensures AdMob SDK initialization only begins after consent state is resolved (when UMP is enabled).
    /// </summary>
    public static class AdInitGate
    {
        public static bool CanInitializeSdk(bool adsEnabled, bool consentRequired, AdConsentStatus consentStatus)
        {
            if (!adsEnabled) return false;
            if (!consentRequired) return true;
            return consentStatus == AdConsentStatus.Obtained ||
                   consentStatus == AdConsentStatus.NotRequired ||
                   consentStatus == AdConsentStatus.Denied;
        }

        public static float ComputeRetryDelaySeconds(int attempt, float maxDelaySeconds)
        {
            int clamped = Math.Max(1, Math.Min(attempt, 8));
            float delay = (float)Math.Pow(2, clamped);
            return Math.Min(Math.Max(2f, maxDelaySeconds), delay);
        }
    }
}
