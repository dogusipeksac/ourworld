using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Fishing
{
    // Every number the fishing simulation uses comes from Resources/Fishing/FishingConfig.json.
    // Adding a species, bait, rod or water means adding a JSON entry; no code changes.

    [Serializable] public sealed class Affinity { public string id; public float v; }
    [Serializable] public sealed class SpeciesWeight { public string id; public float w; }

    [Serializable]
    public sealed class FishSpeciesDef
    {
        public string id, nameTr, nameEn, water, rarity, feeding, dorsal, pattern, descTr, descEn;
        public string topColor, sideColor, bellyColor, finColor;
        public float minKg, typicalKg, maxKg, lengthCoef, legalCm, pricePerKg;
        public float tempMin, tempMax, depthMin, depthMax, moon;
        public float[] activity, weather, season;
        public float aggression, fear, curiosity, speed, stamina, power, jump, dive;
        public int school, hookMin, hookMax, barbels;
        public bool predator;
        public Affinity[] baits;
        public float bodyHeight, bodyWidth, snout, tailFork;

        [NonSerialized] public int Index;
        [NonSerialized] public FishRarity Rarity;
        public bool IsSalt => water == "salt";
        public string Name => LocalizationService.IsEnglish ? nameEn : nameTr;
        public string Description => LocalizationService.IsEnglish ? descEn : descTr;
        public float LengthCm(float kg) => lengthCoef * Mathf.Pow(Mathf.Max(0.001f, kg), 1f / 3f);
        public float BaitAffinity(string baitId)
        {
            for (int i = 0; i < baits.Length; i++) if (baits[i].id == baitId) return baits[i].v;
            return 0f;
        }
    }

    [Serializable]
    public sealed class GearDef
    {
        public string slot, id, nameTr, nameEn, descTr, descEn;
        public int price, level, respool, size, capacity;
        public float lengthM, ratedKg, flex, cast, sensitivity, lureControl;
        public float retrieve, dragKg, capacityM, smooth;
        public float strengthKg, visibility, stretch, abrasion;
        public float holdKg, drift, weightG, stability, splash, attract, twist, reachM, comfort, freshness;
        public string Name => LocalizationService.IsEnglish ? nameEn : nameTr;
        public string Description => LocalizationService.IsEnglish ? descEn : descTr;
    }

    [Serializable]
    public sealed class BaitDef
    {
        public string id, nameTr, nameEn, kind, color;
        public int price, pack, level, startCount;
        public float size, weightG, life, scent, vMin, vMax, runDepth, flash;
        public bool IsLure => kind == "lure";
        public string Name => LocalizationService.IsEnglish ? nameEn : nameTr;
    }

    [Serializable]
    public sealed class LocationDef
    {
        public string id, nameTr, nameEn, type, water, anchor;
        public int level, maxFish;
        public float nearDepth, farDepth, slopeM, current, clarity, tempOffset, snag, reachM, halfWidthM;
        public SpeciesWeight[] species;
        public bool IsSalt => water == "salt";
        public string Name => LocalizationService.IsEnglish ? nameEn : nameTr;
        /// <summary>Real depth of the water at a distance from the angler (the visible sea bed is shallower).</summary>
        public float DepthAt(float distance) => Mathf.Lerp(nearDepth, farDepth, Mathf.SmoothStep(0f, 1f, distance / Mathf.Max(1f, slopeM)));
    }

    [Serializable]
    public sealed class ChallengeDef
    {
        public string id, period, nameTr, nameEn, type, arg;
        public float target;
        public int money, xp, level;
        public string Name => LocalizationService.IsEnglish ? nameEn : nameTr;
    }

    [Serializable]
    public sealed class AchievementDef
    {
        public string id, nameTr, nameEn, descTr, descEn, type, arg;
        public float target;
        public int money, xp;
        public string Name => LocalizationService.IsEnglish ? nameEn : nameTr;
        public string Description => LocalizationService.IsEnglish ? descEn : descTr;
    }

    [Serializable]
    public sealed class FishingTuning
    {
        public float[] rarityWeight, qualityPrice;
        public float minFishPrice, demandDrop;
        public float relaxedDrag, minFishMass, exertDrain, tensionDrain, sideDrain, sizeStamina, netRetryBurst, baitStealChance, cooperateSeconds, maxFightSeconds, offeredTakeRate, schoolSpread;
        public float[] freshSeasonTemp;
        public float[] seaSeasonTemp;
        public float diurnalFresh;
        public float diurnalSea;
        public float rainCooling;
        public float overcastCooling;
        public float depthCoolingPerM;
        public float rainClarity;
        public float windClarity;
        public float moonCycleDays;
        public int seasonDays;
        public float tideCurrent;
        public float windNoise;
        public int aiTickHz;
        public float aiSensorRadius;
        public float scentRadius;
        public float visionRadius;
        public float castScareRadius;
        public float playerScareRadius;
        public float[] inspectSeconds;
        public float wariness;
        public float hungerPerMinute;
        public float starveBoost;
        public float populationRefillSeconds;
        public float[] fishLifeSeconds;
        public float baseInterest;
        public float takeBase;
        public float preyRange;
        public float impulseChance;
        public float castMinM;
        public float castBaseM;
        public float castChargeSeconds;
        public float castErrorDeg;
        public float airDrag;
        public float windPush;
        public float gravity;
        public float powerBase;
        public float powerExponent;
        public float sustain;
        public float[] burstEverySeconds;
        public float[] burstSeconds;
        public float staminaDrain;
        public float staminaRegen;
        public float lineLengthStretchM;
        public float rodSpring;
        public float slackThrowPerSecond;
        public float jumpThrow;
        public float overloadBreakSeconds;
        public float wearPerSlipMetre;
        public float toothWear;
        public float snagWear;
        public float hookGrowPerSecond;
        public float reelPower;
        public float dragCreep;
        public float[] hookWindow;
        public float earlyStrikePenalty;
        public float relaxedWindowBonus;
        public float relaxedAssist;
        public float[] standTakeSeconds;
        public float standSelfHook;
        public float netRange;
        public float netStamina;
        public float netTrySeconds;
        public float maxPaidKg;
        public int storageCapacity;
        public float frozenPrice;
        public float cooperativePrice;
        public int dailyKeepCommon;
        public int dailyKeepRare;
        public float undersizeInspection;
        public int undersizeFine;
        public float goldenChance;
        public float goldenPrice;
        public float trophyPercent;
        public int xpCommon;
        public int xpRare;
        public int xpEpic;
        public int xpLegendary;
        public int xpNewSpecies;
        public int xpRecord;
        public int xpRelease;
        public int dailyCount;
        public int weeklyCount;
        public int maxVisibleFish;
        public float visibleDepthM;
    }

    [Serializable]
    public sealed class FishingConfig
    {
        public int version;
        public FishingTuning tuning;
        public FishSpeciesDef[] species;
        public GearDef[] gear;
        public BaitDef[] baits;
        public LocationDef[] locations;
        public ChallengeDef[] challenges;
        public AchievementDef[] achievements;
    }

    /// <summary>Loads, indexes and validates the fishing data file.</summary>
    public static class FishingCatalog
    {
        public const string ResourcePath = "Fishing/FishingConfig";
        public static readonly string[] Slots = { "rod", "reel", "line", "hook", "float", "sinker", "swivel", "net", "chair", "baitbox", "bag" };

        private static FishingConfig _config;
        private static Dictionary<string, FishSpeciesDef> _species;
        private static Dictionary<string, GearDef> _gear;
        private static Dictionary<string, BaitDef> _baits;
        private static Dictionary<string, LocationDef> _locations;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _config = null;

        public static FishingConfig Config { get { EnsureLoaded(); return _config; } }
        public static FishingTuning Tuning => Config.tuning;
        public static FishSpeciesDef[] AllSpecies => Config.species;

        public static FishSpeciesDef Species(string id) { EnsureLoaded(); return id != null && _species.TryGetValue(id, out var v) ? v : null; }
        public static GearDef Gear(string id) { EnsureLoaded(); return id != null && _gear.TryGetValue(id, out var v) ? v : null; }
        public static BaitDef Bait(string id) { EnsureLoaded(); return id != null && _baits.TryGetValue(id, out var v) ? v : null; }
        public static LocationDef Location(string id) { EnsureLoaded(); return id != null && _locations.TryGetValue(id, out var v) ? v : null; }

        /// <summary>First entry of a slot: the free item everyone owns.</summary>
        public static GearDef DefaultGear(string slot)
        {
            foreach (var g in Config.gear) if (g.slot == slot) return g;
            return null;
        }

        private static void EnsureLoaded()
        {
            if (_config != null) return;
            var text = Resources.Load<TextAsset>(ResourcePath);
            if (text == null) throw new InvalidOperationException("Missing Resources/" + ResourcePath + ".json");
            Load(JsonUtility.FromJson<FishingConfig>(text.text));
            foreach (string error in Validate(_config)) Debug.LogError("[Fishing] config: " + error);
        }

        private static void Load(FishingConfig config)
        {
            _config = config;
            _species = new Dictionary<string, FishSpeciesDef>();
            _gear = new Dictionary<string, GearDef>();
            _baits = new Dictionary<string, BaitDef>();
            _locations = new Dictionary<string, LocationDef>();
            for (int i = 0; i < config.species.Length; i++)
            {
                var s = config.species[i];
                s.Index = i;
                Enum.TryParse(s.rarity, out s.Rarity);
                _species[s.id] = s;
            }
            foreach (var g in config.gear) _gear[g.id] = g;
            foreach (var b in config.baits) _baits[b.id] = b;
            foreach (var l in config.locations) _locations[l.id] = l;
        }

        public static List<string> Validate(FishingConfig c)
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            void Unique(string kind, string id) { if (string.IsNullOrEmpty(id) || !ids.Add(kind + "/" + id)) errors.Add($"duplicate or empty {kind} id '{id}'"); }
            foreach (var b in c.baits)
            {
                Unique("bait", b.id);
                if (b.kind != "natural" && b.kind != "lure") errors.Add($"bait {b.id}: unknown kind '{b.kind}'");
                if (b.IsLure ? b.vMax <= b.vMin : b.life <= 0f) errors.Add($"bait {b.id}: missing lure speed or bait life");
            }
            foreach (var s in c.species)
            {
                Unique("species", s.id);
                if (!Enum.TryParse(s.rarity, out FishRarity _)) errors.Add($"species {s.id}: unknown rarity '{s.rarity}'");
                if (!(s.minKg > 0f && s.minKg <= s.typicalKg && s.typicalKg <= s.maxKg)) errors.Add($"species {s.id}: weights out of order");
                if (s.activity?.Length != 4 || s.season?.Length != 4 || s.weather?.Length != 3) errors.Add($"species {s.id}: activity/season/weather size");
                if (s.baits == null || s.baits.Length == 0) errors.Add($"species {s.id}: no baits");
                else foreach (var b in s.baits) if (!ids.Contains("bait/" + b.id)) errors.Add($"species {s.id}: unknown bait '{b.id}'");
            }
            foreach (var g in c.gear)
            {
                Unique("gear", g.id);
                if (Array.IndexOf(Slots, g.slot) < 0) errors.Add($"gear {g.id}: unknown slot '{g.slot}'");
            }
            foreach (string slot in Slots)
            {
                bool free = false;
                foreach (var g in c.gear) free |= g.slot == slot && g.price == 0;
                if (!free) errors.Add($"slot {slot}: no free starter item");
            }
            foreach (var l in c.locations)
            {
                Unique("location", l.id);
                foreach (var w in l.species)
                {
                    FishSpeciesDef s = Array.Find(c.species, x => x.id == w.id);
                    if (s == null) errors.Add($"location {l.id}: unknown species '{w.id}'");
                    else if (s.water != l.water) errors.Add($"location {l.id}: {w.id} lives in {s.water} water");
                }
            }
            return errors;
        }

        public static Color ParseColor(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.gray;
    }
}
