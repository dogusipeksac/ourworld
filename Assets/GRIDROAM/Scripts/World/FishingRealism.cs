using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public static partial class FishingSimulationEconomy
    {
        // Local game regulations, expressed in centimetres.
        public static readonly int[] MinimumSizes = { 40, 13, 25, 25, 25, 20, 90, 15, 20, 125, 20, 45, 40, 115, 40, 22, 60, 60, 45, 20, 70, 22, 75, 42, 140 };
        private static readonly int[] PreferredBait = { 0, 2, 1, 3, 3, 2, 1, 2, 3, 3, 2, 3, 0, 3, 2, 2, 3, 3, 2, 2, 2, 2, 3, 2, 3 };
        private static readonly float[] FightFactors = { 1, .8f, 1.2f, 1.4f, 1.3f, 1, 1.6f, .7f, 1.5f, 2, .6f, 1.5f, 1.1f, 2.2f, .7f, 1, 1.5f, 1.8f, 1.4f, .8f, 1.3f, .7f, 1.9f, 1.4f, 2.3f };
        private const int FirstDiveOnly = 14;
        public static float CurrentHour => DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;
        private static float AbsoluteHour => (Data != null ? Data.gameDayCount : 0) * 24f + CurrentHour;
        public static int CoolerCapacity => (6 + 4 * Mathf.Clamp(Data != null ? Data.fishingCoolerTier : 0, 0, 3)) * (OurWorldIapManager.HasSimFishingSonar ? 2 : 1);
        public static int DailyLimit(int index) => Catalog[index].Rarity >= FishRarity.Epic ? 2 : 5;
        public static float LengthCm(int index, float kg) => MinimumSizes[index] * Mathf.Pow(Mathf.Max(0, kg) / Catalog[index].MinWeightKg, 1f / 3f);
        public static float FightStrength(int index, float kg) => FightFactors[index] * Mathf.Sqrt(Mathf.Max(.05f, kg));
        public static float LineStrength => (1.4f + RodLevel * .35f + (Data != null ? Mathf.Clamp(Data.fishingLineTier, 0, 3) * .85f : 0)) * (OurWorldIapManager.HasSimFishingSonar ? 1.60f : 1f);
        public static float ReelSpeed => (1f + (Data != null ? Mathf.Clamp(Data.fishingReelTier, 0, 3) * .15f : 0)) * (OurWorldIapManager.HasSimFishingSonar ? 1.50f : 1f);

        private static void EnsureDaily(SaveData d)
        {
            if (d == null) return;
            if (d.fishingDailyKept == null || d.fishingDailyKept.Length != SpeciesCount) System.Array.Resize(ref d.fishingDailyKept, SpeciesCount);
            if (d.fishingDailySold == null || d.fishingDailySold.Length != SpeciesCount) System.Array.Resize(ref d.fishingDailySold, SpeciesCount);
            if (d.fishingDay == d.gameDayCount) return;
            d.fishingDay = d.gameDayCount;
            System.Array.Clear(d.fishingDailyKept, 0, SpeciesCount);
            System.Array.Clear(d.fishingDailySold, 0, SpeciesCount);
        }

        public static float BiteDelay()
        {
            float hour = CurrentHour;
            float twilight = Mathf.Max(Mathf.Clamp01(1 - Mathf.Abs(hour - 6) / 4), Mathf.Clamp01(1 - Mathf.Abs(hour - 18) / 4));
            float weather = NeighborhoodWeatherSystem.Instance != null && NeighborhoodWeatherSystem.Instance.CurrentWeather == NeighborhoodWeatherState.BreezyOvercast ? .8f : 1f;
            return Random.Range(5f, 10f) * Mathf.Lerp(1.6f, .65f, twilight) * weather * (OurWorldIapManager.HasSimFishingSonar ? 0.50f : 1f);
        }

        public static float RollWeight(FishSpeciesSpec spec)
        {
            return Mathf.Max(.05f, Mathf.Round(Mathf.Lerp(spec.MinWeightKg * .45f, spec.MaxWeightKg, Mathf.Pow(Random.value, 3.4f)) * 100f) / 100f);
        }

        public static FishSpeciesSpec RollHabitatCatch(FishHabitat habitat, int gear, int bait, bool boat, bool dive, out float kg)
        {
            float total = 0;
            int chosen = habitat == FishHabitat.Lake ? 0 : 1;
            float hour = CurrentHour;
            for (int i = 0; i < SpeciesCount; i++)
            {
                var spec = Catalog[i];
                if (spec.Habitat != habitat || (i >= FirstDiveOnly && !dive)) continue;
                if (habitat == FishHabitat.DeepOceanAndDive && !dive && (i == 7 || i == 10)) continue;
                if (habitat == FishHabitat.Lake && !boat && !dive && i == 6) continue;
                float chance = Mathf.Pow(.24f, (int)spec.Rarity) * (1 + .12f * (gear - 1));
                if (dive && (i == 9 || i == 13 || i == 24)) chance *= .38f;
                chance *= PreferredBait[i] == bait ? 2.8f : .65f;
                bool nocturnal = i == 6 || i == 7 || i == 20;
                chance *= nocturnal ? (hour < 7 || hour > 19 ? 2f : .4f) : (hour >= 5 && hour <= 20 ? 1f : .35f);
                if (boat && i == 6) chance *= 3;
                total += chance;
                if (Random.value * total < chance) chosen = i;
            }
            var result = Catalog[chosen];
            kg = RollWeight(result);
            return result;
        }

        private static void EnsureStock(SaveData d)
        {
            EnsureArrays(d);
            if (d.fishingUndersizedStock == null || d.fishingUndersizedStock.Length != SpeciesCount) System.Array.Resize(ref d.fishingUndersizedStock, SpeciesCount);
            if (d.fishingStockKg == null || d.fishingStockKg.Length != SpeciesCount) System.Array.Resize(ref d.fishingStockKg, SpeciesCount);
            if (d.fishingStockHourSum == null || d.fishingStockHourSum.Length != SpeciesCount) System.Array.Resize(ref d.fishingStockHourSum, SpeciesCount);
            if (d.fishingTrackedCount == null || d.fishingTrackedCount.Length != SpeciesCount) System.Array.Resize(ref d.fishingTrackedCount, SpeciesCount);
            for (int i = 0; i < SpeciesCount; i++)
            {
                int count = d.fishSpeciesCounts[i], tracked = d.fishingTrackedCount[i];
                if (count == tracked) continue;
                if (count > tracked)
                {
                    d.fishingStockKg[i] += (count - tracked) * Catalog[i].MinWeightKg;
                    d.fishingStockHourSum[i] += (count - tracked) * AbsoluteHour;
                }
                else
                {
                    float ratio = tracked > 0 ? (float)count / tracked : 0;
                    d.fishingStockKg[i] *= ratio;
                    d.fishingStockHourSum[i] *= ratio;
                }
                d.fishingUndersizedStock[i] = Mathf.Min(count, d.fishingUndersizedStock[i]);
                d.fishingTrackedCount[i] = count;
            }
        }

        public static float PaidWeightKg(float kg) => Mathf.Min(kg, 3f);

        public static float CalculateFishValue(float kg, float unitPrice, float freshness = 1f)
            => PaidWeightKg(kg) * unitPrice * freshness;

        public static int QuoteSpecies(int index, int quantity)
        {
            var d = Data;
            if (d == null) return 0;
            EnsureStock(d);
            int count = d.fishSpeciesCounts[index];
            if (count <= 0) return 0;
            float age = Mathf.Max(0, AbsoluteHour - d.fishingStockHourSum[index] / count);
            float freshness = Mathf.Clamp01(1 - age / (36 + 12 * d.fishingCoolerTier));
            float kg = d.fishingStockKg[index] / count;
            EnsureDaily(d);
            float price = GetLiveUnitPrice(index);
            float total = 0;
            for (int i = 0; i < Mathf.Min(quantity, count); i++)
                total += CalculateFishValue(kg, price * (1 + .16f * d.fishingDailySold[index]) / (1 + .16f * (d.fishingDailySold[index] + i)), freshness);
            return Mathf.RoundToInt(total);
        }

        public static int RemoveStock(int index, int quantity)
        {
            var d = Data;
            if (d == null) return 0;
            int value = QuoteSpecies(index, quantity);
            int qty = Mathf.Clamp(quantity, 0, d.fishSpeciesCounts[index]);
            int illegal = Mathf.Min(qty, d.fishingUndersizedStock[index]);
            d.fishingUndersizedStock[index] -= illegal;
            if (illegal > 0 && Random.value < .6f)
            {
                int fine = Mathf.Min(d.money, illegal * 150);
                if (fine > 0) SaveManager.Instance.TrySpend(fine);
                d.fishingFines += fine;
                NeighborhoodReputation.AddReputation(-illegal * 5);
                value = 0;
                OurWorld.Player.PlayerModeController.Instance?.RaiseStatusMessage(IsEn ? $"Undersized fish confiscated. Fine: {fine} ₺" : $"Küçük balığa el kondu. Ceza: {fine} ₺");
            }
            d.fishSpeciesCounts[index] -= qty;
            d.fishingDailySold[index] += qty;
            EnsureStock(d);
            return value;
        }

        public static bool UpgradeAccessory(int kind)
        {
            var d = Data;
            if (d == null || kind < 0 || kind > 2) return false;
            int tier = kind == 0 ? d.fishingCoolerTier : kind == 1 ? d.fishingLineTier : d.fishingReelTier;
            if (tier >= 3 || !SaveManager.Instance.TrySpend(250 * (tier + 1))) return false;
            if (kind == 0) d.fishingCoolerTier++;
            else if (kind == 1) d.fishingLineTier++;
            else d.fishingReelTier++;
            SaveManager.Instance.Save();
            OnFishingDataChanged?.Invoke();
            return true;
        }

        internal static void UpdateTournament(SaveData d, float kg, bool diving)
        {
            if (diving || CurrentHour < 6 || CurrentHour >= 10) return;
            if (d.fishingTournamentDay != d.gameDayCount)
            {
                d.fishingTournamentDay = d.gameDayCount;
                d.fishingTournamentBest = 0;
            }
            d.fishingTournamentBest = Mathf.Max(d.fishingTournamentBest, kg);
        }

        public static int ClaimTournament()
        {
            var d = Data;
            if (d == null || d.fishingTournamentDay != d.gameDayCount || CurrentHour < 10 || d.fishingTournamentPaidDay == d.gameDayCount) return 0;
            d.fishingTournamentPaidDay = d.gameDayCount;
            float rival = 2f + (d.gameDayCount % 5) * .4f;
            int prize = d.fishingTournamentBest >= rival ? 350 : 0;
            if (prize > 0) SaveManager.Instance.AddMoney(prize);
            SaveManager.Instance.Save();
            return prize;
        }
    }
}
