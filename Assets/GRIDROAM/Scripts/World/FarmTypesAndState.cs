using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    public enum FarmCropType
    {
        None = 0,
        Tomato = 1,
        Pepper = 2,
        Strawberry = 3,
        Sunflower = 4,
        Wheat = 5,
        Eggplant = 6
    }

    public enum FarmAnimalKind
    {
        Chicken = 0,
        Cow = 1,
        Sheep = 2
    }

    public struct FarmCropSpec
    {
        public FarmCropType Type;
        public string NameTr;
        public string NameEn;
        public int SeedCost;
        public int SellPrice;
        public float GrowSeconds;
        public Color FruitColor;
    }

    /// <summary>
    /// Central Phase 1 Farming & Livestock economy manager:
    /// Handles seed selection, crop & animal harvest inventory, farm upgrades (extra animals & auto-sprinkler),
    /// market selling (both at the Village Farm Stand and Selman Bakkal), and SaveData persistence.
    /// </summary>
    public static class FarmEconomyManager
    {
        public const int EggSellPrice = 32;
        public const int MilkSellPrice = 65;
        public const int WoolSellPrice = 75;

        public const int ExtraChickenCost = 120;
        public const int ExtraSheepCost = 200;
        public const int ExtraCowCost = 320;
        public const int AutoSprinklerCost = 350;
        public const int FertilizerPackCost = 45;
        public const int FertilizerPackAmount = 3;
        public const int AnimalFeedPackCost = 40;
        public const int AnimalFeedPackAmount = 4;
        public const float HotDemandMultiplier = 1.45f;
        public const int MaxFarmLevel = 10;

        public const int MaxExtraChickens = 5;
        public const int MaxExtraSheep = 4;
        public const int MaxExtraCows = 3;

        public static readonly FarmCropSpec[] Crops =
        {
            new FarmCropSpec
            {
                Type = FarmCropType.Tomato,
                NameTr = "Domates",
                NameEn = "Tomato",
                SeedCost = 10,
                SellPrice = 55,
                GrowSeconds = 180f,
                FruitColor = new Color(0.92f, 0.18f, 0.14f)
            },
            new FarmCropSpec
            {
                Type = FarmCropType.Pepper,
                NameTr = "Biber",
                NameEn = "Pepper",
                SeedCost = 15,
                SellPrice = 75,
                GrowSeconds = 300f,
                FruitColor = new Color(0.24f, 0.78f, 0.22f)
            },
            new FarmCropSpec
            {
                Type = FarmCropType.Strawberry,
                NameTr = "Çilek",
                NameEn = "Strawberry",
                SeedCost = 25,
                SellPrice = 120,
                GrowSeconds = 600f,
                FruitColor = new Color(0.95f, 0.16f, 0.36f)
            },
            new FarmCropSpec
            {
                Type = FarmCropType.Sunflower,
                NameTr = "Ayçiçeği",
                NameEn = "Sunflower",
                SeedCost = 35,
                SellPrice = 190,
                GrowSeconds = 1200f,
                FruitColor = new Color(0.99f, 0.80f, 0.14f)
            },
            new FarmCropSpec
            {
                Type = FarmCropType.Wheat,
                NameTr = "Buğday",
                NameEn = "Wheat",
                SeedCost = 8,
                SellPrice = 38,
                GrowSeconds = 90f,
                FruitColor = new Color(0.92f, 0.76f, 0.30f)
            },
            new FarmCropSpec
            {
                Type = FarmCropType.Eggplant,
                NameTr = "Patlıcan",
                NameEn = "Eggplant",
                SeedCost = 20,
                SellPrice = 105,
                GrowSeconds = 420f,
                FruitColor = new Color(0.38f, 0.14f, 0.48f)
            }
        };

        public static event Action OnFarmDataChanged;

        /// <summary>Lets the production & order managers notify farm UI/world listeners.</summary>
        public static void RaiseFarmDataChanged() => OnFarmDataChanged?.Invoke();

        /// <summary>"3 dk" / "1 sa 20 dk" style duration label.</summary>
        public static string FormatDuration(double seconds, bool en)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt((float)seconds));
            if (s < 60) return en ? $"{s}s" : $"{s} sn";
            int m = s / 60;
            int sec = s % 60;
            if (m < 60) return sec > 0 && m < 10 ? (en ? $"{m}m {sec}s" : $"{m} dk {sec} sn") : (en ? $"{m} min" : $"{m} dk");
            int h = m / 60;
            m %= 60;
            return en ? $"{h}h {m}m" : $"{h} sa {m} dk";
        }
        public static event Action<FarmAnimalKind> OnExtraAnimalPurchased;
        public static event Action OnAutoSprinklerUnlocked;

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        public static SaveData Data => SaveManager.Instance != null ? SaveManager.Instance.Data : null;

        public static int SelectedSeedIndex
        {
            get => Data != null ? Mathf.Clamp(Data.selectedSeedIndex, 0, Crops.Length - 1) : 0;
            set
            {
                if (Data != null)
                {
                    Data.selectedSeedIndex = Mathf.Clamp(value, 0, Crops.Length - 1);
                    SaveManager.Instance.Save();
                }
                OnFarmDataChanged?.Invoke();
            }
        }

        public static FarmCropSpec SelectedCropSpec => Crops[SelectedSeedIndex];

        public static FarmCropSpec GetCropSpec(FarmCropType type)
        {
            for (int i = 0; i < Crops.Length; i++)
            {
                if (Crops[i].Type == type) return Crops[i];
            }
            return Crops[0];
        }

        public static string GetCropName(FarmCropType type)
        {
            FarmCropSpec spec = GetCropSpec(type);
            return IsEn ? spec.NameEn : spec.NameTr;
        }

        public static FarmPlotSaveEntry GetOrCreatePlotEntry(string plotId)
        {
            SaveData d = Data;
            if (d == null)
            {
                return new FarmPlotSaveEntry { plotId = plotId };
            }
            if (d.farmPlots == null) d.farmPlots = new List<FarmPlotSaveEntry>();

            for (int i = 0; i < d.farmPlots.Count; i++)
            {
                if (d.farmPlots[i] != null && d.farmPlots[i].plotId == plotId)
                {
                    return d.farmPlots[i];
                }
            }

            FarmPlotSaveEntry created = new FarmPlotSaveEntry { plotId = plotId };
            d.farmPlots.Add(created);
            return created;
        }

        public static int GetFarmLevel()
        {
            int xp = Data != null ? Mathf.Max(0, Data.farmXp) : 0;
            // Smooth curve: Lv2=100, Lv3=250, Lv4=450, Lv5=700 ... Lv10=2700
            int lv = 1;
            int needed = 100;
            while (lv < MaxFarmLevel && xp >= needed)
            {
                xp -= needed;
                lv++;
                needed += 50;
            }
            return lv;
        }

        public static void GetFarmLevelProgress(out int level, out int currentXpInLevel, out int neededForNext)
        {
            int xp = Data != null ? Mathf.Max(0, Data.farmXp) : 0;
            level = 1;
            neededForNext = 100;
            while (level < MaxFarmLevel && xp >= neededForNext)
            {
                xp -= neededForNext;
                level++;
                neededForNext += 50;
            }
            currentXpInLevel = level >= MaxFarmLevel ? neededForNext : xp;
        }

        public static float GetFarmPriceMultiplier()
        {
            return 1f + (GetFarmLevel() - 1) * 0.05f;
        }

        public static float GetGoldenHarvestChance(bool isFertilized)
        {
            int lv = GetFarmLevel();
            float baseChance = isFertilized ? 0.55f : 0.12f;
            return Mathf.Clamp(baseChance + (lv - 1) * (isFertilized ? 0.03f : 0.02f), 0.12f, 0.85f);
        }

        public static void AddFarmXp(int xp)
        {
            SaveData d = Data;
            if (d == null || xp <= 0) return;
            int before = GetFarmLevel();
            d.farmXp += xp;
            int after = GetFarmLevel();
            if (after > before && PlayerModeController.Instance != null)
            {
                GameFeelAudio.PlayMilestoneFanfare();
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🌾 FARM MASTERY LEVEL {after}! (+{(after - 1) * 5}% farm sales & higher Golden Harvest!)"
                    : $"🌾 ÇİFTLİK USTALIK SEVİYE {after}! (+%{(after - 1) * 5} satış primi & daha yüksek Altın Hasat!)");
            }
        }

        /// <summary>Rotates every 15 real minutes so players have a dynamic hot-demand market item (+45% price).</summary>
        public static FarmItem GetHotDemandItem()
        {
            long bucket = DateTime.UtcNow.Ticks / (TimeSpan.TicksPerMinute * 15);
            FarmItem[] pool =
            {
                FarmItem.Tomato, FarmItem.Pepper, FarmItem.Strawberry, FarmItem.Sunflower,
                FarmItem.Wheat, FarmItem.Eggplant, FarmItem.Egg, FarmItem.Milk, FarmItem.Wool,
                FarmItem.Yogurt, FarmItem.Cheese, FarmItem.Butter, FarmItem.TomatoPaste,
                FarmItem.Jam, FarmItem.MenemenSauce, FarmItem.RoastedEggplant,
                FarmItem.Flour, FarmItem.SunflowerOil, FarmItem.WoolSweater, FarmItem.AnatolianRug
            };
            int idx = (int)(Math.Abs(bucket * 7 + 3) % pool.Length);
            return pool[idx];
        }

        public static int GetEffectiveSellPrice(FarmItem item)
        {
            int basePrice = FarmItems.SellPrice(item);
            if (item == GetHotDemandItem())
            {
                return Mathf.RoundToInt(basePrice * HotDemandMultiplier);
            }
            return basePrice;
        }

        public static void AddCropHarvest(FarmCropType crop, int amount = 1)
        {
            SaveData d = Data;
            if (d == null || amount <= 0) return;

            switch (crop)
            {
                case FarmCropType.Tomato: d.invTomatoes += amount; break;
                case FarmCropType.Pepper: d.invPeppers += amount; break;
                case FarmCropType.Strawberry: d.invStrawberries += amount; break;
                case FarmCropType.Sunflower: d.invSunflowers += amount; break;
                case FarmCropType.Wheat: d.invWheat += amount; break;
                case FarmCropType.Eggplant: d.invEggplants += amount; break;
            }
            d.totalCropsHarvested += amount;
            AddFarmXp(10 * amount);
            NeighborhoodReputation.AddReputation(4, IsEn ? "Farm Harvest" : "Bostan Hasadı");
            SaveManager.Instance.Save();
            OnFarmDataChanged?.Invoke();
        }

        public static void AddAnimalProduct(FarmAnimalKind kind, int amount = 1)
        {
            SaveData d = Data;
            if (d == null || amount <= 0) return;

            switch (kind)
            {
                case FarmAnimalKind.Chicken: d.invEggs += amount; break;
                case FarmAnimalKind.Cow: d.invMilk += amount; break;
                case FarmAnimalKind.Sheep: d.invWool += amount; break;
            }
            d.totalAnimalProductsCollected += amount;
            AddFarmXp(12 * amount);
            NeighborhoodReputation.AddReputation(kind == FarmAnimalKind.Chicken ? 4 : 6,
                IsEn ? "Farm Care" : "Çiftlik Üretimi");
            SaveManager.Instance.Save();
            OnFarmDataChanged?.Invoke();
        }

        public static int GetTotalProduceCount()
        {
            SaveData d = Data;
            if (d == null) return 0;
            int total = d.invFishCount;
            foreach (FarmItem item in FarmItems.AllSellableItems)
            {
                total += FarmItems.Count(d, item);
            }
            return total;
        }

        public static int GetTotalProduceValue()
        {
            SaveData d = Data;
            if (d == null) return 0;
            int total = d.invFishTotalValue;
            foreach (FarmItem item in FarmItems.AllSellableItems)
            {
                int c = FarmItems.Count(d, item);
                if (c > 0) total += c * GetEffectiveSellPrice(item);
            }
            return Mathf.RoundToInt(total * GetFarmPriceMultiplier());
        }

        public static void AddCaughtFish(string fishName, int sellValue)
        {
            SaveData d = Data;
            if (d == null || sellValue <= 0) return;
            d.invFishCount++;
            d.invFishTotalValue += sellValue;
            d.totalFishCaught++;
            if (string.IsNullOrEmpty(d.bestFishName) || sellValue > d.bestFishValue)
            {
                d.bestFishName = fishName;
                d.bestFishValue = sellValue;
            }
            SaveManager.Instance.Save();
            OnFarmDataChanged?.Invoke();
        }

        public static int SellAllProduce(Vector3 fxWorldPos, string locationLabel = null)
        {
            SaveData d = Data;
            if (d == null) return 0;

            int count = GetTotalProduceCount();
            int baseTotal = GetTotalProduceValue();
            if (count <= 0 || baseTotal <= 0)
            {
                if (PlayerModeController.Instance != null)
                {
                    PlayerModeController.Instance.RaiseStatusMessage(
                        IsEn
                            ? "No farm produce yet — harvest crops or collect eggs, milk & wool first!"
                            : "Satılacak çiftlik ürünün yok — önce bostandan hasat yap veya yumurta, süt, yün topla!");
                }
                return 0;
            }

            int earned = Mathf.RoundToInt(baseTotal * NeighborhoodReputation.GetJobRewardMultiplier());
            foreach (FarmItem item in FarmItems.AllSellableItems)
            {
                FarmItems.Add(d, item, -FarmItems.Count(d, item));
            }
            int fishValueSold = Mathf.RoundToInt(d.invFishTotalValue * GetFarmPriceMultiplier() * NeighborhoodReputation.GetJobRewardMultiplier());
            d.fishTotalRevenue += Mathf.Max(0, fishValueSold);
            d.invFishCount = 0;
            d.invFishTotalValue = 0;

            SaveManager.Instance.AddMoney(earned);
            NeighborhoodReputation.AddReputation(Mathf.Clamp(count * 3, 5, 25),
                IsEn ? "Farm Market Sale" : "Çiftlik Satışı");

            GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(fxWorldPos + Vector3.up * 1.3f, new Color(0.98f, 0.80f, 0.28f), count: 16, spread: 0.7f);

            if (PlayerModeController.Instance != null)
            {
                string loc = string.IsNullOrEmpty(locationLabel)
                    ? (IsEn ? "Farm Market" : "Köy Pazarı Tezgâhı")
                    : locationLabel;
                string msg = IsEn
                    ? $"{loc}: Sold {count} fresh farm items for +{earned} ₺!"
                    : $"{loc}: {count} taze çiftlik ürünü satıldı! (+{earned} ₺)";
                PlayerModeController.Instance.RaiseStatusMessage(msg);
            }

            OnFarmDataChanged?.Invoke();
            return earned;
        }

        public static bool TryBuyExtraAnimal(FarmAnimalKind kind, out string feedback)
        {
            SaveData d = Data;
            if (d == null)
            {
                feedback = string.Empty;
                return false;
            }

            int cost;
            int current;
            int max;
            string nameTr;
            string nameEn;

            switch (kind)
            {
                case FarmAnimalKind.Chicken:
                    cost = ExtraChickenCost; current = d.extraChickens; max = MaxExtraChickens;
                    nameTr = "Tavuk"; nameEn = "Chicken"; break;
                case FarmAnimalKind.Sheep:
                    cost = ExtraSheepCost; current = d.extraSheep; max = MaxExtraSheep;
                    nameTr = "Koyun"; nameEn = "Sheep"; break;
                default:
                    cost = ExtraCowCost; current = d.extraCows; max = MaxExtraCows;
                    nameTr = "İnek"; nameEn = "Cow"; break;
            }

            if (current >= max)
            {
                feedback = IsEn ? $"Maximum {nameEn} capacity reached!" : $"{nameTr} kapasitesi maksimuma ulaştı!";
                return false;
            }

            if (d.money < cost)
            {
                feedback = IsEn ? $"Need {cost} ₺ to buy a {nameEn}." : $"{nameTr} almak için {cost} ₺ gerekiyor.";
                return false;
            }

            SaveManager.Instance.TrySpend(cost);
            if (kind == FarmAnimalKind.Chicken) d.extraChickens++;
            else if (kind == FarmAnimalKind.Sheep) d.extraSheep++;
            else d.extraCows++;
            SaveManager.Instance.Save();

            GameFeelAudio.PlayCoinChime();
            feedback = IsEn ? $"New {nameEn} joined your farm!" : $"Çiftliğine yeni bir {nameTr} katıldı!";
            OnExtraAnimalPurchased?.Invoke(kind);
            OnFarmDataChanged?.Invoke();
            return true;
        }

        public static bool TryBuyAutoSprinkler(out string feedback)
        {
            SaveData d = Data;
            if (d == null)
            {
                feedback = string.Empty;
                return false;
            }

            if (d.hasAutoSprinkler)
            {
                feedback = IsEn ? "Auto-Sprinklers already active!" : "Otomatik Fıskiye Sulama zaten aktif!";
                return false;
            }

            if (d.money < AutoSprinklerCost)
            {
                feedback = IsEn ? $"Need {AutoSprinklerCost} ₺ for Auto-Sprinklers." : $"Otomatik Fıskiye için {AutoSprinklerCost} ₺ gerekiyor.";
                return false;
            }

            SaveManager.Instance.TrySpend(AutoSprinklerCost);
            d.hasAutoSprinkler = true;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();

            feedback = IsEn
                ? "Auto-Sprinklers installed! All garden & farm plots stay watered automatically."
                : "Otomatik Fıskiye kuruldu! Tüm bostan ve çiftlik tarlaları otomatik sulanıyor.";
            OnAutoSprinklerUnlocked?.Invoke();
            OnFarmDataChanged?.Invoke();
            return true;
        }

        public static bool TryBuyFertilizerPack(out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            if (!SaveManager.Instance.TrySpend(FertilizerPackCost))
            {
                feedback = IsEn
                    ? $"Need {FertilizerPackCost} ₺ for Organic Fertilizer (x{FertilizerPackAmount})."
                    : $"Organik Gübre (x{FertilizerPackAmount}) için {FertilizerPackCost} ₺ gerekiyor.";
                return false;
            }
            d.invFertilizer += FertilizerPackAmount;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = IsEn
                ? $"+{FertilizerPackAmount} Organic Fertilizer! Apply to planted plots for +55% speed & 2x Golden Harvest."
                : $"+{FertilizerPackAmount} Organik Gübre alındı! Ekili tarlaya uygula: +%55 hız ve 2x Altın Hasat!";
            OnFarmDataChanged?.Invoke();
            return true;
        }

        public static bool TryBuyAnimalFeedPack(out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            if (!SaveManager.Instance.TrySpend(AnimalFeedPackCost))
            {
                feedback = IsEn
                    ? $"Need {AnimalFeedPackCost} ₺ for Animal Feed (x{AnimalFeedPackAmount})."
                    : $"Hayvan Yemi (x{AnimalFeedPackAmount}) için {AnimalFeedPackCost} ₺ gerekiyor.";
                return false;
            }
            d.invAnimalFeed += AnimalFeedPackAmount;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = IsEn
                ? $"+{AnimalFeedPackAmount} Animal Feed! Feed livestock for 40% faster production & 2x harvest chance."
                : $"+{AnimalFeedPackAmount} Hayvan Yemi alındı! Hayvanları besle: %40 hızlı üretim ve 2x verim şansı!";
            OnFarmDataChanged?.Invoke();
            return true;
        }
    }
}
