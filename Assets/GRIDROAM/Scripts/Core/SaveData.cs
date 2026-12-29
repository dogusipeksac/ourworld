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
        public bool isFertilized;  // organic fertilizer applied: +55% growth speed & high Golden Harvest (2x) chance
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
        public bool isVip;         // VIP golden restaurant/bazaar contract (1.85x reward)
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
    public partial class SaveData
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
        public List<string> helpedDistrictIds = new List<string>();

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

        // Farm Phase 1b & 2: processing machines (Mandıra, Kazan, Değirmen & Yağhane, Dokuma Tezgahı) + mastery & orders
        public int invWheat;
        public int invEggplants;
        public int invCorn;
        public int invWatermelons;
        public int invGrapes;
        public int invOlives;
        public int invOliveOil;
        public int invGrapeMolasses;
        public int unlockedFarmParcels; // 0..3 expandable 3D land parcels (+6 plots each!)
        public int farmTotalRevenue;
        public int farmTotalSeedSpent;
        public int invFertilizer;
        public int invAnimalFeed;
        public int invYogurt;
        public int invCheese;
        public int invButter;
        public int invTomatoPaste;
        public int invJam;
        public int invMenemenSauce;
        public int invRoastedEggplant;
        public int invFlour;
        public int invSunflowerOil;
        public int invWoolSweater;
        public int invAnatolianRug;
        public bool hasDairyMachine;
        public bool hasKettleMachine;
        public bool hasMillMachine;
        public bool hasLoomMachine;
        public int dairyMachineLevel = 1;
        public int kettleMachineLevel = 1;
        public int millMachineLevel = 1;
        public int loomMachineLevel = 1;
        public int farmXp;
        public int farmOrderStreak;
        public List<FarmMachineJobSaveEntry> farmMachineJobs = new List<FarmMachineJobSaveEntry>();
        public List<FarmOrderSaveEntry> farmOrders = new List<FarmOrderSaveEntry>();
        public int totalFarmOrdersDelivered;
        public int totalFarmGoodsProduced;

        // Economy 2.0: Bank Savings, Micro-Loans, Credit Score (300-900) & Daily Shift Tracking
        public int bankBalance;
        public int bankLoanDebt;
        public int creditScore = 600;
        public int dailyJobsCompletedToday;
        public int lastDailyJobDay = -1;
        public int totalBankInterestEarned;

        // Locked houses / break-ins
        public List<HouseLootSaveEntry> houseLoot = new List<HouseLootSaveEntry>();
        public int totalBreakIns;
        public int totalLootMoney;

        // Look and stages of the active car (Automotive/VehicleGarage keeps them per car)
        public int carPaintIndex = -1;
        public int carPaintFinish;      // 0=Gloss, 1=Matte, 2=Metallic, 3=Chrome
        public int carRimIndex;
        public int carHeadlightMode;
        public int carNeonColorIndex;   // 0=Off, 1=Cyan, 2=Red, 3=Blue, 4=Purple, 5=Gold
        public int carWindowTintLevel;  // 0=Stock, 1=Light, 2=Dark, 3=Limo
        public int carSuspensionDrop;   // 0=Stock, 1=Sport (-4cm), 2=Stance (-8cm)
        public bool carHasSpoiler;
        public bool carHasRoofRack;
        public bool carHasAeroKit;      // Carbon front lip + side skirts
        public bool carHasSportExhaust; // Dual chrome exhaust tips
        public bool carHasTurboUpgrade;
        public bool carHasSportSuspension;
        public bool carHasNitroUpgrade;
        public int carEngineStage;      // 0..3 (ECU / Engine)
        public int carTurboStage;       // 0..3 (Turbo / Exhaust)
        public int carBrakeStage;       // 0..3 (Brakes)
        public int carSuspensionStage;  // 0..3 (Coilovers / Tires)
        public int carNitroStage;       // 0..3 (NOS)
        public int carPlateIndex;       // 0..5 custom plates
        public int totalCarsRepaired;
        public int mechanicXp;
        public int mechanicTotalRevenue;
        public int totalServiceCarsCompleted;
        public int totalCarsHandWashed;
        public bool hasProObdScanner;
        public bool hasProWashCannon;
        public bool hasDynoTuningBench;

        // Player Own Car Permanent Customizer (Auto Service "Aracım" Tab)
        public int playerCarPaintIdx = -1;
        public int playerRimsIdx = -1;
        public int playerNeonIdx = -1;
        public bool playerCarLowered;
        public bool playerCarTinted;

        // Kuzeyyaka Auto Service: jobs in progress (JSON of CustomerServiceJob, empty = none)
        public string autoServiceMechanicJobJson = "";
        public string autoServiceWashJobJson = "";

        // Phase 3: Fishing, Scuba Spearfishing & Live Fish Market Simulation
        public int invFishCount;
        public int invFishTotalValue;
        public int totalFishCaught;
        public string bestFishName = string.Empty;
        public int bestFishValue;
        public int fishingXp;
        public int fishingRodLevel = 1;    // 1..5
        public int harpoonLevel = 1;       // 1..4
        public int scubaTankLevel = 1;     // 1..4
        public int selectedBaitIndex;      // 0=Bread(free), 1=Worm, 2=Shrimp, 3=LiveGarfish
        public int[] baitCounts = new int[4];
        public int[] fishSpeciesCounts = new int[14];
        public float[] fishBestWeights = new float[14];
        public int fishTotalRevenue;
        public int totalHarpoonCatches;
        public int fishShopStockCount;
        public int fishShopStockRetailValue;
        public int fishShopPendingEarnings;
        public int fishShopTotalSold;
        public List<FarmAnimalSaveEntry> farmAnimals = new List<FarmAnimalSaveEntry>();
        public int totalCarWashes;
        public bool decorLuxurySofa;
        public bool decorMediaConsole;
        public bool decorAquarium;
        public bool decorBackyardMangal;
        public bool decorGardenLanterns;
        public bool decorFarmLounge;

        // Sports Leagues, Athlete Training & Pro Career (Football, Basketball, Volleyball, Tennis, Swimming)
        public int footballWins;
        public int footballLeagueTier; // 0=Acemi, 1=Mahalle, 2=Şampiyonlar
        public int basketballWins;
        public int basketballLeagueTier;
        public int volleyballWins;
        public int volleyballLeagueTier;
        public int tennisWins;
        public int tennisLeagueTier;
        public float bestTennisServeKmh;
        public int swimWins;
        public float bestSwim50mSeconds;
        public int athleteSpeedLevel = 1;      // 1..10
        public int athletePowerLevel = 1;      // 1..10
        public int athleteTechniqueLevel = 1;  // 1..10
        public int athleteStaminaLevel = 1;    // 1..10
        public int sportsCareerXp;
        public int sportsTotalMatchesPlayed;
        public int sportsTotalPrizeMoney;
        public int sportsSponsorTier;          // 0..4
        public bool ownsProCleats;
        public bool ownsProHoopsShoes;
        public bool ownsCarbonRacket;
        public bool ownsProSwimSuit;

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
        // Simulation Cosmetic & Starter Micro-IAPs (9.99 - 14.99 TL — legacy)
        public bool ownsIapFarmGoldenTractor;
        public bool ownsIapFishingCaptainRod;
        public bool ownsIapAutoGoldChromeKit;
        public bool ownsIapSportNeonCleats;
        public bool ownsIapValetVipTuxedo;
        // Simulation Special Permanent Pro Packs (Non-Consumable real-money IAPs)
        public bool ownsIapSimDivingScuba;
        public bool ownsIapSimAgroMaster;
        public bool ownsIapSimFishingSonar;
        public bool ownsIapSimAutoProKit;
        public bool ownsIapSimWashTurbo;
        public bool ownsIapSimValetVip;
        public bool ownsIapSimParkingPilot;
        public bool ownsIapSimSportsPro;
        public bool ownsIapSimCarRaceNitro;
        public bool ownsIapSimMotoRaceGp;
        // Premium Luxury 3D Outfits (Non-Consumable 20–30 TL IAPs)
        public bool ownsIapOutfitGoldTuxedo;
        public bool ownsIapOutfitCyberStreet;
        public bool ownsIapOutfitBosphorusCaptain;
        public bool ownsIapOutfitGtRacer;
        public bool ownsIapOutfitStreetKing;
        public bool ownsIapOutfitObsidianBiker;
        public bool ownsIapOutfitRoyalOttoman;
        public bool ownsIapOutfitRivieraBoss;
        public string equippedPremiumOutfitId = string.Empty;
        // VIP Valet Career & Upgrades
        public int valetCareerXp;
        public int valetTotalDelivered;
        public int valetPerfectParks;
        public int valetTotalEarnings;
        public bool hasValetParkSensor;
        public bool hasValetVipRadio;
        public bool hasValetRedCarpet;
        public List<string> processedIapOrderIds = new List<string>();
        public int devSupportCount;
        public int devSupportTotalTl;

        // Open-World Neighborhood Gangs & Turf Control (community request)
        public List<string> capturedGangTurfIds = new List<string>();
        public int gangWarsWon;
        public long lastGangTributeUtc;

        // Open-world careers (CareerSystem): parallel lists keyed by career id
        public List<string> careerIds = new List<string>();
        public List<int> careerXp = new List<int>();
        public List<int> careerJobs = new List<int>();

        // Living costs (LivingCostSystem): daily rent & bills charged at 08:00 in-game
        public int gameDayCount;
        public int lastLivingCostDay = -1;
        public int livingCostDebt;
        public int totalLivingCostsPaid;

        // Dispatch jobs (OpenWorldDispatchJobs): courier, roadside assistance, moving
        public int courierParcelsDelivered;
        public int roadsideCarsFixed;
        public int movingJobsDone;

        // Prison & Community Service System (PrisonSystem)
        public bool isInPrison;
        public int prisonBailAmount;
        public int prisonChoresRequired;
        public int prisonChoresCompleted;
        public int totalTimesImprisoned;

        // Mission Fun Overhaul: Best Medal per Mission ("missionId:1..3" -> 1=Bronze, 2=Silver, 3=Gold) & Stunt Stats
        public List<string> missionMedalEntries = new List<string>();
        public int totalMissionStuntCashEarned;
        public int bestMissionActionCombo;

        // Motorsport Circuits (GT Car Autodrome & MotoGP Supermoto Circuit)
        public int gtCarRacesWon;
        public float bestGtCarLapSeconds;
        public int motoGpRacesWon;
        public float bestMotoGpLapSeconds;
    }

    [Serializable]
    public sealed class FarmAnimalSaveEntry
    {
        public string id = "";
        public long nextReadyUtc;
        public bool isWellFed;
    }
}
