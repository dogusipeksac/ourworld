using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public enum SimitZoneKind
    {
        PermittedSidewalk = 0,
        ForbiddenPrimePlaza = 1
    }

    public struct SimitMarketSnapshot
    {
        public float TimeDemandMult;
        public float WeatherMult;
        public float ZoneMult;
        public float PriceConversion; // 0..1 probability a browsing customer buys at chosen price
        public float CombinedDemand;
        public int SimitUnitPriceTl;
        public string PeriodLabelTr;
        public string PeriodLabelEn;
        public string WeatherLabelTr;
        public string WeatherLabelEn;
        public bool ZabitaRiskActive;
    }

    /// <summary>
    /// Realistic Turkish simit stand simulation:
    /// - Morning rush (07–10) & evening commute (17–20) demand surges
    /// - Fresh vs stale simit stock (fresh turns stale after 4 in-game hours, spoils after 10)
    /// - Weather & location foot-traffic multipliers
    /// - Price tier choice (Budget 12 ₺ / Fair 16 ₺ / High 24 ₺ -> too high loses buyers)
    /// - Wholesale restock costs & Zabıta (municipal inspector) fine risk in forbidden prime zones without a permit
    /// </summary>
    public static class GigsSimitModel
    {
        public const float HoursUntilStale = 4.0f;
        public const float HoursUntilSpoiled = 10.0f;
        public const int RestockBatchCount = 12;
        public const int RestockBatchCostTl = 48; // 4 TL wholesale per fresh simit
        public const int SmallBatchCount = 6;
        public const int SmallBatchCostTl = 24;
        public const int ZabitaFineTl = 65;

        public static readonly int[] PriceTierSimitTl = { 12, 16, 24 };
        public static readonly float[] PriceTierConversion = { 0.98f, 0.88f, 0.46f };

        private static bool En => LocalizationService.IsEnglish;

        public static string PriceTierName(int tier)
        {
            tier = Mathf.Clamp(tier, 0, 2);
            switch (tier)
            {
                case 0: return En ? "Budget (12₺)" : "Uygun (12₺)";
                case 2: return En ? "High (24₺)" : "Pahalı (24₺)";
                default: return En ? "Fair (16₺)" : "Normal (16₺)";
            }
        }

        public static void SyncStockFreshness(SaveData d, float currentHour, int currentDay)
        {
            if (d == null) return;
            if (d.simitStockFresh <= 0 && d.simitStockStale <= 0)
            {
                d.simitStockBakedGameHour = -1f;
                d.simitStockBakedDay = -1;
                return;
            }
            if (d.simitStockBakedGameHour < 0f || d.simitStockBakedDay < 0)
            {
                d.simitStockBakedGameHour = currentHour;
                d.simitStockBakedDay = currentDay;
                return;
            }

            float elapsedHours = (currentDay - d.simitStockBakedDay) * 24f + (currentHour - d.simitStockBakedGameHour);
            if (elapsedHours < 0f) elapsedHours = 0f;

            if (elapsedHours >= HoursUntilSpoiled)
            {
                d.simitStockFresh = 0;
                d.simitStockStale = 0;
                d.simitStockBakedGameHour = -1f;
                d.simitStockBakedDay = -1;
            }
            else if (elapsedHours >= HoursUntilStale && d.simitStockFresh > 0)
            {
                d.simitStockStale += d.simitStockFresh;
                d.simitStockFresh = 0;
            }
        }

        /// <summary>Buys fresh simits from the bakery. Returns true if purchased (or emergency starter stock granted).</summary>
        public static bool TryRestockFresh(SaveData d, int batchCount, int costTl, float currentHour, int currentDay, out string feedback)
        {
            if (d == null) { feedback = ""; return false; }
            SyncStockFreshness(d, currentHour, currentDay);

            if (d.simitStockFresh + d.simitStockStale >= 48)
            {
                feedback = En ? "Cart display is already full (max 48)." : "Tezgah vitrini zaten dolu (maks 48).";
                return false;
            }

            if (costTl > 0)
            {
                if (SaveManager.Instance == null || !SaveManager.Instance.TrySpend(costTl))
                {
                    // Prevent hard soft-lock when completely broke and out of stock
                    if (d.simitStockFresh == 0 && d.simitStockStale == 0 && d.money < SmallBatchCostTl)
                    {
                        d.simitStockFresh += 4;
                        d.simitStockBakedGameHour = currentHour;
                        d.simitStockBakedDay = currentDay;
                        feedback = En ? "Bakery gave 4 fresh simits on credit!" : "Fırıncı veresiye 4 sıcak simit verdi!";
                        return true;
                    }
                    feedback = En ? $"Need {costTl} ₺ to restock from the bakery." : $"Fırından almak için {costTl} ₺ gerekli.";
                    return false;
                }
            }

            d.simitStockFresh += batchCount;
            d.simitStockBakedGameHour = currentHour;
            d.simitStockBakedDay = currentDay;
            feedback = En
                ? $"Restocked +{batchCount} fresh simits (-{costTl} ₺)."
                : $"+{batchCount} sıcak simit alındı (-{costTl} ₺).";
            return true;
        }

        public static bool TryBuyPermit(SaveData d, out string feedback)
        {
            if (d == null) { feedback = ""; return false; }
            if (d.hasSimitPermit)
            {
                feedback = En ? "You already have a municipal permit." : "Zaten belediye ruhsatın var.";
                return false;
            }
            if (SaveManager.Instance == null || !SaveManager.Instance.TrySpend(GigsProgression.SimitPermitCostTl))
            {
                feedback = En
                    ? $"Need {GigsProgression.SimitPermitCostTl} ₺ for a municipal permit."
                    : $"Belediye ruhsatı için {GigsProgression.SimitPermitCostTl} ₺ gerekli.";
                return false;
            }
            d.hasSimitPermit = true;
            SaveManager.Instance.Save();
            feedback = En
                ? "Municipal permit granted! You can sell in prime plaza zones without Zabıta fines."
                : "Belediye ruhsatı alındı! Artık işlek meydanlarda zabıta cezası olmadan satabilirsin.";
            return true;
        }

        /// <summary>Consumes <paramref name="count"/> simits from inventory, preferring fresh first. Reports how many were fresh vs stale.</summary>
        public static bool ConsumeSimits(SaveData d, int count, out int freshUsed, out int staleUsed)
        {
            freshUsed = 0;
            staleUsed = 0;
            if (d == null || count <= 0) return true;
            if (d.simitStockFresh + d.simitStockStale < count) return false;

            int takeFresh = Mathf.Min(d.simitStockFresh, count);
            d.simitStockFresh -= takeFresh;
            freshUsed = takeFresh;
            int rem = count - takeFresh;
            if (rem > 0)
            {
                int takeStale = Mathf.Min(d.simitStockStale, rem);
                d.simitStockStale -= takeStale;
                staleUsed = takeStale;
            }
            return true;
        }

        public static SimitMarketSnapshot EvaluateMarket(float hour, NeighborhoodWeatherState weather, SimitZoneKind zone, int priceTier, bool hasPermit)
        {
            SimitMarketSnapshot snap = default;
            priceTier = Mathf.Clamp(priceTier, 0, 2);
            snap.SimitUnitPriceTl = PriceTierSimitTl[priceTier];
            snap.PriceConversion = PriceTierConversion[priceTier];

            if (hour >= 7f && hour < 10f)
            {
                snap.TimeDemandMult = 1.50f;
                snap.PeriodLabelTr = "Sabah Yoğunluğu (07-10)";
                snap.PeriodLabelEn = "Morning Rush (07-10)";
            }
            else if (hour >= 17f && hour < 20f)
            {
                snap.TimeDemandMult = 1.25f;
                snap.PeriodLabelTr = "Akşam Çıkışı (17-20)";
                snap.PeriodLabelEn = "Evening Rush (17-20)";
            }
            else if (hour >= 10f && hour < 17f)
            {
                snap.TimeDemandMult = 0.95f;
                snap.PeriodLabelTr = "Gündüz";
                snap.PeriodLabelEn = "Midday";
            }
            else
            {
                snap.TimeDemandMult = 0.62f;
                snap.PeriodLabelTr = "Sakin Saat";
                snap.PeriodLabelEn = "Quiet Hours";
            }

            switch (weather)
            {
                case NeighborhoodWeatherState.SummerShower:
                    snap.WeatherMult = 0.65f;
                    snap.WeatherLabelTr = "Yağmurlu (-%35)";
                    snap.WeatherLabelEn = "Rainy (-35%)";
                    break;
                case NeighborhoodWeatherState.BreezyOvercast:
                    snap.WeatherMult = 1.00f;
                    snap.WeatherLabelTr = "Serin (Çay +)";
                    snap.WeatherLabelEn = "Breezy (Tea +)";
                    break;
                default:
                    snap.WeatherMult = 1.12f;
                    snap.WeatherLabelTr = "Güneşli (+%12)";
                    snap.WeatherLabelEn = "Sunny (+12%)";
                    break;
            }

            snap.ZoneMult = zone == SimitZoneKind.ForbiddenPrimePlaza ? 1.35f : 1.0f;
            snap.ZabitaRiskActive = zone == SimitZoneKind.ForbiddenPrimePlaza && !hasPermit;
            snap.CombinedDemand = snap.TimeDemandMult * snap.WeatherMult * snap.ZoneMult;
            return snap;
        }
    }
}
