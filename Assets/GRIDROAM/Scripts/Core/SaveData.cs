using System;
using System.Collections.Generic;

namespace OurWorld.Core
{
    [Serializable]
    public class HousePaintEntry
    {
        public string houseId = string.Empty;
        public float r = 1f;
        public float g = 1f;
        public float b = 1f;
    }

    /// <summary>When a house stash was last searched (real time) so it refills only after a cooldown.</summary>
    [Serializable]
    public class HouseLootSaveEntry
    {
        public string stashId = string.Empty;
        public long lastLootUtc;
    }

    [Serializable]
    public class FarmPlotSaveEntry
    {
        public string plotId = string.Empty;
        public int cropType;
        public float growthProgress;
        public bool isWatered;
        public long lastTickUtc;   // DateTime.UtcNow.Ticks of the last growth update (crops grow while the game is closed)
        public int tendCount;      // hand-tend boosts used on the current crop (capped)
    }

    /// <summary>One queued production job on a farm machine (finishes at a wall-clock time, works offline).</summary>
    [Serializable]
    public class FarmMachineJobSaveEntry
    {
        public int machine;        // FarmMachineKind
        public int output;         // FarmItem
        public long finishUtc;     // DateTime.UtcNow.Ticks when the product is ready
    }

    /// <summary>One slot on the farm order board.</summary>
    [Serializable]
    public class FarmOrderSaveEntry
    {
        public string customerId = string.Empty;
        public List<int> items = new List<int>();   // FarmItem
        public List<int> counts = new List<int>();
        public int reward;
        public long readyAtUtc;    // empty slot: a new order arrives at this time
    }

    [Serializable]
    public class BackpackItemSaveEntry
    {
        public string itemId = string.Empty;
        public string nameTr = string.Empty;
        public string nameEn = string.Empty;
        public int count;
        public float hungerRestore;
        public float energyRestore;
        public float healthRestore;
        public int consumeKind; // Maps to OurWorld.Player.ConsumeAnimKind
        public int propVisual;  // Maps to OurWorld.Player.ShopPropVisual
    }

    /// <summary>
    /// Serializable local save structure for mission progress, unlocked keys,
    /// economy, player needs, clock, fuel, stats, player/vehicle world state,
    /// graphics/language preferences, and painted house colours.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int schemaVersion = 4;
        public List<string> completedMissionIds = new List<string>();
        public string nextMissionId = "m01_get_the_keys";
        public bool hasVehicleKeys = true;
        public string lastEndingChoice = string.Empty;
        public string languageCode = "tr";
        public int graphicsTierIndex = 1; // 0 = Low, 1 = Medium
        public List<HousePaintEntry> housePaint = new List<HousePaintEntry>();

        // Open-World Story, Reputation, Discovery & Collectibles (v4)
        public int reputationXp;
        public bool hasSeenStoryIntro;
        public bool chapterThreeCompleted;
        public List<string> discoveredLandmarkIds = new List<string>();
        public List<string> collectedMemoryIds = new List<string>();
        public int streetEventsHelpedCount;

        // E1: Economy
        public int money = 250;

        // E2: Day / Night clock (0..24 hours, default 09:00)
        public float timeOfDayHours = 9.0f;

        // E4: Player needs & mission sedan fuel
        public float energy = 80f;
        public float health = 100f;
        public float hunger = 88f;
        public float missionSedanFuel = 0.8f;

        // E5: Open-world activity stats
        public int deliveriesDone;
        public int taxiFaresDone;
        public int housesPaintedCount;
        public int litterCollectedCount;
        public int footballGoalsScored;
        public float totalPlayTimeSeconds;
        public float lastAtmClaimPlayTimeSeconds = -999f;

        // E6: Permanent shop upgrades & wardrobe
        public bool hasRunningShoes;
        public bool hasTurboKit;
        public int playerJacketColorIndex;

        // E8: Player position & active mode/vehicle state
        public bool hasSavedPlayerState;
        public float playerPosX = -3.0f;
        public float playerPosY = 0.12f;
        public float playerPosZ = -21.5f;
        public float playerRotY = 180f;
        public bool savedInVehicle;
        public string savedVehicleId = string.Empty;
        public float savedVehiclePosX = 9.5f;
        public float savedVehiclePosY = 0.28f;
        public float savedVehiclePosZ = -32.5f;
        public float savedVehicleRotY = 0f;
        public float savedVehicleFuel = 0.8f;

        // Phase 1: Gardening, Farming & Livestock (Home Bostan + Aydos Farm)
        public List<FarmPlotSaveEntry> farmPlots = new List<FarmPlotSaveEntry>();
        public int selectedSeedIndex = 0; // 0=Tomato, 1=Pepper, 2=Strawberry, 3=Sunflower
        public int invTomatoes;
        public int invPeppers;
        public int invStrawberries;
        public int invSunflowers;
        public int invEggs;
        public int invMilk;
        public int invWool;
        public int extraChickens;
        public int extraSheep;
        public int extraCows;
        public bool hasAutoSprinkler;
        public int totalCropsHarvested;
        public int totalAnimalProductsCollected;

        // Farm Phase 1b: processing machines (Mandıra, Salça & Reçel Kazanı) + order board
        public int invYogurt;
        public int invCheese;
        public int invTomatoPaste;
        public int invJam;
        public bool hasDairyMachine;
        public bool hasKettleMachine;
        public List<FarmMachineJobSaveEntry> farmMachineJobs = new List<FarmMachineJobSaveEntry>();
        public List<FarmOrderSaveEntry> farmOrders = new List<FarmOrderSaveEntry>();
        public int totalFarmOrdersDelivered;
        public int totalFarmGoodsProduced;

        // Locked houses / break-ins
        public List<HouseLootSaveEntry> houseLoot = new List<HouseLootSaveEntry>();
        public int totalBreakIns;
        public int totalLootMoney;

        // Phase 2: No:73 Auto Repair Workshop & Car Modification
        public int carPaintIndex = -1;
        public int carRimIndex;
        public int carHeadlightMode;
        public bool carHasSpoiler;
        public bool carHasRoofRack;
        public bool carHasTurboUpgrade;
        public bool carHasSportSuspension;
        public bool carHasNitroUpgrade;
        public int totalCarsRepaired;

        // Phase 3: Sultanbeyli Lake Fishing, Car Wash & No:48 Home Decor
        public int invFishCount;
        public int invFishTotalValue;
        public int totalFishCaught;
        public string bestFishName = string.Empty;
        public int totalCarWashes;
        public bool decorLuxurySofa;
        public bool decorMediaConsole;
        public bool decorAquarium;
        public bool decorBackyardMangal;
        public bool decorGardenLanterns;
        public bool decorFarmLounge;

        // Sports Leagues & Personal Records (Football, Volleyball, Tennis, Swimming)
        public int footballWins;
        public int footballLeagueTier; // 0=Acemi, 1=Mahalle, 2=Şampiyonlar
        public int volleyballWins;
        public int volleyballLeagueTier;
        public int tennisWins;
        public int tennisLeagueTier;
        public float bestTennisServeKmh;
        public int swimWins;
        public float bestSwim50mSeconds;

        // Character Customization (Berber Tuncay + Atlas Optik + Mavi & Kotonica)
        public int playerPantsColorIndex;
        public int playerHairColorIndex;
        public bool ownsSunglasses;
        public bool equipSunglasses;
        public bool ownsStreetCap;
        public bool equipStreetCap;

        // Daily Quests & Achievements
        public string dailyQuestDate = string.Empty;
        public int dailyMallOrShopCount;
        public int dailyJobsCount;
        public int dailySocialOrSportCount;
        public bool dailyQuest0Claimed;
        public bool dailyQuest1Claimed;
        public bool dailyQuest2Claimed;
        public int totalMallPurchases;
        public int totalNpcChats;

        // Hamidiye Oto Galeri (Owned Vehicle Garage)
        public List<string> ownedVehicleIds = new List<string>();
        public string activeOwnedVehicleId = "car_classic_sedan";

        // Player Backpack / Portable Groceries & Fruit Bag Inventory
        public bool hasStarterBackpackItems;
        public List<BackpackItemSaveEntry> backpackItems = new List<BackpackItemSaveEntry>();

        // GTA 6 Open-World Sandbox Records (Stunt Jumps, Speed Traps, Pursuits & Street Crimes)
        public List<string> completedStuntJumpIds = new List<string>();
        public float bestSpeedTrapKmh;
        public int pursuitsEscapedCount;
        public int streetCrimesStoppedCount;

        // Sultanbeyli GTA Loop & Active Mission Persistence
        public bool sultanbeyliChainInitialized;
        public bool savedInFreeRoam = true;
        public string savedActiveMissionId = string.Empty;

        // Repeatable Side-Job Anti-Infinite-Farming Quota Window
        public float sideJobWindowStartPlaySec = -999f;
        public int sideJobWindowEarnedTl;
        public int pizzaShiftsInWindow;
        public int taxiShiftsInWindow;
        public int cleanupShiftsInWindow;
        public int paintShiftsInWindow;

        // Open-World Expansion: Transit (Dolmuş & M5 Metro), Night Races/Drift & Lake Boating
        public int dolmusPassengersCarried;
        public int dolmusTripsDone;
        public int metroRidesCount;
        public int nightRacesWon;
        public float bestDriftScore;
        public int boatRacesWon;
        public bool discoveredLakeIsland;

        // Open-World Expansion: Player-Owned Businesses (Cafe, Dönerci, Car Wash)
        public List<string> ownedBusinessIds = new List<string>();
        public List<int> businessLevels = new List<int>();
        public List<int> businessStaffCounts = new List<int>();
        public long lastBusinessIncomeUtc;
        public int businessPendingCash;
        public int totalBusinessServed;

        // Open-World Expansion: Real Estate Portfolio (Lake Cabin, Aydos Villa, Atlas Residence)
        public List<string> ownedPropertyIds = new List<string>();
        public List<bool> propertyRentedFlags = new List<bool>();
        public List<int> propertyDecorTiers = new List<int>();
        public long lastRentCollectUtc;
        public int totalRentCollected;

        // Open-World Expansion: Social Contacts, Squad Invites & Adopted Pet Companion
        public List<string> friendContactIds = new List<string>();
        public List<int> friendPoints = new List<int>();
        public string activeArenaAllyName = string.Empty;
        public bool hasAdoptedPet;
        public string petKind = string.Empty; // "dog" or "cat"
        public string petName = string.Empty;
        public bool petHasDoghouse;
        public int petAffection;

        // Open-World Expansion: Parkour Courses & Photography Quests
        public List<string> completedParkourIds = new List<string>();
        public List<string> completedPhotoQuestIds = new List<string>();

        // Economy: big goals ladder & permanent neighborhood investments (ProgressionGoals)
        public List<string> claimedGoalIds = new List<string>();
        public List<string> ownedInvestmentIds = new List<string>();

        // Premium Cosmetic & Luxury Non-Consumable IAP Entitlements (Unity IAP v5 / StoreKit 2 + Cloud Save synced)
        public bool ownsIapTacticalWeaponSkins;
        public int equippedTacticalWeaponSkin; // 0=Standard, 1=Gold Sovereign, 2=Cyber Neon, 3=Carbon Emerald, 4=Crimson Dragon
        public bool ownsIapLuxuryGarageBoat;
        public int equippedVipCarFinish;       // 0=Standard, 1=Gold Chrome, 2=Midnight Pearl, 3=Emerald Gloss
        public bool equipVipYachtTrim = true;
        public bool ownsIapVipPetAccessories;
        public bool equipVipPetCrown = true;
        public bool equipVipPetCollarBowtie = true;
        public List<string> processedIapOrderIds = new List<string>();

        // Open-World Neighborhood Gangs & Turf Control (community request)
        public List<string> capturedGangTurfIds = new List<string>();
        public int gangWarsWon;
        public long lastGangTributeUtc;
    }
}
