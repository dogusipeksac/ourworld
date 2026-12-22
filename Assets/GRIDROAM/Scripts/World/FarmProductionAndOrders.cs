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

}
