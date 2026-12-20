using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public enum GigContractTier
    {
        Standard = 0,
        Express = 1,
        Vip = 2
    }

    /// <summary>
    /// Shared long-term progression for Street Gigs (Simit, Busking) and Dispatch Jobs (Courier, Roadside, Moving):
    /// customer ratings (1..5★), daily work streaks, career-level contract unlocks, and 80–450 ₺ per-run payout caps.
    /// All money flows through <see cref="CareerSystem.Pay"/>.
    /// </summary>
    public static class GigsProgression
    {
        public const int MinCompletedRunPayoutTl = 80;
        public const int MaxRunPayoutTl = 450;

        public const int SimitPermitCostTl = 250;
        public const int MovingDollyCostTl = 220;
        public const int RoadsideProKitCostTl = 280;
        public const int CourierThermalBoxCostTl = 200;

        private static bool En => LocalizationService.IsEnglish;

        public static float GetRating(string careerId)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return 4.0f;
            float r;
            if (careerId == CareerSystem.Simit) r = d.simitRating;
            else if (careerId == CareerSystem.Busking) r = d.buskingRating;
            else if (careerId == CareerSystem.Courier) r = d.courierRating;
            else if (careerId == CareerSystem.Roadside) r = d.roadsideRating;
            else if (careerId == CareerSystem.Moving) r = d.movingRating;
            else r = 4.0f;
            return r <= 0.1f ? 4.0f : Mathf.Clamp(r, 1.0f, 5.0f);
        }

        public static float UpdateRating(string careerId, float runQuality01)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return 4.0f;
            float targetStars = 1.0f + Mathf.Clamp01(runQuality01) * 4.0f;
            float cur = GetRating(careerId);
            float next = Mathf.Clamp(Mathf.Lerp(cur, targetStars, 0.28f), 1.0f, 5.0f);
            next = Mathf.Round(next * 100f) / 100f;

            if (careerId == CareerSystem.Simit) d.simitRating = next;
            else if (careerId == CareerSystem.Busking) d.buskingRating = next;
            else if (careerId == CareerSystem.Courier) d.courierRating = next;
            else if (careerId == CareerSystem.Roadside) d.roadsideRating = next;
            else if (careerId == CareerSystem.Moving) d.movingRating = next;
            return next;
        }

        /// <summary>Rating multiplier: 1★ -> 0.85x, 4★ -> 1.05x, 5★ -> 1.15x.</summary>
        public static float GetRatingPayMultiplier(string careerId)
        {
            float r = GetRating(careerId);
            return Mathf.Lerp(0.85f, 1.15f, Mathf.Clamp01((r - 1f) / 4f));
        }

        /// <summary>Updates daily streak based on SaveData.gameDayCount and returns the active streak count.</summary>
        public static int RegisterDailyActivity()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return 1;
            int day = d.gameDayCount;
            if (d.gigLastActiveDay < 0)
            {
                d.gigDailyStreak = 1;
            }
            else if (day == d.gigLastActiveDay)
            {
                if (d.gigDailyStreak < 1) d.gigDailyStreak = 1;
            }
            else if (day == d.gigLastActiveDay + 1)
            {
                d.gigDailyStreak = Mathf.Max(1, d.gigDailyStreak) + 1;
            }
            else if (day > d.gigLastActiveDay + 1)
            {
                d.gigDailyStreak = 1;
            }
            d.gigLastActiveDay = day;
            if (d.gigDailyStreak > d.gigBestDailyStreak) d.gigBestDailyStreak = d.gigDailyStreak;
            return d.gigDailyStreak;
        }

        /// <summary>+4% per consecutive day up to +20% (5-day streak).</summary>
        public static float GetDailyStreakMultiplier()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.gigDailyStreak <= 1) return 1f;
            int bonusDays = Mathf.Clamp(d.gigDailyStreak - 1, 0, 5);
            return 1f + bonusDays * 0.04f;
        }

        /// <summary>Career level + rating unlock higher-paying contract tiers.</summary>
        public static GigContractTier GetUnlockedContractTier(string careerId)
        {
            int lv = CareerSystem.Level(careerId);
            float rating = GetRating(careerId);
            if (lv >= 5 && rating >= 4.2f) return GigContractTier.Vip;
            if (lv >= 3 || (lv >= 2 && rating >= 4.3f)) return GigContractTier.Express;
            return GigContractTier.Standard;
        }

        public static float GetContractPayMultiplier(GigContractTier tier)
        {
            switch (tier)
            {
                case GigContractTier.Express: return 1.18f;
                case GigContractTier.Vip: return 1.35f;
                default: return 1.0f;
            }
        }

        public static string ContractTierName(GigContractTier tier)
        {
            switch (tier)
            {
                case GigContractTier.Express: return En ? "Express Contract" : "Ekspres Sözleşme";
                case GigContractTier.Vip: return En ? "VIP Contract" : "VIP Sözleşme";
                default: return En ? "Standard Contract" : "Standart Sözleşme";
            }
        }

        /// <summary>
        /// Computes what CareerSystem.Pay will multiply baseAmount by, so we can enforce the 80–450 ₺ per-run cap
        /// without bypassing CareerSystem.Pay.
        /// </summary>
        public static float EstimateCareerPayMultiplier(string careerId, bool countsAsJob)
        {
            float payMult = CareerSystem.PayMult(careerId);
            float rushMult = CareerSystem.GetRushHourMultiplier(careerId, out _);
            float shiftBonus = 1f;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (countsAsJob && d != null)
            {
                int nextCount = (d.lastDailyJobDay == d.gameDayCount) ? d.dailyJobsCompletedToday + 1 : 1;
                if (nextCount >= 6) shiftBonus = 1.25f;
                else if (nextCount >= 3) shiftBonus = 1.12f;
            }
            return Mathf.Max(0.5f, payMult * rushMult * shiftBonus);
        }

        /// <summary>
        /// Pays through <see cref="CareerSystem.Pay"/> while enforcing the per-run payout budget (max 450 ₺ per run,
        /// optional 80 ₺ floor for completed full runs).
        /// </summary>
        public static int PayCappedViaCareer(string careerId, int desiredFinalTl, int alreadyEarnedThisRun, bool enforceCompletedFloor, bool countsAsJob = true)
        {
            int remainingCap = MaxRunPayoutTl - Mathf.Max(0, alreadyEarnedThisRun);
            if (remainingCap <= 0) return 0;

            int targetFinal = desiredFinalTl;
            if (enforceCompletedFloor && alreadyEarnedThisRun + targetFinal < MinCompletedRunPayoutTl)
            {
                targetFinal = MinCompletedRunPayoutTl - alreadyEarnedThisRun;
            }
            targetFinal = Mathf.Clamp(targetFinal, 0, remainingCap);
            if (targetFinal <= 0) return 0;

            float mult = EstimateCareerPayMultiplier(careerId, countsAsJob);
            int baseArg = Mathf.Max(1, Mathf.FloorToInt(targetFinal / mult));
            int paid = CareerSystem.Pay(careerId, baseArg, countsAsJob);

            // Guard against rounding pushing 1-2 TL over cap
            if (alreadyEarnedThisRun + paid > MaxRunPayoutTl && SaveManager.Instance != null)
            {
                int excess = (alreadyEarnedThisRun + paid) - MaxRunPayoutTl;
                SaveManager.Instance.TrySpend(excess);
                paid -= excess;
            }

            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d != null && paid > 0)
            {
                d.gigTotalEarnedTl += paid;
                int runTotal = alreadyEarnedThisRun + paid;
                if (runTotal > d.gigBestSingleRunTl) d.gigBestSingleRunTl = runTotal;
            }
            return Mathf.Max(0, paid);
        }

        public static string FormatRatingBadge(string careerId)
        {
            float r = GetRating(careerId);
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int streak = d != null ? Mathf.Max(0, d.gigDailyStreak) : 0;
            string tier = ContractTierName(GetUnlockedContractTier(careerId));
            return streak > 1
                ? (En ? $"★{r:0.0} · {streak}d streak · {tier}" : $"★{r:0.0} · {streak} gün seri · {tier}")
                : $"★{r:0.0} · {tier}";
        }
    }
}
