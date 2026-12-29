using System;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using Random = UnityEngine.Random;

namespace OurWorld.World
{
    public enum FishRarity { Common = 0, Rare = 1, Epic = 2, Legendary = 3 }
    public enum FishHabitat { Lake = 0, StraitAndCoast = 1, DeepOceanAndDive = 2 }

    public struct FishSpeciesSpec
    {
        public int Index;
        public string NameTr;
        public string NameEn;
        public FishRarity Rarity;
        public FishHabitat Habitat;
        public int BasePrice;
        public float MinWeightKg;
        public float MaxWeightKg;
        public Color ScaleCol;
        public Color FinCol;
        public float SizeScale;
        public bool DivePreferred;
    }

    /// <summary>
    /// Deep Fishing, Scuba Spearfishing &amp; Live Fish Market Economy for Kuzeyyaka Island:
    /// - 14 collectible fish &amp; sea creatures (Common -> Legendary) with realistic kg weight rolls &amp; trophy records
    /// - Live fluctuating Fish Market prices (refreshes every 3 real minutes + ★ Fish of the Day +65%)
    /// - Full gear progression: Rod Lv.1–5, Harpoon Lv.1–4, Scuba Tank Lv.1–4, and 4 Bait tiers
    /// - Syncs automatically with SaveData.invFishCount / invFishTotalValue for FishmongerShopSystem compatibility!
    /// </summary>
    public static partial class FishingSimulationEconomy
    {
        public const int SpeciesCount = 25;
        public const int MarketCycleMinutes = 3;
        public const float HotFishMultiplier = 1.65f;
        public const int MaxFishingLevel = 10;

        public static readonly int[] RodUpgradeCosts     = { 0, 300, 750, 1600, 3200 };
        public static readonly string[] RodNamesTr       = { "Bambu Olta", "Karbon Olta", "Pro Spin Olta", "Okyanus Çıkrık", "Altın Kaptan Oltası" };
        public static readonly string[] RodNamesEn       = { "Bamboo Rod", "Carbon Rod", "Pro Spin Rod", "Ocean Reel", "Golden Captain Rod" };

        public static readonly int[] HarpoonUpgradeCosts = { 0, 350, 850, 1900 };
        public static readonly float[] HarpoonRanges     = { 9.5f, 13.5f, 18.0f, 24.0f };
        public static readonly string[] HarpoonNamesTr   = { "Ahşap Zıpkın", "Çelik Zıpkın", "Pnömatik Zıpkın", "Karbon Avcı Zıpkını" };
        public static readonly string[] HarpoonNamesEn   = { "Wood Harpoon", "Steel Harpoon", "Pneumatic Harpoon", "Carbon Hunter Harpoon" };

        public static readonly int[] ScubaUpgradeCosts   = { 0, 280, 720, 1650 };
        public static readonly float[] ScubaOxygenSecs   = { 28f, 55f, 105f, 190f };
        public static readonly string[] ScubaNamesTr     = { "Nefesli Dalış", "Şnorkel & Palet", "Dalgıç Tüpü", "Derin Deniz Ekipmanı" };
        public static readonly string[] ScubaNamesEn     = { "Breath Hold", "Snorkel & Fins", "Scuba Tank", "Deep Sea Rig" };
        public const int SpecialTankCost                 = 50;
        public const float SpecialTankDurationSeconds    = 3600f; // 1 full hour (60:00) underwater!

        public static readonly int[] BaitPackCosts       = { 0, 18, 48, 98 };
        public static readonly int[] BaitPackAmounts     = { 0, 5, 5, 5 };
        public static readonly string[] BaitNamesTr      = { "Ekmek (Ücretsiz)", "Solucan", "Karides", "Canlı Zargana" };
        public static readonly string[] BaitNamesEn      = { "Bread (Free)", "Earthworm", "Shrimp", "Live Garfish" };

        public static readonly FishSpeciesSpec[] Catalog =
        {
            // Common (0..3)
            new FishSpeciesSpec { Index = 0,  NameTr = "Gümüş Sazan",            NameEn = "Silver Carp",          Rarity = FishRarity.Common,    Habitat = FishHabitat.Lake,             BasePrice =   50, MinWeightKg = 0.6f, MaxWeightKg =  3.2f, ScaleCol = new Color(0.70f, 0.80f, 0.86f), FinCol = new Color(0.86f, 0.54f, 0.24f), SizeScale = 1.00f },
            new FishSpeciesSpec { Index = 1,  NameTr = "Kuzey İstavriti",        NameEn = "Island Horse Mackerel",Rarity = FishRarity.Common,    Habitat = FishHabitat.StraitAndCoast,   BasePrice =   65, MinWeightKg = 0.2f, MaxWeightKg =  0.9f, ScaleCol = new Color(0.56f, 0.72f, 0.84f), FinCol = new Color(0.82f, 0.88f, 0.92f), SizeScale = 0.88f },
            new FishSpeciesSpec { Index = 2,  NameTr = "Çamtepe Alabalığı",      NameEn = "Çamtepe Brook Trout",  Rarity = FishRarity.Common,    Habitat = FishHabitat.Lake,             BasePrice =   85, MinWeightKg = 0.5f, MaxWeightKg =  2.8f, ScaleCol = new Color(0.36f, 0.68f, 0.56f), FinCol = new Color(0.94f, 0.42f, 0.36f), SizeScale = 1.10f },
            new FishSpeciesSpec { Index = 3,  NameTr = "Göksu Palamutu",         NameEn = "Strait Bonito",        Rarity = FishRarity.Common,    Habitat = FishHabitat.StraitAndCoast,   BasePrice =  110, MinWeightKg = 0.8f, MaxWeightKg =  3.5f, ScaleCol = new Color(0.24f, 0.46f, 0.72f), FinCol = new Color(0.78f, 0.86f, 0.94f), SizeScale = 1.15f },

            // Rare (4..7)
            new FishSpeciesSpec { Index = 4,  NameTr = "Zümrüt Levreği",         NameEn = "Emerald Sea Bass",     Rarity = FishRarity.Rare,      Habitat = FishHabitat.Lake,             BasePrice =  145, MinWeightKg = 1.2f, MaxWeightKg =  5.6f, ScaleCol = new Color(0.28f, 0.58f, 0.78f), FinCol = new Color(0.92f, 0.72f, 0.22f), SizeScale = 1.24f },
            new FishSpeciesSpec { Index = 5,  NameTr = "Altın Çipura",           NameEn = "Gilt-Head Bream",      Rarity = FishRarity.Rare,      Habitat = FishHabitat.StraitAndCoast,   BasePrice =  175, MinWeightKg = 0.9f, MaxWeightKg =  4.2f, ScaleCol = new Color(0.76f, 0.82f, 0.86f), FinCol = new Color(0.98f, 0.82f, 0.22f), SizeScale = 1.18f },
            new FishSpeciesSpec { Index = 6,  NameTr = "Dev Yayın Balığı",       NameEn = "Giant Catfish",        Rarity = FishRarity.Rare,      Habitat = FishHabitat.Lake,             BasePrice =   70, MinWeightKg = 4.5f, MaxWeightKg = 24.0f, ScaleCol = new Color(0.32f, 0.36f, 0.34f), FinCol = new Color(0.70f, 0.62f, 0.44f), SizeScale = 1.48f },
            new FishSpeciesSpec { Index = 7,  NameTr = "Kaya Ahtapotu",          NameEn = "Reef Octopus",         Rarity = FishRarity.Rare,      Habitat = FishHabitat.DeepOceanAndDive, BasePrice =   85, MinWeightKg = 1.8f, MaxWeightKg =  8.5f, ScaleCol = new Color(0.68f, 0.28f, 0.44f), FinCol = new Color(0.92f, 0.56f, 0.64f), SizeScale = 1.32f, DivePreferred = true },

            // Epic (8..11)
            new FishSpeciesSpec { Index = 8,  NameTr = "Göksu Lüferi",           NameEn = "Royal Bluefish",       Rarity = FishRarity.Epic,      Habitat = FishHabitat.StraitAndCoast,   BasePrice =   90, MinWeightKg = 1.4f, MaxWeightKg =  6.2f, ScaleCol = new Color(0.20f, 0.52f, 0.82f), FinCol = new Color(0.94f, 0.86f, 0.42f), SizeScale = 1.36f },
            new FishSpeciesSpec { Index = 9,  NameTr = "Kılıç Balığı",           NameEn = "Ocean Swordfish",      Rarity = FishRarity.Epic,      Habitat = FishHabitat.DeepOceanAndDive, BasePrice =  130, MinWeightKg = 18.0f,MaxWeightKg = 95.0f, ScaleCol = new Color(0.18f, 0.36f, 0.68f), FinCol = new Color(0.64f, 0.82f, 0.96f), SizeScale = 1.75f, DivePreferred = true },
            new FishSpeciesSpec { Index = 10, NameTr = "Dev Mercan İstakozu",    NameEn = "Giant Reef Lobster",   Rarity = FishRarity.Epic,      Habitat = FishHabitat.DeepOceanAndDive, BasePrice =  120, MinWeightKg = 2.2f, MaxWeightKg =  9.4f, ScaleCol = new Color(0.84f, 0.22f, 0.16f), FinCol = new Color(0.98f, 0.52f, 0.24f), SizeScale = 1.38f, DivePreferred = true },
            new FishSpeciesSpec { Index = 11, NameTr = "Kırmızı Orfoz",          NameEn = "Crimson Grouper",      Rarity = FishRarity.Epic,      Habitat = FishHabitat.DeepOceanAndDive, BasePrice =  135, MinWeightKg = 6.0f, MaxWeightKg = 32.0f, ScaleCol = new Color(0.86f, 0.28f, 0.22f), FinCol = new Color(0.98f, 0.72f, 0.26f), SizeScale = 1.62f, DivePreferred = true },

            // Legendary (12..13)
            new FishSpeciesSpec { Index = 12, NameTr = "Efsanevi Altın Sazan",   NameEn = "Legendary Golden Koi", Rarity = FishRarity.Legendary, Habitat = FishHabitat.Lake,             BasePrice =  180, MinWeightKg = 3.5f, MaxWeightKg = 14.0f, ScaleCol = new Color(0.99f, 0.80f, 0.16f), FinCol = new Color(0.96f, 0.30f, 0.14f), SizeScale = 1.52f },
            new FishSpeciesSpec { Index = 13, NameTr = "Dev Mavi Orkinos",       NameEn = "Giant Bluefin Tuna",   Rarity = FishRarity.Legendary, Habitat = FishHabitat.DeepOceanAndDive, BasePrice =  200, MinWeightKg = 45.0f,MaxWeightKg =220.0f, ScaleCol = new Color(0.10f, 0.28f, 0.64f), FinCol = new Color(0.98f, 0.84f, 0.24f), SizeScale = 2.05f, DivePreferred = true },

            // Sea fish that only divers meet; new kinds go to the end, saves keep their order
            new FishSpeciesSpec { Index = 14, NameTr = "Zargana", NameEn = "Garfish", Rarity = FishRarity.Common, Habitat = FishHabitat.StraitAndCoast, BasePrice = 75, MinWeightKg = 0.15f, MaxWeightKg = 0.9f, ScaleCol = new Color(0.2f, 0.46f, 0.48f), FinCol = new Color(0.66f, 0.74f, 0.72f), SizeScale = 0.9f, DivePreferred = true },
            new FishSpeciesSpec { Index = 15, NameTr = "Kırma Mercan", NameEn = "Red Porgy", Rarity = FishRarity.Rare, Habitat = FishHabitat.StraitAndCoast, BasePrice = 165, MinWeightKg = 0.3f, MaxWeightKg = 3f, ScaleCol = new Color(0.82f, 0.34f, 0.3f), FinCol = new Color(0.92f, 0.52f, 0.4f), SizeScale = 1.05f, DivePreferred = true },
            new FishSpeciesSpec { Index = 16, NameTr = "Barakuda", NameEn = "Barracuda", Rarity = FishRarity.Rare, Habitat = FishHabitat.DeepOceanAndDive, BasePrice = 95, MinWeightKg = 1f, MaxWeightKg = 9f, ScaleCol = new Color(0.48f, 0.58f, 0.62f), FinCol = new Color(0.18f, 0.24f, 0.26f), SizeScale = 1.4f, DivePreferred = true },
            new FishSpeciesSpec { Index = 17, NameTr = "Lambuka", NameEn = "Mahi-Mahi", Rarity = FishRarity.Epic, Habitat = FishHabitat.DeepOceanAndDive, BasePrice = 125, MinWeightKg = 1.8f, MaxWeightKg = 18f, ScaleCol = new Color(0.4f, 0.68f, 0.26f), FinCol = new Color(0.1f, 0.4f, 0.78f), SizeScale = 1.5f, DivePreferred = true },
            new FishSpeciesSpec { Index = 18, NameTr = "Kalkan Balığı", NameEn = "Turbot", Rarity = FishRarity.Epic, Habitat = FishHabitat.StraitAndCoast, BasePrice = 180, MinWeightKg = 1.8f, MaxWeightKg = 9f, ScaleCol = new Color(0.46f, 0.36f, 0.22f), FinCol = new Color(0.66f, 0.54f, 0.36f), SizeScale = 1.3f, DivePreferred = true },
            new FishSpeciesSpec { Index = 19, NameTr = "İskorpit", NameEn = "Scorpionfish", Rarity = FishRarity.Common, Habitat = FishHabitat.StraitAndCoast, BasePrice = 110, MinWeightKg = 0.25f, MaxWeightKg = 1.8f, ScaleCol = new Color(0.62f, 0.22f, 0.14f), FinCol = new Color(0.78f, 0.5f, 0.34f), SizeScale = 0.95f, DivePreferred = true },
            new FishSpeciesSpec { Index = 20, NameTr = "Benekli Müren", NameEn = "Marbled Moray", Rarity = FishRarity.Rare, Habitat = FishHabitat.DeepOceanAndDive, BasePrice = 80, MinWeightKg = 0.9f, MaxWeightKg = 7f, ScaleCol = new Color(0.36f, 0.24f, 0.12f), FinCol = new Color(0.84f, 0.62f, 0.18f), SizeScale = 1.3f, DivePreferred = true },
            new FishSpeciesSpec { Index = 21, NameTr = "Aslan Balığı", NameEn = "Lionfish", Rarity = FishRarity.Common, Habitat = FishHabitat.DeepOceanAndDive, BasePrice = 95, MinWeightKg = 0.25f, MaxWeightKg = 1.2f, ScaleCol = new Color(0.6f, 0.16f, 0.12f), FinCol = new Color(0.9f, 0.8f, 0.7f), SizeScale = 1f, DivePreferred = true },
            new FishSpeciesSpec { Index = 22, NameTr = "Büyük Akya", NameEn = "Greater Amberjack", Rarity = FishRarity.Epic, Habitat = FishHabitat.DeepOceanAndDive, BasePrice = 145, MinWeightKg = 8.0f, MaxWeightKg = 68.0f, ScaleCol = new Color(0.76f, 0.62f, 0.22f), FinCol = new Color(0.88f, 0.70f, 0.18f), SizeScale = 1.80f, DivePreferred = true },
            new FishSpeciesSpec { Index = 23, NameTr = "Sinarit", NameEn = "Common Dentex", Rarity = FishRarity.Rare, Habitat = FishHabitat.StraitAndCoast, BasePrice = 165, MinWeightKg = 2.0f, MaxWeightKg = 14.5f, ScaleCol = new Color(0.28f, 0.42f, 0.78f), FinCol = new Color(0.84f, 0.52f, 0.62f), SizeScale = 1.38f, DivePreferred = true },
            new FishSpeciesSpec { Index = 24, NameTr = "Yelken Balığı", NameEn = "Atlantic Sailfish", Rarity = FishRarity.Legendary, Habitat = FishHabitat.DeepOceanAndDive, BasePrice = 215, MinWeightKg = 24.0f, MaxWeightKg = 115.0f, ScaleCol = new Color(0.08f, 0.34f, 0.76f), FinCol = new Color(0.05f, 0.22f, 0.66f), SizeScale = 2.25f, DivePreferred = true },
        };

        public static event Action OnFishingDataChanged;

        private static bool IsEn => LocalizationService.IsEnglish;
        public static SaveData Data => SaveManager.Instance != null ? SaveManager.Instance.Data : null;

        private static void EnsureArrays(SaveData d)
        {
            if (d == null) return;
            if (d.fishSpeciesCounts == null || d.fishSpeciesCounts.Length < SpeciesCount)
            {
                int[] next = new int[SpeciesCount];
                if (d.fishSpeciesCounts != null) Array.Copy(d.fishSpeciesCounts, next, Mathf.Min(d.fishSpeciesCounts.Length, SpeciesCount));
                d.fishSpeciesCounts = next;
            }
            if (d.fishBestWeights == null || d.fishBestWeights.Length < SpeciesCount)
            {
                float[] next = new float[SpeciesCount];
                if (d.fishBestWeights != null) Array.Copy(d.fishBestWeights, next, Mathf.Min(d.fishBestWeights.Length, SpeciesCount));
                d.fishBestWeights = next;
            }
            if (d.baitCounts == null || d.baitCounts.Length < 4)
            {
                int[] next = new int[4];
                if (d.baitCounts != null) Array.Copy(d.baitCounts, next, Mathf.Min(d.baitCounts.Length, 4));
                d.baitCounts = next;
            }
            if (d.fishingRodLevel < 1) d.fishingRodLevel = 1;
            if (d.harpoonLevel < 1) d.harpoonLevel = 1;
            if (d.scubaTankLevel < 1) d.scubaTankLevel = 1;
        }

        public static int RodLevel      => Data != null ? Mathf.Clamp(Data.fishingRodLevel, 1, 5) : 1;
        public static int HarpoonLevel  => Data != null ? Mathf.Clamp(Data.harpoonLevel, 1, 4) : 1;
        public static int ScubaLevel    => Data != null ? Mathf.Clamp(Data.scubaTankLevel, 1, 4) : 1;
        public static bool HasSpecialTank => (Data != null && Data.ownsIapSimDivingScuba) || (Data != null && Data.diving != null && Data.diving.specialTankOwned);
        public static int SelectedBait  => Data != null ? Mathf.Clamp(Data.selectedBaitIndex, 0, 3) : 0;
        public static float MaxOxygenSeconds => HasSpecialTank ? SpecialTankDurationSeconds : ScubaOxygenSecs[ScubaLevel - 1];
        public static float CurrentHarpoonRange => HarpoonRanges[HarpoonLevel - 1] * (HasSpecialTank ? 1.35f : 1f);

        public static int GetBaitCount(int idx)
        {
            SaveData d = Data;
            EnsureArrays(d);
            if (d == null || idx < 0 || idx >= 4) return 0;
            return idx == 0 ? 999 : d.baitCounts[idx];
        }

        public static void SelectBait(int idx)
        {
            SaveData d = Data;
            EnsureArrays(d);
            if (d == null) return;
            idx = Mathf.Clamp(idx, 0, 3);
            if (idx > 0 && d.baitCounts[idx] <= 0) idx = 0;
            d.selectedBaitIndex = idx;
            SaveManager.Instance.Save();
            OnFishingDataChanged?.Invoke();
        }

        public static int ConsumeActiveBaitTier()
        {
            SaveData d = Data;
            EnsureArrays(d);
            if (d == null) return 0;
            int idx = Mathf.Clamp(d.selectedBaitIndex, 0, 3);
            if (idx == 0) return 0;
            if (d.baitCounts[idx] > 0)
            {
                d.baitCounts[idx]--;
                if (d.baitCounts[idx] <= 0) d.selectedBaitIndex = 0;
                return idx;
            }
            d.selectedBaitIndex = 0;
            return 0;
        }

        // =====================================================================
        // LEVELING & ENCYCLOPEDIA
        // =====================================================================
        public static void GetFishingLevelProgress(out int level, out int curXp, out int nextXp)
        {
            int xp = Data != null ? Mathf.Max(0, Data.fishingXp) : 0;
            level = 1;
            nextXp = 100;
            while (level < MaxFishingLevel && xp >= nextXp)
            {
                xp -= nextXp;
                level++;
                nextXp += 65;
            }
            curXp = level >= MaxFishingLevel ? nextXp : xp;
        }

        public static float GetFishingPriceBonus()
        {
            GetFishingLevelProgress(out int lv, out _, out _);
            float bonus = 1f + (lv - 1) * 0.05f;
            if (OurWorldIapManager.HasSimFishingSonar) bonus *= 1.40f;
            return bonus;
        }

        public static void NotifyChanged() => OnFishingDataChanged?.Invoke();

        public static int GetDiscoveredSpeciesCount()
        {
            SaveData d = Data;
            EnsureArrays(d);
            if (d == null) return 0;
            int count = 0;
            for (int i = 0; i < SpeciesCount; i++)
                if (d.fishBestWeights[i] > 0.01f) count++;
            return count;
        }

        // =====================================================================
        // LIVE FISH MARKET (fluctuates every 3 real minutes!)
        // =====================================================================
        public static long GetMarketBucket() =>
            Data != null ? Data.gameDayCount : 0;

        public static double GetMarketSecondsRemaining()
        {
            return (24 - CurrentHour) * 3600;
        }

        public static int GetHotFishIndex()
        {
            long b = GetMarketBucket();
            return (int)(Math.Abs(b * 5 + 11) % SpeciesCount);
        }

        public static float GetMarketMultiplier(int speciesIdx)
        {
            EnsureDaily(Data);
            float demand = speciesIdx == GetHotFishIndex() ? HotFishMultiplier : 1f;
            int sold = Data != null ? Data.fishingDailySold[speciesIdx] : 0;
            return demand / (1f + sold * 0.16f);
        }

        public static int GetMarketTrendPercent(int speciesIdx) =>
            Mathf.RoundToInt((GetMarketMultiplier(speciesIdx) - 1f) * 100f);

        public static int GetLiveUnitPrice(int speciesIdx)
        {
            speciesIdx = Mathf.Clamp(speciesIdx, 0, SpeciesCount - 1);
            int baseP = Catalog[speciesIdx].BasePrice;
            return Mathf.Max(5, Mathf.RoundToInt(baseP * GetMarketMultiplier(speciesIdx) * GetFishingPriceBonus()));
        }

        // =====================================================================
        // CATCH ROLLING & RECORDING (ROD + HARPOON)
        // =====================================================================
        public static FishSpeciesSpec RollCatch(FishHabitat habitat, int gearLevel, int baitTier, out float weightKg)
        {
            return RollHabitatCatch(habitat, gearLevel, baitTier, false, false, out weightKg);
        }

        public static int RecordCatch(FishSpeciesSpec spec, float weightKg, bool viaHarpoon, out bool isNewRecord)
        {
            SaveData d = Data;
            EnsureArrays(d);
            isNewRecord = false;
            if (d == null) return spec.BasePrice;

            int idx = Mathf.Clamp(spec.Index, 0, SpeciesCount - 1);
            EnsureStock(d);
            EnsureDaily(d);
            bool undersized = LengthCm(idx, weightKg) < MinimumSizes[idx];
            if ((undersized && (!d.fishingKeepUndersized || viaHarpoon)) || d.fishingDailyKept[idx] >= DailyLimit(idx) || GetCoolerFishCount() >= CoolerCapacity)
            {
                d.fishingReleased++;
                d.fishingXp += 3;
                NeighborhoodReputation.AddReputation(2);
                SaveManager.Instance.Save();
                OnFishingDataChanged?.Invoke();
                return 0;
            }
            int catchVal = Mathf.Max(1, Mathf.RoundToInt(CalculateFishValue(weightKg, GetLiveUnitPrice(idx))));
            if (undersized) d.fishingUndersizedStock[idx]++;
            d.fishingDailyKept[idx]++;
            d.fishingStockKg[idx] += weightKg;
            d.fishingStockHourSum[idx] += AbsoluteHour;
            d.fishingTrackedCount[idx]++;
            if (!undersized) UpdateTournament(d, weightKg, viaHarpoon);
            d.fishSpeciesCounts[idx]++;
            if (!undersized && weightKg > d.fishBestWeights[idx])
            {
                d.fishBestWeights[idx] = weightKg;
                isNewRecord = true;
            }
            d.totalFishCaught++;
            if (viaHarpoon) d.totalHarpoonCatches++;
            d.bestFishName = IsEn ? spec.NameEn : spec.NameTr;

            int xpGain = spec.Rarity switch
            {
                FishRarity.Legendary => 75,
                FishRarity.Epic => 42,
                FishRarity.Rare => 24,
                _ => 12
            };
            GetFishingLevelProgress(out int beforeLv, out _, out _);
            d.fishingXp += xpGain;
            GetFishingLevelProgress(out int afterLv, out _, out _);
            if (afterLv > beforeLv && PlayerModeController.Instance != null)
            {
                GameFeelAudio.PlayMilestoneFanfare();
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🎣 FISHING MASTERY LEVEL {afterLv}! (+{(afterLv - 1) * 5}% fish market prices!)"
                    : $"🎣 BALIKÇILIK USTALIK SEVİYE {afterLv}! (+%{(afterLv - 1) * 5} balık pazarı primi!)");
            }

            SyncLegacyFishTotals(d);
            NeighborhoodReputation.AddReputation(spec.Rarity >= FishRarity.Epic ? 12 : 5,
                viaHarpoon ? (IsEn ? "Spearfishing" : "Zıpkın Avı") : (IsEn ? "Fishing" : "Balıkçılık"));
            SaveManager.Instance.Save();
            OnFishingDataChanged?.Invoke();
            return catchVal;
        }

        public static void SyncLegacyFishTotals(SaveData d)
        {
            if (d == null) return;
            EnsureArrays(d);
            EnsureStock(d);
            d.invFishCount = GetCoolerFishCount();
            d.invFishTotalValue = GetCoolerTotalValue();
        }

        public static int GetCoolerFishCount()
        {
            SaveData d = Data;
            if (d == null) return 0;
            EnsureArrays(d);
            int sum = 0;
            for (int i = 0; i < SpeciesCount; i++) sum += d.fishSpeciesCounts[i];
            return sum;
        }

        public static int GetCoolerTotalValue()
        {
            SaveData d = Data;
            if (d == null) return 0;
            EnsureArrays(d);
            int sum = 0;
            for (int i = 0; i < SpeciesCount; i++)
                if (d.fishSpeciesCounts[i] > 0) sum += QuoteSpecies(i, d.fishSpeciesCounts[i]);
            return sum;
        }

        public static int SellSingleSpecies(int speciesIdx, int requestedQty, Vector3 fxPos)
        {
            SaveData d = Data;
            EnsureArrays(d);
            if (d == null || speciesIdx < 0 || speciesIdx >= SpeciesCount || requestedQty <= 0) return 0;

            int have = d.fishSpeciesCounts[speciesIdx];
            int qty = Mathf.Min(have, requestedQty);
            if (qty <= 0) return 0;

            int earned = RemoveStock(speciesIdx, qty);
            earned = Mathf.RoundToInt(earned * NeighborhoodReputation.GetJobRewardMultiplier());
            d.fishTotalRevenue += earned;
            SyncLegacyFishTotals(d);

            SaveManager.Instance.AddMoney(earned);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(fxPos + Vector3.up * 1.2f, new Color(0.98f, 0.80f, 0.28f), count: 10, spread: 0.5f);

            if (PlayerModeController.Instance != null)
            {
                string nm = IsEn ? Catalog[speciesIdx].NameEn : Catalog[speciesIdx].NameTr;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🐟 Sold {qty}x {nm} at Fish Market for +{earned} ₺!"
                    : $"🐟 Balık Pazarı: {qty}x {nm} satıldı! (+{earned} ₺)");
            }
            OnFishingDataChanged?.Invoke();
            return earned;
        }

        public static int SellAllCoolerFish(Vector3 fxPos)
        {
            SaveData d = Data;
            EnsureArrays(d);
            if (d == null) return 0;
            int earned = 0;
            for (int i = 0; i < SpeciesCount; i++)
                earned += SellSingleSpecies(i, d.fishSpeciesCounts[i], fxPos);
            return earned;
        }

        // =====================================================================
        // GEAR UPGRADES (ROD, HARPOON, SCUBA, BAIT)
        // =====================================================================
        public static bool TryUpgradeRod(out string feedback)
        {
            SaveData d = Data; EnsureArrays(d); feedback = string.Empty;
            if (d == null) return false;
            int lv = RodLevel;
            if (lv >= 5) { feedback = IsEn ? "Fishing Rod is already MAX level!" : "Oltan zaten en üst seviyede!"; return false; }
            int cost = RodUpgradeCosts[lv];
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = IsEn ? $"Need {cost} ₺ for {RodNamesEn[lv]}." : $"{RodNamesTr[lv]} için {cost} ₺ gerekiyor.";
                return false;
            }
            d.fishingRodLevel = lv + 1;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            feedback = IsEn ? $"🎣 Upgraded to {RodNamesEn[lv]} (Lv.{lv + 1})!" : $"🎣 Yeni olta: {RodNamesTr[lv]} (Sv.{lv + 1})!";
            OnFishingDataChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeHarpoon(out string feedback)
        {
            SaveData d = Data; EnsureArrays(d); feedback = string.Empty;
            if (d == null) return false;
            int lv = HarpoonLevel;
            if (lv >= 4) { feedback = IsEn ? "Harpoon is already MAX level!" : "Zıpkının zaten en üst seviyede!"; return false; }
            int cost = HarpoonUpgradeCosts[lv];
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = IsEn ? $"Need {cost} ₺ for {HarpoonNamesEn[lv]}." : $"{HarpoonNamesTr[lv]} için {cost} ₺ gerekiyor.";
                return false;
            }
            d.harpoonLevel = lv + 1;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            feedback = IsEn ? $"🔱 Upgraded to {HarpoonNamesEn[lv]} ({HarpoonRanges[lv]:0}m range)!" : $"🔱 Yeni zıpkın: {HarpoonNamesTr[lv]} ({HarpoonRanges[lv]:0}m menzil)!";
            OnFishingDataChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeScuba(out string feedback)
        {
            SaveData d = Data; EnsureArrays(d); feedback = string.Empty;
            if (d == null) return false;
            int lv = ScubaLevel;
            if (lv >= 4) { feedback = IsEn ? "Scuba gear is already MAX level!" : "Dalgıç ekipmanın zaten en üst seviyede!"; return false; }
            int cost = ScubaUpgradeCosts[lv];
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = IsEn ? $"Need {cost} ₺ for {ScubaNamesEn[lv]}." : $"{ScubaNamesTr[lv]} için {cost} ₺ gerekiyor.";
                return false;
            }
            d.scubaTankLevel = lv + 1;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            feedback = IsEn ? $"🤿 Upgraded to {ScubaNamesEn[lv]} ({ScubaOxygenSecs[lv]:0}s O₂)!" : $"🤿 Yeni ekipman: {ScubaNamesTr[lv]} ({ScubaOxygenSecs[lv]:0} sn O₂)!";
            OnFishingDataChanged?.Invoke();
            return true;
        }

        public static bool TryBuySpecialTank(out string feedback)
        {
            SaveData d = Data; EnsureArrays(d); feedback = string.Empty;
            if (d == null) return false;
            if (d.diving == null) d.diving = new DivingSave();
            if (d.diving.specialTankOwned)
            {
                feedback = IsEn ? "You already own the Special 1-Hour Scuba Tank!" : "Özel 1 Saatlik Dalış Tüpü zaten sende!";
                return false;
            }
            if (!SaveManager.Instance.TrySpend(SpecialTankCost))
            {
                feedback = IsEn ? $"Need {SpecialTankCost} ₺ for the Special 1-Hour Scuba Tank." : $"Özel 1 Saatlik Dalış Tüpü için {SpecialTankCost} ₺ gerekiyor.";
                return false;
            }
            d.diving.specialTankOwned = true;
            d.ownsIapSimDivingScuba = true;
            SaveManager.Instance.Save();
            OurWorld.Diving.DiveSystem.Instance?.OnSpecialTankPurchased();
            if (Application.isPlaying) GameFeelAudio.PlayMilestoneFanfare();
            feedback = IsEn
                ? "🤿 Special Pro Scuba Tank equipped! You can now stay underwater for 1 full hour (60:00)!"
                : "🤿 Özel Dalış Tüpü alındı ve takıldı! Artık su altında tam 1 saat (60:00) kalabilirsin!";
            OnFishingDataChanged?.Invoke();
            return true;
        }

        public static bool TryBuyBait(int baitIdx, out string feedback)
        {
            SaveData d = Data; EnsureArrays(d); feedback = string.Empty;
            if (d == null || baitIdx <= 0 || baitIdx >= 4) return false;
            int cost = BaitPackCosts[baitIdx];
            int amt = BaitPackAmounts[baitIdx];
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = IsEn ? $"Need {cost} ₺ for {BaitNamesEn[baitIdx]} (x{amt})." : $"{BaitNamesTr[baitIdx]} (x{amt}) için {cost} ₺ gerekiyor.";
                return false;
            }
            d.baitCounts[baitIdx] += amt;
            d.selectedBaitIndex = baitIdx;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = IsEn ? $"🪱 Bought +{amt} {BaitNamesEn[baitIdx]} & equipped!" : $"🪱 +{amt} {BaitNamesTr[baitIdx]} alındı ve takıldı!";
            OnFishingDataChanged?.Invoke();
            return true;
        }

        public static string RarityLabel(FishRarity r, bool en) => r switch
        {
            FishRarity.Legendary => en ? "LEGENDARY" : "EFSANEVİ",
            FishRarity.Epic      => en ? "EPIC"      : "EPİK",
            FishRarity.Rare      => en ? "RARE"      : "NADİR",
            _                    => en ? "COMMON"    : "YAYGIN"
        };

        public static Color RarityColor(FishRarity r) => r switch
        {
            FishRarity.Legendary => new Color(0.99f, 0.80f, 0.22f, 1f),
            FishRarity.Epic      => new Color(0.76f, 0.44f, 0.98f, 1f),
            FishRarity.Rare      => new Color(0.24f, 0.78f, 0.98f, 1f),
            _                    => new Color(0.78f, 0.86f, 0.90f, 1f)
        };

        // =====================================================================
        // LIVE COASTAL RESTAURANT SPECIAL ORDER (+25% BONUS)
        // =====================================================================
        private static int _orderSpeciesIdx = -1;
        private static int _orderRequiredCount = 2;

        public static void GetActiveRestaurantOrder(out int speciesIdx, out int reqCount, out int rewardTl)
        {
            if (_orderSpeciesIdx < 0) RollNewRestaurantOrder();
            speciesIdx = _orderSpeciesIdx;
            reqCount = _orderRequiredCount;
            rewardTl = Mathf.RoundToInt(QuoteSpecies(speciesIdx, reqCount) * 1.25f);
        }

        private static void RollNewRestaurantOrder()
        {
            // Pick a common/rare/epic species depending on player's fishing mastery
            GetFishingLevelProgress(out int lv, out _, out _);
            int maxIdx = Mathf.Clamp(4 + lv * 2, 5, SpeciesCount);
            _orderSpeciesIdx = Random.Range(0, maxIdx);
            _orderRequiredCount = Catalog[_orderSpeciesIdx].Rarity >= FishRarity.Epic ? 1 : Random.Range(2, 4);
        }

        public static bool TryFulfillRestaurantOrder(out string feedback)
        {
            feedback = string.Empty;
            SaveData d = Data; EnsureArrays(d);
            if (d == null) return false;
            GetActiveRestaurantOrder(out int spIdx, out int req, out int reward);
            int owned = d.fishSpeciesCounts[spIdx];
            string nm = IsEn ? Catalog[spIdx].NameEn : Catalog[spIdx].NameTr;
            if (owned < req)
            {
                feedback = IsEn
                    ? $"Need {req}x {nm} for Restaurant Order (You have {owned})."
                    : $"Sahil Restoranı siparişi için {req}x {nm} lazım (Sende: {owned}).";
                return false;
            }
            reward = Mathf.RoundToInt(RemoveStock(spIdx, req) * 1.25f);
            d.fishingXp += 45;
            d.fishTotalRevenue += reward;
            SyncLegacyFishTotals(d);
            SaveManager.Instance?.AddMoney(reward);
            NeighborhoodReputation.AddReputation(12, IsEn ? "Seafood Chef Order" : "Balık Restoranı Siparişi");
            SaveManager.Instance?.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            feedback = IsEn
                ? $"🍽️ Delivered {req}x {nm} to Marina Restaurant! (+{reward} ₺ · +45 XP)"
                : $"🍽️ Sahil Restoranı'na {req}x {nm} teslim edildi! (+{reward} ₺ · +45 XP)";
            RollNewRestaurantOrder();
            OnFishingDataChanged?.Invoke();
            return true;
        }
    }
}
