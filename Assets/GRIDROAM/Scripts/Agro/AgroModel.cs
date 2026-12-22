using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Automotive;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Core
{
    [Serializable] public sealed class AgroStack { public string item; public float amount, quality = 1f, fresh = 1f; }
    [Serializable] public sealed class AgroPressure { public string item; public float value; }

    [Serializable]
    public sealed class AgroField
    {
        public string id, crop = "", lastCrop = "", plan = "";
        public bool owned, auto = true; public float rentUntil = -1f;
        public int repeats; public float n = .6f, p = .6f, k = .6f, organic = .5f, pests, health = 1f, ripeHours, wetHours;
        /// <summary>Installed watering: 0 none, 1 hose, 2 sprinkler, 3 drip, 4 automatic by soil sensor.</summary>
        public int irrigation; public bool watering;
        /// <summary>Per-cell bytes: soil work, growth, moisture, weeds.</summary>
        public string cells = "";
        [NonSerialized] public byte[] Soil, Grow, Moist, Weed; [NonSerialized] public int Version;
    }

    [Serializable]
    public sealed class AgroMachine
    {
        public int uid; public string def, attached = "", load = ""; public float fuel = 1f, wear, amount, quality = 1f, x, z, yaw; public bool placed;
    }

    [Serializable]
    public sealed class AgroAnimal
    {
        public int uid, mother; public string kind, name; public bool female = true, sick, pasture = true;
        public float ageDays, health = 1f, hunger, thirst, energy = 1f, happy = .8f, clean = 1f, product, weight, line = 1f, sire = 1f, pregnant = -1f, milkQuality = 1f, breedWait, born = -1f;
    }

    [Serializable] public sealed class AgroBuilding { public string def; public int level; public float ready = -1f, feed, water, dirt; }
    [Serializable] public sealed class AgroWorker { public int uid; public string name, role, state = ""; public int skill = 1; public float mood = .9f; public int done;
        /// <summary>What the operator did in the last hour, so the world can show it.</summary>
        [NonSerialized] public string Field; [NonSerialized] public int Job, Mover, Tool; [NonSerialized] public float At; }
    [Serializable] public sealed class AgroContract { public int uid; public string item, buyer; public float amount, price, until, quality; public bool taken; }
    [Serializable] public sealed class AgroDay { public int day; public float income, seed, feed, wages, fuel, care, transport, rent, other; public float Expense => seed + feed + wages + fuel + care + transport + rent + other; }
    [Serializable] public sealed class AgroNote { public float hour; public string tr, en; }

    [Serializable]
    public sealed class AgroSave
    {
        public int version, site, uid, xp, animalXp; public float lastHour = -1f, contractAt; public bool started;
        public float tank = 40f, waterTotal, harvestTotal, bestHarvest, eggs, seasonProfit; public int season = -1, births, harvests, milkings;
        public float ghTemp = 21f, ghVent = .3f, ghHumidity = .6f; public bool ghHeat = true, ghLight = true; public float ghAir = 18f;
        public List<AgroField> fields = new List<AgroField>(); public List<AgroMachine> machines = new List<AgroMachine>(); public List<AgroAnimal> animals = new List<AgroAnimal>();
        public List<AgroBuilding> buildings = new List<AgroBuilding>(); public List<AgroStack> store = new List<AgroStack>(); public List<AgroWorker> workers = new List<AgroWorker>();
        public List<AgroPressure> market = new List<AgroPressure>(); public List<AgroContract> contracts = new List<AgroContract>(); public List<AgroDay> ledger = new List<AgroDay>(); public List<AgroNote> log = new List<AgroNote>(); public List<string> achievements = new List<string>();
    }

    public partial class SaveData { public AgroSave agro = new AgroSave(); }
}

namespace OurWorld.Agro
{
    [Serializable]
    public sealed class CropDef : NamedDef
    {
        public string group, item, look, harvest = "combine"; public int level = 1, seedPrice;
        /// <summary>Season bits: 1 spring, 2 summer, 4 autumn, 8 winter.</summary>
        public int seasons = 1; public float days = 3f, water = .5f, wetLimit = .85f, tempMin = 6f, tempBest = 20f, tempMax = 34f, n = .3f, p = .2f, k = .2f, yield = 60f, fixN;
        public bool perennial; public float[] leaf = { .3f, .5f, .2f }, ripe = { .85f, .7f, .3f }, fruit = Array.Empty<float>();
        public bool GrowsIn(int season) => (seasons & (1 << season)) != 0;
    }

    [Serializable]
    public sealed class ItemDef : NamedDef
    {
        public string store; public float price, spoilDays, depth = 120f, buy; public float n, p, k, organic;
    }

    [Serializable]
    public sealed class AnimalDef : NamedDef
    {
        public string building, product, look, childTr, childEn, maleTr, maleEn; public int level = 1, price, litter = 1; public float feed = 6f, water = 20f, cycleHours = 24f, amount = 1f, adultDays = 6f, lifeDays = 120f, pregnantDays = 6f, weight = 50f, meatPrice = 1f, speed = 1f, size = 1f; public string gives = "";
        public string NameOf(AgroAnimal a) => a.ageDays < adultDays ? LocalizationService.IsEnglish ? childEn : childTr : !a.female && !string.IsNullOrEmpty(maleTr) ? LocalizationService.IsEnglish ? maleEn : maleTr : Name;
    }

    [Serializable]
    public sealed class MachineDef : NamedDef
    {
        public string kind, work = "", look; public int level = 1, price; public float power, hopper, width = 2f, speed = 26f, tank, fuelPerHour = 1f, scale = 1f;
        public bool Vehicle => kind == "tractor" || kind == "combine" || kind == "truck" || kind == "pickup";
    }

    [Serializable] public sealed class FarmBuildingDef : NamedDef { public int cost, level = 1, max = 3; public float hours = 6f, capacity, x, z, w, l, h, yaw, pastureW, pastureL; public string store = "", look = "", noteTr, noteEn; public string Note => LocalizationService.IsEnglish ? noteEn : noteTr; }
    [Serializable] public sealed class BuyerDef : NamedDef { public float price, km, x, z, minQuality, minAmount, dayLimit; public string[] stores; public string noteTr, noteEn; }
    [Serializable] public sealed class RoleDef : NamedDef { public float wage; public string noteTr, noteEn; }
    [Serializable] public sealed class FieldDef : NamedDef { public float x, z; public int w = 17, l = 14, price; public float rent; public int level = 1; public string kind = "field"; }
    [Serializable] public sealed class AgroAchievement : NamedDef { public string stat; public float need; public int reward; }

    [Serializable]
    public sealed class AgroConfig
    {
        /// <summary>1 = the listed days. The background simulation never runs more than maxCatchUpHours at once.</summary>
        public float growthSpeed = 1f, animalSpeed = 1f, maxCatchUpHours = 720f, transportPerKm = .04f, waterPrice = .15f, vetPrice = 45f, fuelPrice = 1.2f; public float cellSize = 1.4f;
        public int[] levelXp; public float[] irrigationCost;
        public CropDef[] crops; public ItemDef[] items; public AnimalDef[] animals; public MachineDef[] machines; public FarmBuildingDef[] buildings; public BuyerDef[] buyers; public RoleDef[] roles; public FieldDef[] fields; public AgroAchievement[] achievements;
    }

    public static class AgroCatalog
    {
        private static AgroConfig _c;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() => _c = null;
        public static AgroConfig Config => _c ?? (_c = JsonUtility.FromJson<AgroConfig>(Resources.Load<TextAsset>("Agro/AgroConfig").text));
        /// <summary>Asked for every frame by the fields, so no closure and no garbage.</summary>
        private static T Of<T>(T[] all, string id) where T : NamedDef { foreach (T x in all) if (x.id == id) return x; return null; }
        public static CropDef Crop(string id) => string.IsNullOrEmpty(id) ? null : Of(Config.crops, id);
        public static ItemDef Item(string id) => Of(Config.items, id);
        public static AnimalDef Animal(string id) => Of(Config.animals, id);
        public static MachineDef Machine(string id) => string.IsNullOrEmpty(id) ? null : Of(Config.machines, id);
        public static FarmBuildingDef Building(string id) => Of(Config.buildings, id);
        public static BuyerDef Buyer(string id) => Of(Config.buyers, id);
        public static FieldDef Field(string id) => Of(Config.fields, id);
        public static int Level(AgroSave s) { int l = 1; foreach (int x in Config.levelXp) if (s.xp + s.animalXp >= x) l++; return l; }
        public static int NextXp(AgroSave s) { foreach (int x in Config.levelXp) if (s.xp + s.animalXp < x) return x; return -1; }
    }

    public enum Sky { Sunny, Cloudy, Rainy, Stormy, Snowy, Foggy }

    /// <summary>Temperature, light, rain and wind for any game hour. The present hour follows the weather the player sees.</summary>
    public struct AgroWeather
    {
        public Sky Sky; public float Air, Soil, Rain, Light, Wind;
        public static int SeasonOf(float hour) => Mathf.Max(0, Mathf.FloorToInt(hour / 24f)) / 30 % 4;
        private static float Hash(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffffff) / 16777216f; }

        public static AgroWeather At(float hour)
        {
            int day = Mathf.FloorToInt(hour / 24f), block = Mathf.FloorToInt(hour / 6f), season = SeasonOf(hour); float r = Hash(block, 7), h = Mathf.Repeat(hour, 24f);
            float rain = new[] { .26f, .12f, .28f, .30f }[season];
            Sky s = r < rain * .22f ? Sky.Stormy : r < rain ? Sky.Rainy : r < rain + .26f ? Sky.Cloudy : h < 9f && Hash(day, 3) < .16f ? Sky.Foggy : Sky.Sunny;
            return With(s, hour);
        }

        public static AgroWeather With(Sky s, float hour)
        {
            int day = Mathf.FloorToInt(hour / 24f), season = SeasonOf(hour); float h = Mathf.Repeat(hour, 24f), sun = Mathf.Clamp01(Mathf.Sin((h - 6f) / 13f * Mathf.PI)) * (h >= 6f && h <= 19f ? 1f : 0f);
            float mean = new[] { 15f, 25f, 15f, 5f }[season] + (Hash(day, 11) - .5f) * 7f;
            var w = new AgroWeather { Sky = s };
            w.Air = mean + (sun - .35f) * 8f - (s == Sky.Sunny ? 0f : s == Sky.Cloudy || s == Sky.Foggy ? 1.5f : 3f);
            if ((s == Sky.Rainy || s == Sky.Stormy) && w.Air < 1.5f) w.Sky = s = Sky.Snowy;
            w.Soil = Mathf.Lerp(w.Air, mean, .7f);
            w.Rain = s == Sky.Rainy ? .05f : s == Sky.Stormy ? .11f : s == Sky.Snowy ? .015f : 0f;
            w.Light = sun * (s == Sky.Sunny ? 1f : s == Sky.Cloudy ? .7f : s == Sky.Foggy ? .5f : .4f);
            w.Wind = s == Sky.Stormy ? 1f : s == Sky.Cloudy || s == Sky.Rainy ? .55f : s == Sky.Foggy ? .05f : .25f;
            return w;
        }

        public string Name => LocalizationService.IsEnglish ? Sky.ToString() : new[] { "Güneşli", "Bulutlu", "Yağmurlu", "Fırtınalı", "Karlı", "Sisli" }[(int)Sky];
    }
}
