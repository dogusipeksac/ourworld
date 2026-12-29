using System;
using UnityEngine;

namespace OurWorld.Core.Ads
{
    public enum AdFormat
    {
        Rewarded = 0,
        Interstitial = 1,
        Banner = 2,
        RewardedInterstitial = 3
    }

    public enum AdBannerPosition
    {
        Bottom = 0,
        Top = 1
    }

    public enum AdConsentStatus
    {
        Unknown = 0,
        NotRequired = 1,
        Required = 2,
        Obtained = 3,
        Denied = 4
    }

    public enum AdAttStatus
    {
        NotDetermined = 0,
        Restricted = 1,
        Denied = 2,
        Authorized = 3,
        NotApplicable = 4
    }

    public enum AdShowResult
    {
        Rewarded = 0,
        Completed = 1,
        DismissedWithoutReward = 2,
        NotReady = 3,
        Disabled = 4,
        BlockedByPacing = 5,
        AdsRemoved = 6,
        AlreadyShowing = 7,
        Failed = 8
    }

    [Serializable]
    public struct AdReward
    {
        public string Type;
        public int Amount;
        public string Placement;
        public int ShowId;

        public AdReward(string type, int amount, string placement, int showId)
        {
            Type = type ?? string.Empty;
            Amount = amount;
            Placement = placement ?? string.Empty;
            ShowId = showId;
        }
    }

    /// <summary>
    /// Semantic placement identifiers reserved for future gameplay wiring.
    /// None of these are triggered automatically until explicitly connected by gameplay code.
    /// </summary>
    public static class AdPlacements
    {
        // Rewarded (opt-in)
        public const string RewardedDefault = "rewarded_default";
        public const string RewardedFastTravel = "rewarded_fast_travel";
        public const string RewardedAgroConstructionSpeedup = "rewarded_agro_construction_speedup";
        public const string RewardedDoubleJobPayout = "rewarded_double_job_payout";
        public const string RewardedFreeFuel = "rewarded_free_fuel";
        public const string RewardedFreeRepair = "rewarded_free_repair";
        public const string RewardedEnergyRefill = "rewarded_energy_refill";
        public const string RewardedBonusCash = "rewarded_bonus_cash";

        // Interstitial (transition)
        public const string InterstitialDefault = "interstitial_default";
        public const string InterstitialMissionComplete = "interstitial_mission_complete";
        public const string InterstitialActivityEnd = "interstitial_activity_end";
        public const string InterstitialFastTravel = "interstitial_fast_travel";

        // Rewarded Interstitial (opt-in/skippable transition with reward)
        public const string RewardedInterstitialDefault = "rewarded_interstitial_default";
        public const string RewardedInterstitialBonus = "rewarded_interstitial_bonus";

        // Banner (optional non-gameplay menus)
        public const string BannerDefault = "banner_default";
        public const string BannerMenu = "banner_menu";
    }
}
