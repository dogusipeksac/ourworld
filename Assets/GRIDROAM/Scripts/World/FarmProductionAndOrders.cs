using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using Random = UnityEngine.Random;

namespace OurWorld.World
{
    /// <summary>Every farm item that can sit in the basket, be processed or be ordered.</summary>
    public enum FarmItem
    {
        Tomato = 0,
        Pepper = 1,
        Strawberry = 2,
        Sunflower = 3,
        Egg = 4,
        Milk = 5,
        Wool = 6,
        Yogurt = 7,
        Cheese = 8,
        TomatoPaste = 9,
        Jam = 10,
        Wheat = 11,
        Eggplant = 12,
        Butter = 13,
        MenemenSauce = 14,
        RoastedEggplant = 15,
        Flour = 16,
        SunflowerOil = 17,
        WoolSweater = 18,
        AnatolianRug = 19,
        AnimalFeed = 20,
        Corn = 21,
        Watermelon = 22,
        Grape = 23,
        Olive = 24,
        OliveOil = 25,
        GrapeMolasses = 26
    }

    public enum FarmMachineKind
    {
        Dairy = 0,   // Mandıra
        Kettle = 1,  // Salça & Reçel Kazanı
        Mill = 2,    // Taş Değirmen & Yağhane
        Loom = 3     // Köy Dokuma Tezgahı
    }

    public struct FarmRecipe
    {
        public FarmItem Output;
        public int OutputCount;
        public FarmMachineKind Machine;
        public FarmItem Input;
        public int InputCount;
        public FarmItem Input2;
        public int Input2Count;
        public float Seconds;
    }

    /// <summary>Names, prices and inventory access for <see cref="FarmItem"/> (backed by SaveData inv* fields).</summary>
    public static class FarmItems
    {
        public const int YogurtSellPrice = 175;
        public const int CheeseSellPrice = 285;
        public const int ButterSellPrice = 260;
        public const int TomatoPasteSellPrice = 270;
        public const int JamSellPrice = 430;
        public const int MenemenSauceSellPrice = 340;
        public const int RoastedEggplantSellPrice = 370;
        public const int FlourSellPrice = 150;
        public const int SunflowerOilSellPrice = 460;
        public const int WoolSweaterSellPrice = 290;
        public const int AnatolianRugSellPrice = 680;
        public const int OliveOilSellPrice = 1050;
        public const int GrapeMolassesSellPrice = 780;

        /// <summary>All market-sellable farm items (excludes utility supplies like AnimalFeed).</summary>
        public static readonly FarmItem[] AllSellableItems =
        {
            FarmItem.Tomato, FarmItem.Pepper, FarmItem.Strawberry, FarmItem.Sunflower,
            FarmItem.Wheat, FarmItem.Eggplant,
            FarmItem.Corn, FarmItem.Watermelon, FarmItem.Grape, FarmItem.Olive,
            FarmItem.Egg, FarmItem.Milk, FarmItem.Wool,
            FarmItem.Yogurt, FarmItem.Cheese, FarmItem.Butter,
            FarmItem.TomatoPaste, FarmItem.Jam, FarmItem.MenemenSauce, FarmItem.RoastedEggplant,
            FarmItem.GrapeMolasses, FarmItem.Flour, FarmItem.SunflowerOil, FarmItem.OliveOil,
            FarmItem.WoolSweater, FarmItem.AnatolianRug
        };

        public static string Name(FarmItem item, bool en)
        {
            switch (item)
            {
                case FarmItem.Tomato: return en ? "Tomato" : "Domates";
                case FarmItem.Pepper: return en ? "Pepper" : "Biber";
                case FarmItem.Strawberry: return en ? "Strawberry" : "Çilek";
                case FarmItem.Sunflower: return en ? "Sunflower" : "Ayçiçeği";
                case FarmItem.Wheat: return en ? "Wheat" : "Buğday";
                case FarmItem.Eggplant: return en ? "Eggplant" : "Patlıcan";
                case FarmItem.Corn: return en ? "Corn" : "Mısır";
                case FarmItem.Watermelon: return en ? "Watermelon" : "Karpuz";
                case FarmItem.Grape: return en ? "Grapes" : "Üzüm";
                case FarmItem.Olive: return en ? "Olives" : "Zeytin";
                case FarmItem.OliveOil: return en ? "Extra Virgin Olive Oil" : "Sızma Zeytinyağı";
                case FarmItem.GrapeMolasses: return en ? "Grape Molasses" : "Üzüm Pekmezi";
                case FarmItem.Egg: return en ? "Egg" : "Yumurta";
                case FarmItem.Milk: return en ? "Milk" : "Süt";
                case FarmItem.Wool: return en ? "Wool" : "Yün";
                case FarmItem.Yogurt: return en ? "Yogurt" : "Yoğurt";
                case FarmItem.Cheese: return en ? "Cheese" : "Köy Peyniri";
                case FarmItem.Butter: return en ? "Churned Butter" : "Yayık Tereyağı";
                case FarmItem.TomatoPaste: return en ? "Tomato Paste" : "Salça";
                case FarmItem.Jam: return en ? "Strawberry Jam" : "Çilek Reçeli";
                case FarmItem.MenemenSauce: return en ? "Menemen Sauce" : "Menemen Sosu";
                case FarmItem.RoastedEggplant: return en ? "Roasted Eggplant" : "Köz Patlıcan";
                case FarmItem.Flour: return en ? "Stone Flour" : "Köy Unu";
                case FarmItem.SunflowerOil: return en ? "Sunflower Oil" : "Ayçiçek Yağı";
                case FarmItem.WoolSweater: return en ? "Wool Sweater" : "Yün Kazak";
                case FarmItem.AnatolianRug: return en ? "Anatolian Rug" : "Anadolu Kilimi";
                case FarmItem.AnimalFeed: return en ? "Animal Feed" : "Hayvan Yemi";
                default: return item.ToString();
            }
        }

        public static int SellPrice(FarmItem item)
        {
            switch (item)
            {
                case FarmItem.Tomato: return FarmEconomyManager.GetCropSpec(FarmCropType.Tomato).SellPrice;
                case FarmItem.Pepper: return FarmEconomyManager.GetCropSpec(FarmCropType.Pepper).SellPrice;
                case FarmItem.Strawberry: return FarmEconomyManager.GetCropSpec(FarmCropType.Strawberry).SellPrice;
                case FarmItem.Sunflower: return FarmEconomyManager.GetCropSpec(FarmCropType.Sunflower).SellPrice;
                case FarmItem.Wheat: return FarmEconomyManager.GetCropSpec(FarmCropType.Wheat).SellPrice;
                case FarmItem.Eggplant: return FarmEconomyManager.GetCropSpec(FarmCropType.Eggplant).SellPrice;
                case FarmItem.Corn: return FarmEconomyManager.GetCropSpec(FarmCropType.Corn).SellPrice;
                case FarmItem.Watermelon: return FarmEconomyManager.GetCropSpec(FarmCropType.Watermelon).SellPrice;
                case FarmItem.Grape: return FarmEconomyManager.GetCropSpec(FarmCropType.Grape).SellPrice;
                case FarmItem.Olive: return FarmEconomyManager.GetCropSpec(FarmCropType.Olive).SellPrice;
                case FarmItem.OliveOil: return OliveOilSellPrice;
                case FarmItem.GrapeMolasses: return GrapeMolassesSellPrice;
                case FarmItem.Egg: return FarmEconomyManager.EggSellPrice;
                case FarmItem.Milk: return FarmEconomyManager.MilkSellPrice;
                case FarmItem.Wool: return FarmEconomyManager.WoolSellPrice;
                case FarmItem.Yogurt: return YogurtSellPrice;
                case FarmItem.Cheese: return CheeseSellPrice;
                case FarmItem.Butter: return ButterSellPrice;
                case FarmItem.TomatoPaste: return TomatoPasteSellPrice;
                case FarmItem.Jam: return JamSellPrice;
                case FarmItem.MenemenSauce: return MenemenSauceSellPrice;
                case FarmItem.RoastedEggplant: return RoastedEggplantSellPrice;
                case FarmItem.Flour: return FlourSellPrice;
                case FarmItem.SunflowerOil: return SunflowerOilSellPrice;
                case FarmItem.WoolSweater: return WoolSweaterSellPrice;
                case FarmItem.AnatolianRug: return AnatolianRugSellPrice;
                case FarmItem.AnimalFeed: return 15;
                default: return 0;
            }
        }

        public static bool IsProcessed(FarmItem item) =>
            item == FarmItem.Yogurt || item == FarmItem.Cheese || item == FarmItem.Butter ||
            item == FarmItem.TomatoPaste || item == FarmItem.Jam || item == FarmItem.MenemenSauce ||
            item == FarmItem.RoastedEggplant || item == FarmItem.Flour || item == FarmItem.SunflowerOil ||
            item == FarmItem.WoolSweater || item == FarmItem.AnatolianRug ||
            item == FarmItem.OliveOil || item == FarmItem.GrapeMolasses;

        public static int Count(SaveData d, FarmItem item)
        {
            if (d == null) return 0;
            switch (item)
            {
                case FarmItem.Tomato: return d.invTomatoes;
                case FarmItem.Pepper: return d.invPeppers;
                case FarmItem.Strawberry: return d.invStrawberries;
                case FarmItem.Sunflower: return d.invSunflowers;
                case FarmItem.Wheat: return d.invWheat;
                case FarmItem.Eggplant: return d.invEggplants;
                case FarmItem.Corn: return d.invCorn;
                case FarmItem.Watermelon: return d.invWatermelons;
                case FarmItem.Grape: return d.invGrapes;
                case FarmItem.Olive: return d.invOlives;
                case FarmItem.OliveOil: return d.invOliveOil;
                case FarmItem.GrapeMolasses: return d.invGrapeMolasses;
                case FarmItem.Egg: return d.invEggs;
                case FarmItem.Milk: return d.invMilk;
                case FarmItem.Wool: return d.invWool;
                case FarmItem.Yogurt: return d.invYogurt;
                case FarmItem.Cheese: return d.invCheese;
                case FarmItem.Butter: return d.invButter;
                case FarmItem.TomatoPaste: return d.invTomatoPaste;
                case FarmItem.Jam: return d.invJam;
                case FarmItem.MenemenSauce: return d.invMenemenSauce;
                case FarmItem.RoastedEggplant: return d.invRoastedEggplant;
                case FarmItem.Flour: return d.invFlour;
                case FarmItem.SunflowerOil: return d.invSunflowerOil;
                case FarmItem.WoolSweater: return d.invWoolSweater;
                case FarmItem.AnatolianRug: return d.invAnatolianRug;
                case FarmItem.AnimalFeed: return d.invAnimalFeed;
                default: return 0;
            }
        }

        /// <summary>Adds (or removes with a negative delta) without saving; clamps at zero.</summary>
        public static void Add(SaveData d, FarmItem item, int delta)
        {
            if (d == null || delta == 0) return;
            if (delta < 0)
            {
                FarmEconomyManager.EnsureGradeArray(d);
                int have = Count(d, item);
                d.farmGradeValue[(int)item] *= have > 0 ? Mathf.Clamp01((have + delta) / (float)have) : 0f;
            }
            switch (item)
            {
                case FarmItem.Tomato: d.invTomatoes = Mathf.Max(0, d.invTomatoes + delta); break;
                case FarmItem.Pepper: d.invPeppers = Mathf.Max(0, d.invPeppers + delta); break;
                case FarmItem.Strawberry: d.invStrawberries = Mathf.Max(0, d.invStrawberries + delta); break;
                case FarmItem.Sunflower: d.invSunflowers = Mathf.Max(0, d.invSunflowers + delta); break;
                case FarmItem.Wheat: d.invWheat = Mathf.Max(0, d.invWheat + delta); break;
                case FarmItem.Eggplant: d.invEggplants = Mathf.Max(0, d.invEggplants + delta); break;
                case FarmItem.Corn: d.invCorn = Mathf.Max(0, d.invCorn + delta); break;
                case FarmItem.Watermelon: d.invWatermelons = Mathf.Max(0, d.invWatermelons + delta); break;
                case FarmItem.Grape: d.invGrapes = Mathf.Max(0, d.invGrapes + delta); break;
                case FarmItem.Olive: d.invOlives = Mathf.Max(0, d.invOlives + delta); break;
                case FarmItem.OliveOil: d.invOliveOil = Mathf.Max(0, d.invOliveOil + delta); break;
                case FarmItem.GrapeMolasses: d.invGrapeMolasses = Mathf.Max(0, d.invGrapeMolasses + delta); break;
                case FarmItem.Egg: d.invEggs = Mathf.Max(0, d.invEggs + delta); break;
                case FarmItem.Milk: d.invMilk = Mathf.Max(0, d.invMilk + delta); break;
                case FarmItem.Wool: d.invWool = Mathf.Max(0, d.invWool + delta); break;
                case FarmItem.Yogurt: d.invYogurt = Mathf.Max(0, d.invYogurt + delta); break;
                case FarmItem.Cheese: d.invCheese = Mathf.Max(0, d.invCheese + delta); break;
                case FarmItem.Butter: d.invButter = Mathf.Max(0, d.invButter + delta); break;
                case FarmItem.TomatoPaste: d.invTomatoPaste = Mathf.Max(0, d.invTomatoPaste + delta); break;
                case FarmItem.Jam: d.invJam = Mathf.Max(0, d.invJam + delta); break;
                case FarmItem.MenemenSauce: d.invMenemenSauce = Mathf.Max(0, d.invMenemenSauce + delta); break;
                case FarmItem.RoastedEggplant: d.invRoastedEggplant = Mathf.Max(0, d.invRoastedEggplant + delta); break;
                case FarmItem.Flour: d.invFlour = Mathf.Max(0, d.invFlour + delta); break;
                case FarmItem.SunflowerOil: d.invSunflowerOil = Mathf.Max(0, d.invSunflowerOil + delta); break;
                case FarmItem.WoolSweater: d.invWoolSweater = Mathf.Max(0, d.invWoolSweater + delta); break;
                case FarmItem.AnatolianRug: d.invAnatolianRug = Mathf.Max(0, d.invAnatolianRug + delta); break;
                case FarmItem.AnimalFeed: d.invAnimalFeed = Mathf.Max(0, d.invAnimalFeed + delta); break;
            }
        }
    }

    /// <summary>Wall-clock helpers: production and orders keep running while the game is closed.</summary>
    public static class FarmClock
    {
        public static long Now => (long)(FarmRealism.Hour * 60d * TimeSpan.TicksPerSecond);
        public static double SecondsUntil(long utcTicks) => (utcTicks - Now) / (double)TimeSpan.TicksPerSecond;
        public static long InSeconds(double seconds) => Now + (long)(seconds * TimeSpan.TicksPerSecond);
    }

    /// <summary>
    /// Processing workshop: 4 upgradeable machines (Lv 1–3) with 12 single- and multi-ingredient artisan recipes.
    /// - Mandıra (Dairy): Yogurt, Cheese, Churned Butter
    /// - Salça & Reçel Kazanı (Kettle): Tomato Paste, Strawberry Jam, Menemen Sauce, Roasted Eggplant
    /// - Taş Değirmen & Yağhane (Mill): Stone Flour, Cold-Pressed Sunflower Oil, Organic Animal Feed (x3)
    /// - Köy Dokuma Tezgahı (Loom): Wool Sweater, Handwoven Anatolian Rug
    /// </summary>
    public static class FarmProductionManager
    {
        public const int QueueCapacity = 3;
        public const int MaxMachineLevel = 3;
        public const int DairyMachineCost = 450;
        public const int KettleMachineCost = 350;
        public const int MillMachineCost = 520;
        public const int LoomMachineCost = 600;

        public static readonly FarmRecipe[] Recipes =
        {
            // Mandıra (Dairy)
            new FarmRecipe { Output = FarmItem.Yogurt, OutputCount = 1, Machine = FarmMachineKind.Dairy, Input = FarmItem.Milk, InputCount = 2, Seconds = 120f },
            new FarmRecipe { Output = FarmItem.Cheese, OutputCount = 1, Machine = FarmMachineKind.Dairy, Input = FarmItem.Milk, InputCount = 3, Seconds = 280f },
            new FarmRecipe { Output = FarmItem.Butter, OutputCount = 1, Machine = FarmMachineKind.Dairy, Input = FarmItem.Milk, InputCount = 2, Input2 = FarmItem.Egg, Input2Count = 1, Seconds = 200f },

            // Salça & Reçel Kazanı (Kettle)
            new FarmRecipe { Output = FarmItem.TomatoPaste, OutputCount = 1, Machine = FarmMachineKind.Kettle, Input = FarmItem.Tomato, InputCount = 4, Seconds = 180f },
            new FarmRecipe { Output = FarmItem.Jam, OutputCount = 1, Machine = FarmMachineKind.Kettle, Input = FarmItem.Strawberry, InputCount = 3, Seconds = 240f },
            new FarmRecipe { Output = FarmItem.MenemenSauce, OutputCount = 1, Machine = FarmMachineKind.Kettle, Input = FarmItem.Tomato, InputCount = 2, Input2 = FarmItem.Pepper, Input2Count = 2, Seconds = 210f },
            new FarmRecipe { Output = FarmItem.RoastedEggplant, OutputCount = 1, Machine = FarmMachineKind.Kettle, Input = FarmItem.Eggplant, InputCount = 2, Input2 = FarmItem.Pepper, Input2Count = 1, Seconds = 240f },
            new FarmRecipe { Output = FarmItem.GrapeMolasses, OutputCount = 1, Machine = FarmMachineKind.Kettle, Input = FarmItem.Grape, InputCount = 2, Seconds = 270f },

            // Taş Değirmen & Yağhane (Mill & Oil Press)
            new FarmRecipe { Output = FarmItem.Flour, OutputCount = 1, Machine = FarmMachineKind.Mill, Input = FarmItem.Wheat, InputCount = 3, Seconds = 95f },
            new FarmRecipe { Output = FarmItem.SunflowerOil, OutputCount = 1, Machine = FarmMachineKind.Mill, Input = FarmItem.Sunflower, InputCount = 2, Seconds = 260f },
            new FarmRecipe { Output = FarmItem.OliveOil, OutputCount = 1, Machine = FarmMachineKind.Mill, Input = FarmItem.Olive, InputCount = 2, Seconds = 320f },
            new FarmRecipe { Output = FarmItem.AnimalFeed, OutputCount = 3, Machine = FarmMachineKind.Mill, Input = FarmItem.Wheat, InputCount = 2, Input2 = FarmItem.Sunflower, Input2Count = 1, Seconds = 75f },

            // Köy Dokuma Tezgahı (Weaving Loom)
            new FarmRecipe { Output = FarmItem.WoolSweater, OutputCount = 1, Machine = FarmMachineKind.Loom, Input = FarmItem.Wool, InputCount = 2, Seconds = 210f },
            new FarmRecipe { Output = FarmItem.AnatolianRug, OutputCount = 1, Machine = FarmMachineKind.Loom, Input = FarmItem.Wool, InputCount = 4, Input2 = FarmItem.Sunflower, Input2Count = 1, Seconds = 360f },
        };

        private static SaveData Data => FarmEconomyManager.Data;
        private static bool IsEn => LocalizationService.IsEnglish;

        public static string MachineName(FarmMachineKind m, bool en)
        {
            switch (m)
            {
                case FarmMachineKind.Dairy: return en ? "Dairy" : "Mandıra";
                case FarmMachineKind.Kettle: return en ? "Paste & Jam Kettle" : "Salça & Reçel Kazanı";
                case FarmMachineKind.Mill: return en ? "Stone Mill & Oil Press" : "Taş Değirmen & Yağhane";
                case FarmMachineKind.Loom: return en ? "Village Weaving Loom" : "Köy Dokuma Tezgahı";
                default: return m.ToString();
            }
        }

        public static int MachineCost(FarmMachineKind m)
        {
            switch (m)
            {
                case FarmMachineKind.Dairy: return DairyMachineCost;
                case FarmMachineKind.Kettle: return KettleMachineCost;
                case FarmMachineKind.Mill: return MillMachineCost;
                case FarmMachineKind.Loom: return LoomMachineCost;
                default: return 400;
            }
        }

        public static bool IsOwned(FarmMachineKind m)
        {
            SaveData d = Data;
            if (d == null) return false;
            switch (m)
            {
                case FarmMachineKind.Dairy: return d.hasDairyMachine;
                case FarmMachineKind.Kettle: return d.hasKettleMachine;
                case FarmMachineKind.Mill: return d.hasMillMachine;
                case FarmMachineKind.Loom: return d.hasLoomMachine;
                default: return false;
            }
        }

        public static int GetMachineLevel(FarmMachineKind m)
        {
            SaveData d = Data;
            if (d == null) return 1;
            int raw;
            switch (m)
            {
                case FarmMachineKind.Dairy: raw = d.dairyMachineLevel; break;
                case FarmMachineKind.Kettle: raw = d.kettleMachineLevel; break;
                case FarmMachineKind.Mill: raw = d.millMachineLevel; break;
                case FarmMachineKind.Loom: raw = d.loomMachineLevel; break;
                default: raw = 1; break;
            }
            return Mathf.Clamp(raw <= 0 ? 1 : raw, 1, MaxMachineLevel);
        }

        public static int GetQueueCapacity(FarmMachineKind m) => QueueCapacity + (GetMachineLevel(m) - 1);

        public static float GetSpeedMultiplier(FarmMachineKind m)
        {
            int lv = GetMachineLevel(m);
            return lv == 1 ? 1.0f : (lv == 2 ? 1.35f : 1.75f);
        }

        public static float GetBonusYieldChance(FarmMachineKind m)
        {
            int lv = GetMachineLevel(m);
            return lv == 1 ? 0f : (lv == 2 ? 0.12f : 0.25f);
        }

        public static int GetUpgradeCost(FarmMachineKind m)
        {
            int lv = GetMachineLevel(m);
            return lv == 1 ? 450 : (lv == 2 ? 900 : 0);
        }

        public static bool TryUpgradeMachine(FarmMachineKind m, out string feedback)
        {
            SaveData d = Data;
            bool en = IsEn;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            string name = MachineName(m, en);
            if (!IsOwned(m))
            {
                feedback = en ? $"Set up {name} first." : $"Önce {name} kurulmalı.";
                return false;
            }
            int lv = GetMachineLevel(m);
            if (lv >= MaxMachineLevel)
            {
                feedback = en ? $"{name} is already Max Level!" : $"{name} zaten Maksimum Seviye!";
                return false;
            }
            int cost = GetUpgradeCost(m);
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = en ? $"Need {cost} ₺ to upgrade {name} to Lv.{lv + 1}." : $"{name} Sv.{lv + 1} için {cost} ₺ gerekiyor.";
                return false;
            }
            int next = lv + 1;
            switch (m)
            {
                case FarmMachineKind.Dairy: d.dairyMachineLevel = next; break;
                case FarmMachineKind.Kettle: d.kettleMachineLevel = next; break;
                case FarmMachineKind.Mill: d.millMachineLevel = next; break;
                case FarmMachineKind.Loom: d.loomMachineLevel = next; break;
            }
            FarmEconomyManager.AddFarmXp(45);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            feedback = en
                ? $"{name} upgraded to Lv.{next}! Faster speed, +{next - 1} queue & bonus yield!"
                : $"{name} Sv.{next} oldu! Daha hızlı üretim, daha geniş sıra ve bonus çift ürün!";
            FarmEconomyManager.RaiseFarmDataChanged();
            return true;
        }

        public static bool TryGetRecipe(FarmItem output, out FarmRecipe recipe)
        {
            for (int i = 0; i < Recipes.Length; i++)
            {
                if (Recipes[i].Output == output) { recipe = Recipes[i]; return true; }
            }
            recipe = default;
            return false;
        }

        public static void RecipesFor(FarmMachineKind m, List<FarmRecipe> into)
        {
            into.Clear();
            for (int i = 0; i < Recipes.Length; i++) if (Recipes[i].Machine == m) into.Add(Recipes[i]);
        }

        /// <summary>Jobs of this machine ordered by finish time (finished-but-uncollected first).</summary>
        public static List<FarmMachineJobSaveEntry> JobsOf(FarmMachineKind m)
        {
            var list = new List<FarmMachineJobSaveEntry>();
            SaveData d = Data;
            if (d?.farmMachineJobs == null) return list;
            for (int i = 0; i < d.farmMachineJobs.Count; i++)
            {
                FarmMachineJobSaveEntry j = d.farmMachineJobs[i];
                if (j != null && j.machine == (int)m) list.Add(j);
            }
            for (int i = 0; i < list.Count; i++)
                if (list[i].finishUtc > 100000000000000000L)
                    list[i].finishUtc = FarmClock.InSeconds(Math.Max(0, Math.Min(3600, (list[i].finishUtc - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond)));
            list.Sort((a, b) => a.finishUtc.CompareTo(b.finishUtc));
            return list;
        }

        public static int ReadyCount(FarmMachineKind m)
        {
            long now = FarmClock.Now;
            int n = 0;
            List<FarmMachineJobSaveEntry> jobs = JobsOf(m);
            for (int i = 0; i < jobs.Count; i++) if (jobs[i].finishUtc <= now) n++;
            return n;
        }

        public static bool TryBuyMachine(FarmMachineKind m, out string feedback)
        {
            SaveData d = Data;
            bool en = IsEn;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            string name = MachineName(m, en);
            if (IsOwned(m))
            {
                feedback = en ? $"{name} is already set up." : $"{name} zaten kurulu.";
                return false;
            }
            int cost = MachineCost(m);
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = en ? $"Need {cost} ₺ to set up the {name}." : $"{name} kurmak için {cost} ₺ gerekiyor.";
                return false;
            }
            switch (m)
            {
                case FarmMachineKind.Dairy: d.hasDairyMachine = true; d.dairyMachineLevel = 1; break;
                case FarmMachineKind.Kettle: d.hasKettleMachine = true; d.kettleMachineLevel = 1; break;
                case FarmMachineKind.Mill: d.hasMillMachine = true; d.millMachineLevel = 1; break;
                case FarmMachineKind.Loom: d.hasLoomMachine = true; d.loomMachineLevel = 1; break;
            }
            FarmEconomyManager.AddFarmXp(40);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = en ? $"{name} set up! Turn your harvest into artisan goods." : $"{name} kuruldu! Ürünlerini artık değerli zanaat mallarına dönüştürebilirsin.";
            FarmEconomyManager.RaiseFarmDataChanged();
            return true;
        }

        public static bool CanCraftRecipe(SaveData d, FarmRecipe r)
        {
            if (d == null) return false;
            if (FarmItems.Count(d, r.Input) < r.InputCount) return false;
            if (r.Input2Count > 0 && FarmItems.Count(d, r.Input2) < r.Input2Count) return false;
            return true;
        }

        public static bool TryStart(FarmItem output, out string feedback)
        {
            SaveData d = Data;
            bool en = IsEn;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null || !TryGetRecipe(output, out FarmRecipe r)) return false;

            string machineName = MachineName(r.Machine, en);
            string outName = FarmItems.Name(output, en);
            if (!IsOwned(r.Machine))
            {
                feedback = en ? $"Set up the {machineName} first." : $"Önce {machineName} kurulmalı.";
                return false;
            }
            int cap = GetQueueCapacity(r.Machine);
            List<FarmMachineJobSaveEntry> jobs = JobsOf(r.Machine);
            if (jobs.Count >= cap)
            {
                feedback = en ? $"{machineName} queue is full ({cap}). Collect finished goods first." : $"{machineName} sırası dolu ({cap}). Önce bitenleri topla.";
                return false;
            }
            int have1 = FarmItems.Count(d, r.Input);
            if (have1 < r.InputCount)
            {
                string inName = FarmItems.Name(r.Input, en);
                feedback = en ? $"{outName} needs {r.InputCount} {inName} (you have {have1})." : $"{outName} için {r.InputCount} {inName} gerekiyor (sende {have1} var).";
                return false;
            }
            if (r.Input2Count > 0)
            {
                int have2 = FarmItems.Count(d, r.Input2);
                if (have2 < r.Input2Count)
                {
                    string in2Name = FarmItems.Name(r.Input2, en);
                    feedback = en ? $"{outName} also needs {r.Input2Count} {in2Name} (you have {have2})." : $"{outName} için ayrıca {r.Input2Count} {in2Name} gerekiyor (sende {have2} var).";
                    return false;
                }
            }

            FarmItems.Add(d, r.Input, -r.InputCount);
            if (r.Input2Count > 0) FarmItems.Add(d, r.Input2, -r.Input2Count);

            float effSeconds = r.Seconds / GetSpeedMultiplier(r.Machine);
            long start = FarmClock.Now;
            for (int i = 0; i < jobs.Count; i++) start = Math.Max(start, jobs[i].finishUtc);
            if (d.farmMachineJobs == null) d.farmMachineJobs = new List<FarmMachineJobSaveEntry>();
            d.farmMachineJobs.Add(new FarmMachineJobSaveEntry
            {
                machine = (int)r.Machine,
                output = (int)output,
                finishUtc = start + (long)(effSeconds * TimeSpan.TicksPerSecond)
            });
            SaveManager.Instance.Save();
            GameFeelAudio.PlayUiClick();
            double wait = (start - FarmClock.Now) / (double)TimeSpan.TicksPerSecond + effSeconds;
            feedback = en
                ? $"{outName} started — ready in {FarmEconomyManager.FormatDuration(wait, true)}."
                : $"{outName} hazırlanıyor — {FarmEconomyManager.FormatDuration(wait, false)} sonra hazır.";
            FarmEconomyManager.RaiseFarmDataChanged();
            return true;
        }

        /// <summary>Moves every finished job of this machine into the basket. Returns how many goods were collected.</summary>
        public static int Collect(FarmMachineKind m, out string feedback)
        {
            SaveData d = Data;
            bool en = IsEn;
            feedback = string.Empty;
            if (d?.farmMachineJobs == null || SaveManager.Instance == null) return 0;

            JobsOf(m);
            long now = FarmClock.Now;
            var got = new Dictionary<FarmItem, int>();
            int total = 0;
            int bonusTotal = 0;
            float bonusChance = GetBonusYieldChance(m);

            for (int i = d.farmMachineJobs.Count - 1; i >= 0; i--)
            {
                FarmMachineJobSaveEntry j = d.farmMachineJobs[i];
                if (j == null || j.machine != (int)m || j.finishUtc > now) continue;
                FarmItem item = (FarmItem)j.output;
                int qty = TryGetRecipe(item, out FarmRecipe rec) && rec.OutputCount > 1 ? rec.OutputCount : 1;
                if (bonusChance > 0f && Random.value < bonusChance)
                {
                    qty++;
                    bonusTotal++;
                }
                FarmItems.Add(d, item, qty);
                got.TryGetValue(item, out int c);
                got[item] = c + qty;
                total += qty;
                d.farmMachineJobs.RemoveAt(i);
            }
            if (total == 0)
            {
                feedback = en ? "Nothing is ready yet." : "Henüz hazır ürün yok.";
                return 0;
            }

            d.totalFarmGoodsProduced += total;
            FarmEconomyManager.AddFarmXp(16 * total);
            NeighborhoodReputation.AddReputation(3 * total, en ? "Farm Workshop" : "Çiftlik Atölyesi");
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();

            var parts = new List<string>();
            foreach (KeyValuePair<FarmItem, int> kv in got) parts.Add($"+{kv.Value} {FarmItems.Name(kv.Key, en)}");
            string bonusTag = bonusTotal > 0 ? (en ? $" (★ +{bonusTotal} Lv Bonus!)" : $" (★ +{bonusTotal} Seviye Bonusu!)") : string.Empty;
            feedback = (en ? "Collected: " : "Toplandı: ") + string.Join(", ", parts) + bonusTag;
            FarmEconomyManager.RaiseFarmDataChanged();
            return total;
        }

        /// <summary>One-line live status: "Sv.2 · Yoğurt · 1 dk 20 sn  •  2 sırada  •  1 hazır".</summary>
        public static string StatusLine(FarmMachineKind m, bool en)
        {
            if (!IsOwned(m))
            {
                return en ? $"Not set up — {MachineCost(m)} ₺" : $"Kurulu değil — {MachineCost(m)} ₺";
            }
            int lv = GetMachineLevel(m);
            string lvTag = en ? $"Lv.{lv}" : $"Sv.{lv}";
            List<FarmMachineJobSaveEntry> jobs = JobsOf(m);
            if (jobs.Count == 0) return en ? $"{lvTag} · Idle — pick a recipe" : $"{lvTag} · Boş — bir tarif seç";

            long now = FarmClock.Now;
            int ready = 0;
            FarmMachineJobSaveEntry running = null;
            int waiting = 0;
            for (int i = 0; i < jobs.Count; i++)
            {
                if (jobs[i].finishUtc <= now) ready++;
                else if (running == null) running = jobs[i];
                else waiting++;
            }
            var parts = new List<string> { lvTag };
            if (running != null)
            {
                parts.Add($"{FarmItems.Name((FarmItem)running.output, en)} · {FarmEconomyManager.FormatDuration(FarmClock.SecondsUntil(running.finishUtc), en)}");
            }
            if (waiting > 0) parts.Add(en ? $"{waiting} queued" : $"{waiting} sırada");
            if (ready > 0) parts.Add(en ? $"{ready} READY" : $"{ready} HAZIR");
            return string.Join("  •  ", parts);
        }
    }

    /// <summary>
    /// Farm order board: neighbours, shops, restaurants and VIP bazaar contracts ask for specific baskets
    /// (crops, animal products and artisan processed goods). Supports Delivery Streak Bonus (up to +40%)
    /// and Golden VIP Contracts (1.85x markup).
    /// </summary>
    public static class FarmOrderManager
    {
        public const int SlotCount = 3;
        public const float RefillSeconds = 40f;
        public const float SkipSeconds = 120f;
        public const float RewardMarkup = 1.18f;
        public const float VipRewardMarkup = 1.35f;
        public const int MaxStreak = 5;

        private struct Customer
        {
            public string Id, Tr, En;
            public Customer(string id, string tr, string en) { Id = id; Tr = tr; En = en; }
        }

        private static readonly Customer[] Customers =
        {
            new Customer("selman", "Selman Bakkal", "Selman's Grocery"),
            new Customer("fatma", "Fatma Teyze", "Aunt Fatma"),
            new Customer("firinci", "Fırıncı Hasan", "Hasan the Baker"),
            new Customer("muhtar", "Muhtar Rıza", "Headman Rıza"),
            new Customer("kantin", "Okul Kantini", "School Canteen"),
            new Customer("kahve", "Köy Kahvesi", "Village Teahouse"),
            new Customer("pazar", "Salı Pazarı", "Tuesday Bazaar"),
            new Customer("lokanta", "Esnaf Lokantası", "Local Diner"),
            new Customer("otel", "Çamtepe Butik Otel (VIP)", "Çamtepe Boutique Hotel (VIP)"),
            new Customer("gurme", "Kuzeyyaka Gurme Şarküteri", "Kuzeyyaka Gourmet Deli"),
        };

        private static SaveData Data => FarmEconomyManager.Data;

        public static int CurrentStreak => Data != null ? Mathf.Clamp(Data.farmOrderStreak, 0, MaxStreak) : 0;
        public static float GetStreakBonusMultiplier() => 1f + CurrentStreak * 0.08f; // up to +40%

        public static string CustomerName(string id, bool en)
        {
            for (int i = 0; i < Customers.Length; i++)
                if (Customers[i].Id == id) return en ? Customers[i].En : Customers[i].Tr;
            return en ? "Neighbour" : "Komşu";
        }

        public static bool IsActive(FarmOrderSaveEntry o) => o != null && o.items != null && o.items.Count > 0;

        /// <summary>Makes sure there are <see cref="SlotCount"/> slots and fills every empty slot whose wait is over.</summary>
        public static List<FarmOrderSaveEntry> EnsureOrders()
        {
            SaveData d = Data;
            if (d == null) return new List<FarmOrderSaveEntry>();
            if (d.farmOrders == null) d.farmOrders = new List<FarmOrderSaveEntry>();
            bool changed = false;
            while (d.farmOrders.Count < SlotCount) { d.farmOrders.Add(new FarmOrderSaveEntry()); changed = true; }

            long now = FarmClock.Now;
            for (int i = 0; i < SlotCount; i++)
            {
                FarmOrderSaveEntry o = d.farmOrders[i];
                if (o.readyAtUtc > 100000000000000000L) o.readyAtUtc = now;
                if (IsActive(o) && o.readyAtUtc == 0) { o.readyAtUtc = FarmClock.InSeconds(3 * 1440); changed = true; }
                if (IsActive(o) && o.readyAtUtc <= now)
                {
                    Clear(o, RefillSeconds);
                    d.farmOrderStreak = 0;
                    changed = true;
                }
                if (!IsActive(o) && o.readyAtUtc <= now)
                {
                    Generate(o, d, forceVip: i == 2 && (d.hasDairyMachine || d.hasKettleMachine || d.hasMillMachine || d.hasLoomMachine) && Random.value < 0.55f);
                    changed = true;
                }
            }
            if (changed && SaveManager.Instance != null) SaveManager.Instance.Save();
            return d.farmOrders;
        }

        public static int ActiveCount()
        {
            List<FarmOrderSaveEntry> list = EnsureOrders();
            int n = 0;
            for (int i = 0; i < list.Count && i < SlotCount; i++) if (IsActive(list[i])) n++;
            return n;
        }

        public static int DeliverableCount()
        {
            List<FarmOrderSaveEntry> list = EnsureOrders();
            int n = 0;
            for (int i = 0; i < list.Count && i < SlotCount; i++) if (CanDeliver(list[i])) n++;
            return n;
        }

        /// <summary>True when the basket holds something an active order asks for (so a blind "sell all" would hurt).</summary>
        public static bool BasketHasOrderItems()
        {
            SaveData d = Data;
            if (d?.farmOrders == null) return false;
            for (int s = 0; s < d.farmOrders.Count; s++)
            {
                FarmOrderSaveEntry o = d.farmOrders[s];
                if (!IsActive(o)) continue;
                for (int i = 0; i < o.items.Count; i++)
                    if (FarmItems.Count(d, (FarmItem)o.items[i]) > 0) return true;
            }
            return false;
        }

        public static bool CanDeliver(FarmOrderSaveEntry o)
        {
            SaveData d = Data;
            if (d == null || !IsActive(o) || o.counts == null || o.counts.Count < o.items.Count) return false;
            for (int i = 0; i < o.items.Count; i++)
            {
                if (FarmItems.Count(d, (FarmItem)o.items[i]) < o.counts[i]) return false;
            }
            return true;
        }

        public static bool TryDeliver(int slot, out string feedback)
        {
            SaveData d = Data;
            bool en = LocalizationService.IsEnglish;
            feedback = string.Empty;
            List<FarmOrderSaveEntry> list = EnsureOrders();
            if (d == null || SaveManager.Instance == null || slot < 0 || slot >= list.Count) return false;
            FarmOrderSaveEntry o = list[slot];
            if (!IsActive(o)) return false;
            if (!CanDeliver(o))
            {
                feedback = en ? "Not enough items in your basket for this order yet." : "Bu sipariş için sepetinde yeterli ürün yok.";
                return false;
            }

            float qualityValue = 0f;
            float baseValue = 0f;
            for (int i = 0; i < o.items.Count; i++)
            {
                FarmItem item = (FarmItem)o.items[i];
                float value = FarmItems.SellPrice(item) * o.counts[i];
                baseValue += value;
                qualityValue += value * FarmEconomyManager.GradeMultiplier(item);
                FarmItems.Add(d, item, -o.counts[i]);
            }

            d.farmOrderStreak = Mathf.Min(MaxStreak, d.farmOrderStreak + 1);
            float mult = NeighborhoodReputation.GetJobRewardMultiplier() *
                         FarmEconomyManager.GetFarmPriceMultiplier() *
                         GetStreakBonusMultiplier();
            int earned = Mathf.RoundToInt(o.reward * mult * (baseValue > 0f ? qualityValue / baseValue : 1f));
            bool wasVip = o.isVip;
            string who = CustomerName(o.customerId, en);
            int rep = (wasVip ? 12 : 6) + o.items.Count * 3;
            int xp = (wasVip ? 55 : 28) + o.items.Count * 10;

            Clear(o, RefillSeconds);
            d.totalFarmOrdersDelivered++;
            earned = CareerSystem.Pay(CareerSystem.Farm, earned);
            d.farmTotalRevenue += earned;
            FarmEconomyManager.AddFarmXp(xp);
            NeighborhoodReputation.AddReputation(rep, en ? "Farm Order" : "Çiftlik Siparişi");
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();

            string streakTag = d.farmOrderStreak >= 2 ? (en ? $" · Streak x{d.farmOrderStreak}!" : $" · Seri x{d.farmOrderStreak}!") : string.Empty;
            feedback = en
                ? $"{(wasVip ? "★ VIP " : "")}Delivered to {who}! +{earned} ₺{streakTag}"
                : $"{(wasVip ? "★ VIP " : "")}{who} siparişi teslim edildi! +{earned} ₺{streakTag}";
            FarmEconomyManager.RaiseFarmDataChanged();
            return true;
        }

        public static void Skip(int slot, out string feedback)
        {
            SaveData d = Data;
            bool en = LocalizationService.IsEnglish;
            feedback = string.Empty;
            List<FarmOrderSaveEntry> list = EnsureOrders();
            if (slot < 0 || slot >= list.Count || !IsActive(list[slot])) return;
            string who = CustomerName(list[slot].customerId, en);
            if (d != null) d.farmOrderStreak = 0;
            Clear(list[slot], SkipSeconds);
            SaveManager.Instance?.Save();
            feedback = en
                ? $"Skipped {who}'s order (streak reset). A new one arrives in {FarmEconomyManager.FormatDuration(SkipSeconds, true)}."
                : $"{who} siparişi geçildi (seri sıfırlandı). Yenisi {FarmEconomyManager.FormatDuration(SkipSeconds, false)} sonra gelir.";
            FarmEconomyManager.RaiseFarmDataChanged();
        }

        private static void Clear(FarmOrderSaveEntry o, float waitSeconds)
        {
            o.items.Clear();
            o.counts.Clear();
            o.reward = 0;
            o.isVip = false;
            o.customerId = string.Empty;
            o.readyAtUtc = FarmClock.InSeconds(waitSeconds);
        }

        private static void Generate(FarmOrderSaveEntry o, SaveData d, bool forceVip = false)
        {
            var rawPool = new List<FarmItem>
            {
                FarmItem.Tomato, FarmItem.Pepper, FarmItem.Strawberry, FarmItem.Sunflower,
                FarmItem.Wheat, FarmItem.Eggplant,
                FarmItem.Egg, FarmItem.Milk, FarmItem.Wool
            };
            var artisanPool = new List<FarmItem>();
            if (d.hasDairyMachine) { artisanPool.Add(FarmItem.Yogurt); artisanPool.Add(FarmItem.Cheese); artisanPool.Add(FarmItem.Butter); }
            if (d.hasKettleMachine) { artisanPool.Add(FarmItem.TomatoPaste); artisanPool.Add(FarmItem.Jam); artisanPool.Add(FarmItem.MenemenSauce); artisanPool.Add(FarmItem.RoastedEggplant); }
            if (d.hasMillMachine) { artisanPool.Add(FarmItem.Flour); artisanPool.Add(FarmItem.SunflowerOil); }
            if (d.hasLoomMachine) { artisanPool.Add(FarmItem.WoolSweater); artisanPool.Add(FarmItem.AnatolianRug); }

            bool isVip = forceVip || (artisanPool.Count > 0 && Random.value < 0.22f);

            var pool = new List<FarmItem>(rawPool);
            pool.AddRange(artisanPool);

            // Avoid two slots asking for the same customer at once
            var usedCustomers = new HashSet<string>();
            if (d.farmOrders != null)
                for (int i = 0; i < d.farmOrders.Count; i++)
                    if (IsActive(d.farmOrders[i])) usedCustomers.Add(d.farmOrders[i].customerId);

            Customer c = isVip ? Customers[Random.Range(Customers.Length - 2, Customers.Length)] : Customers[Random.Range(0, Customers.Length - 2)];
            for (int tries = 0; tries < 8 && usedCustomers.Contains(c.Id); tries++) c = Customers[Random.Range(0, Customers.Length)];

            int kinds = isVip ? Random.Range(2, 4) : (Random.value < 0.45f ? 1 : (Random.value < 0.78f ? 2 : 3));
            o.items.Clear();
            o.counts.Clear();
            int value = 0;
            for (int k = 0; k < kinds && pool.Count > 0; k++)
            {
                FarmItem item;
                if (k == 0 && isVip && artisanPool.Count > 0)
                {
                    item = artisanPool[Random.Range(0, artisanPool.Count)];
                    pool.Remove(item);
                }
                else
                {
                    int pick = Random.Range(0, pool.Count);
                    if (artisanPool.Count > 0 && Random.value < 0.35f)
                    {
                        item = artisanPool[Random.Range(0, artisanPool.Count)];
                        if (!pool.Remove(item))
                        {
                            item = pool[pick];
                            pool.RemoveAt(pick);
                        }
                    }
                    else
                    {
                        item = pool[pick];
                        pool.RemoveAt(pick);
                    }
                }

                int count = FarmItems.IsProcessed(item) ? Random.Range(1, isVip ? 3 : 2)
                    : item <= FarmItem.Sunflower || item == FarmItem.Wheat || item == FarmItem.Eggplant ? Random.Range(2, 6)
                    : Random.Range(2, 5);
                o.items.Add((int)item);
                o.counts.Add(count);
                value += count * FarmItems.SellPrice(item);
            }
            o.customerId = c.Id;
            o.isVip = isVip;
            float markup = isVip ? VipRewardMarkup : RewardMarkup;
            o.reward = Mathf.Max(25, Mathf.RoundToInt(value * markup / 5f) * 5);
            o.readyAtUtc = FarmClock.InSeconds(3 * 1440);
        }

        /// <summary>"4 Domates (3/4), 1 Salça (0/1)".</summary>
        public static string ItemsLine(FarmOrderSaveEntry o, bool en)
        {
            if (!IsActive(o)) return string.Empty;
            SaveData d = Data;
            var parts = new List<string>();
            for (int i = 0; i < o.items.Count; i++)
            {
                FarmItem item = (FarmItem)o.items[i];
                int have = FarmItems.Count(d, item);
                parts.Add($"{o.counts[i]} {FarmItems.Name(item, en)} ({Mathf.Min(have, o.counts[i])}/{o.counts[i]})");
            }
            return string.Join(", ", parts);
        }
    }
}
