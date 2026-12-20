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
    public static class FishingSimulationEconomy
    {
        public const int SpeciesCount = 14;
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
            new FishSpeciesSpec { Index = 6,  NameTr = "Dev Yayın Balığı",       NameEn = "Giant Catfish",        Rarity = FishRarity.Rare,      Habitat = FishHabitat.Lake,             BasePrice =  215, MinWeightKg = 4.5f, MaxWeightKg = 24.0f, ScaleCol = new Color(0.32f, 0.36f, 0.34f), FinCol = new Color(0.70f, 0.62f, 0.44f), SizeScale = 1.48f },
            new FishSpeciesSpec { Index = 7,  NameTr = "Kaya Ahtapotu",          NameEn = "Reef Octopus",         Rarity = FishRarity.Rare,      Habitat = FishHabitat.DeepOceanAndDive, BasePrice =  260, MinWeightKg = 1.8f, MaxWeightKg =  8.5f, ScaleCol = new Color(0.68f, 0.28f, 0.44f), FinCol = new Color(0.92f, 0.56f, 0.64f), SizeScale = 1.32f, DivePreferred = true },

            // Epic (8..11)
            new FishSpeciesSpec { Index = 8,  NameTr = "Göksu Lüferi",           NameEn = "Royal Bluefish",       Rarity = FishRarity.Epic,      Habitat = FishHabitat.StraitAndCoast,   BasePrice =  330, MinWeightKg = 1.4f, MaxWeightKg =  6.2f, ScaleCol = new Color(0.20f, 0.52f, 0.82f), FinCol = new Color(0.94f, 0.86f, 0.42f), SizeScale = 1.36f },
            new FishSpeciesSpec { Index = 9,  NameTr = "Kılıç Balığı",           NameEn = "Ocean Swordfish",      Rarity = FishRarity.Epic,      Habitat = FishHabitat.DeepOceanAndDive, BasePrice =  440, MinWeightKg = 18.0f,MaxWeightKg = 95.0f, ScaleCol = new Color(0.18f, 0.36f, 0.68f), FinCol = new Color(0.64f, 0.82f, 0.96f), SizeScale = 1.75f, DivePreferred = true },
            new FishSpeciesSpec { Index = 10, NameTr = "Dev Mercan İstakozu",    NameEn = "Giant Reef Lobster",   Rarity = FishRarity.Epic,      Habitat = FishHabitat.DeepOceanAndDive, BasePrice =  490, MinWeightKg = 2.2f, MaxWeightKg =  9.4f, ScaleCol = new Color(0.84f, 0.22f, 0.16f), FinCol = new Color(0.98f, 0.52f, 0.24f), SizeScale = 1.38f, DivePreferred = true },
            new FishSpeciesSpec { Index = 11, NameTr = "Kırmızı Orfoz",          NameEn = "Crimson Grouper",      Rarity = FishRarity.Epic,      Habitat = FishHabitat.DeepOceanAndDive, BasePrice =  560, MinWeightKg = 6.0f, MaxWeightKg = 32.0f, ScaleCol = new Color(0.86f, 0.28f, 0.22f), FinCol = new Color(0.98f, 0.72f, 0.26f), SizeScale = 1.62f, DivePreferred = true },

            // Legendary (12..13)
            new FishSpeciesSpec { Index = 12, NameTr = "Efsanevi Altın Sazan",   NameEn = "Legendary Golden Koi", Rarity = FishRarity.Legendary, Habitat = FishHabitat.Lake,             BasePrice =  720, MinWeightKg = 3.5f, MaxWeightKg = 14.0f, ScaleCol = new Color(0.99f, 0.80f, 0.16f), FinCol = new Color(0.96f, 0.30f, 0.14f), SizeScale = 1.52f },
            new FishSpeciesSpec { Index = 13, NameTr = "Dev Mavi Orkinos",       NameEn = "Giant Bluefin Tuna",   Rarity = FishRarity.Legendary, Habitat = FishHabitat.DeepOceanAndDive, BasePrice = 1280, MinWeightKg = 45.0f,MaxWeightKg =220.0f, ScaleCol = new Color(0.10f, 0.28f, 0.64f), FinCol = new Color(0.98f, 0.84f, 0.24f), SizeScale = 2.05f, DivePreferred = true }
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
        public static int SelectedBait  => Data != null ? Mathf.Clamp(Data.selectedBaitIndex, 0, 3) : 0;
        public static float MaxOxygenSeconds => ScubaOxygenSecs[ScubaLevel - 1];
        public static float CurrentHarpoonRange => HarpoonRanges[HarpoonLevel - 1];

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
            return 1f + (lv - 1) * 0.05f;
        }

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
            DateTime.UtcNow.Ticks / (TimeSpan.TicksPerMinute * MarketCycleMinutes);

        public static double GetMarketSecondsRemaining()
        {
            long cycleTicks = TimeSpan.TicksPerMinute * MarketCycleMinutes;
            return (cycleTicks - (DateTime.UtcNow.Ticks % cycleTicks)) / (double)TimeSpan.TicksPerSecond;
        }

        public static int GetHotFishIndex()
        {
            long b = GetMarketBucket();
            return (int)(Math.Abs(b * 5 + 11) % SpeciesCount);
        }

        public static float GetMarketMultiplier(int speciesIdx)
        {
            if (speciesIdx == GetHotFishIndex()) return HotFishMultiplier;
            long b = GetMarketBucket();
            unchecked
            {
                uint h = (uint)(b * 2654435761L ^ (speciesIdx + 31) * 2246822519L);
                h ^= h >> 13;
                h *= 3266489917u;
                h ^= h >> 16;
                return Mathf.Lerp(0.85f, 1.45f, (h & 0xFFFFu) / 65535f);
            }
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
            // Higher rod/harpoon level + better bait dramatically boost Rare/Epic/Legendary odds!
            float luck = (gearLevel - 1) * 0.14f + baitTier * 0.16f;
            float roll = Random.value;
            FishRarity targetRarity;
            if (roll < Mathf.Clamp(0.03f + luck * 0.18f, 0.03f, 0.24f)) targetRarity = FishRarity.Legendary;
            else if (roll < Mathf.Clamp(0.14f + luck * 0.34f, 0.14f, 0.52f)) targetRarity = FishRarity.Epic;
            else if (roll < Mathf.Clamp(0.42f + luck * 0.35f, 0.42f, 0.82f)) targetRarity = FishRarity.Rare;
            else targetRarity = FishRarity.Common;

            // Gather matching species for habitat + rarity (fallback cleanly if none)
            int bestIdx = 0;
            int matches = 0;
            for (int i = 0; i < SpeciesCount; i++)
            {
                var sp = Catalog[i];
                bool habOk = habitat == FishHabitat.DeepOceanAndDive
                    ? (sp.Habitat == FishHabitat.DeepOceanAndDive || sp.Habitat == FishHabitat.StraitAndCoast)
                    : (sp.Habitat == habitat || sp.Rarity == FishRarity.Common);
                if (habOk && sp.Rarity == targetRarity)
                {
                    matches++;
                    if (Random.Range(0, matches) == 0) bestIdx = i;
                }
            }
            if (matches == 0)
            {
                for (int i = 0; i < SpeciesCount; i++)
                {
                    if (Catalog[i].Rarity <= targetRarity)
                    {
                        matches++;
                        if (Random.Range(0, matches) == 0) bestIdx = i;
                    }
                }
            }

            FishSpeciesSpec chosen = Catalog[bestIdx];
            float t = Mathf.Pow(Random.value, Mathf.Lerp(1.35f, 0.72f, Mathf.Clamp01(luck)));
            weightKg = Mathf.Round(Mathf.Lerp(chosen.MinWeightKg, chosen.MaxWeightKg, t) * 10f) / 10f;
            return chosen;
        }

        public static int RecordCatch(FishSpeciesSpec spec, float weightKg, bool viaHarpoon, out bool isNewRecord)
        {
            SaveData d = Data;
            EnsureArrays(d);
            isNewRecord = false;
            if (d == null) return spec.BasePrice;

            int idx = Mathf.Clamp(spec.Index, 0, SpeciesCount - 1);
            float weightRatio = Mathf.InverseLerp(spec.MinWeightKg, spec.MaxWeightKg, weightKg);
            int catchVal = Mathf.RoundToInt(spec.BasePrice * Mathf.Lerp(0.92f, 1.60f, weightRatio));

            d.fishSpeciesCounts[idx]++;
            if (weightKg > d.fishBestWeights[idx])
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
            int totalCount = 0;
            int totalVal = 0;
            for (int i = 0; i < SpeciesCount; i++)
            {
                int c = d.fishSpeciesCounts[i];
                if (c > 0)
                {
                    totalCount += c;
                    totalVal += c * GetLiveUnitPrice(i);
                }
            }
            d.invFishCount = totalCount;
            d.invFishTotalValue = totalVal;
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
                if (d.fishSpeciesCounts[i] > 0) sum += d.fishSpeciesCounts[i] * GetLiveUnitPrice(i);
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

            int unit = GetLiveUnitPrice(speciesIdx);
            int earned = Mathf.Max(5, Mathf.RoundToInt(unit * qty * NeighborhoodReputation.GetJobRewardMultiplier()));
            d.fishSpeciesCounts[speciesIdx] -= qty;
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
            int totalQty = GetCoolerFishCount();
            int baseVal = GetCoolerTotalValue();
            if (totalQty <= 0 || baseVal <= 0) return 0;

            int earned = Mathf.Max(5, Mathf.RoundToInt(baseVal * NeighborhoodReputation.GetJobRewardMultiplier()));
            for (int i = 0; i < SpeciesCount; i++) d.fishSpeciesCounts[i] = 0;
            d.fishTotalRevenue += earned;
            SyncLegacyFishTotals(d);

            SaveManager.Instance.AddMoney(earned);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(fxPos + Vector3.up * 1.3f, new Color(0.98f, 0.80f, 0.28f), count: 16, spread: 0.7f);

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🐟 Fish Market: Sold all {totalQty} fresh fish for +{earned} ₺!"
                    : $"🐟 Balık Pazarı: Tüm {totalQty} taze balık satıldı! (+{earned} ₺)");
            }
            OnFishingDataChanged?.Invoke();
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
        // LIVE COASTAL RESTAURANT SPECIAL ORDER (+55% BONUS)
        // =====================================================================
        private static int _orderSpeciesIdx = -1;
        private static int _orderRequiredCount = 2;

        public static void GetActiveRestaurantOrder(out int speciesIdx, out int reqCount, out int rewardTl)
        {
            if (_orderSpeciesIdx < 0) RollNewRestaurantOrder();
            speciesIdx = _orderSpeciesIdx;
            reqCount = _orderRequiredCount;
            rewardTl = Mathf.RoundToInt(GetLiveUnitPrice(speciesIdx) * reqCount * 1.55f);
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
            d.fishSpeciesCounts[spIdx] -= req;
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
