using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OurWorld.Core
{
    /// <summary>
    /// Persists GRIDROAM progress locally as JSON inside Application.persistentDataPath,
    /// including economy, time of day, energy, fuel, stats, player/vehicle position,
    /// 60 s autosave, and mobile pause/quit persistence.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        /// <summary>
        /// Test hook (editor bot playtests): when true, progress is kept in memory only — nothing is written to disk
        /// and CloudSaveService does not upload, so automated runs never touch the developer's real save.
        /// </summary>
        public static bool SuppressPersistence { get; set; }

        [SerializeField] private string saveFileName = "ourworld_save.json";
        [SerializeField] private float autoSaveIntervalSeconds = 15f;

        private float _autoSaveTimer;
        private bool _suppressSceneCapture;

        public SaveData Data { get; private set; } = new SaveData();
        public int LastMoneyDelta { get; private set; }

        public event Action<SaveData> OnSaveLoaded;
        public event Action<SaveData> OnBeforeSave;
        public event Action<SaveData> OnSaveUpdated;
        public event Action<int> OnMoneyChanged;

        private const int CurrentSchemaVersion = 4;

        private string SavePath => Path.Combine(Application.persistentDataPath, saveFileName);
        private string TempSavePath => SavePath + ".tmp";
        private string BackupSavePath => SavePath + ".bak";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Load();
        }

        private void Update()
        {
            if (OurWorld.UI.MainMenuController.IsMenuActive) return;

            float unscaledDt = Time.unscaledDeltaTime;
            if (unscaledDt > 0f && unscaledDt < 1f && Data != null)
            {
                Data.totalPlayTimeSeconds += unscaledDt;
                _autoSaveTimer += unscaledDt;
                if (autoSaveIntervalSeconds > 5f && _autoSaveTimer >= autoSaveIntervalSeconds)
                {
                    _autoSaveTimer = 0f;
                    Save();
                }
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                Save();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                Save();
            }
        }

        private void OnApplicationQuit()
        {
            Save();
        }

        public void Load()
        {
            SaveData loaded = TryReadSaveFile(SavePath);
            if (loaded == null)
            {
                if (File.Exists(SavePath))
                {
                    Debug.LogWarning("[SaveManager] Primary save file was missing or corrupted; attempting backup recovery.");
                }
                loaded = TryReadSaveFile(BackupSavePath);
                if (loaded != null)
                {
                    Debug.LogWarning("[SaveManager] Successfully recovered player progress from backup (.bak).");
                }
                else
                {
                    string legacyPath = Path.Combine(Application.persistentDataPath, "gridroam_save.json");
                    loaded = TryReadSaveFile(legacyPath);
                    if (loaded != null)
                    {
                        Debug.Log("[SaveManager] Migrated legacy save file to ourworld_save.json.");
                    }
                }
            }

            if (loaded != null)
            {
                Data = loaded;
                SanitizeAndMigrateLoadedData();
            }
            else
            {
                Data = new SaveData
                {
                    sultanbeyliChainInitialized = true,
                    savedInFreeRoam = true,
                    hasVehicleKeys = true,
                    oldSitesClosed = true
                };
            }

            LastMoneyDelta = 0;
            OnSaveLoaded?.Invoke(Data);
        }

        private static SaveData TryReadSaveFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }
            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{"))
                {
                    return null;
                }
                return JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed to parse '{path}': {ex.Message}");
                return null;
            }
        }

        private void SanitizeAndMigrateLoadedData()
        {
            if (Data.completedMissionIds == null)
            {
                Data.completedMissionIds = new List<string>();
            }
            if (Data.housePaint == null)
            {
                Data.housePaint = new List<HousePaintEntry>();
            }
            if (Data.discoveredLandmarkIds == null)
            {
                Data.discoveredLandmarkIds = new List<string>();
            }
            if (Data.helpedDistrictIds == null)
            {
                Data.helpedDistrictIds = new List<string>();
            }
            if (Data.collectedMemoryIds == null)
            {
                Data.collectedMemoryIds = new List<string>();
            }
            if (Data.farmPlots == null)
            {
                Data.farmPlots = new List<FarmPlotSaveEntry>();
            }
            if (Data.houseLoot == null) Data.houseLoot = new List<HouseLootSaveEntry>();
            Data.houseLoot.RemoveAll(e => e == null || string.IsNullOrEmpty(e.stashId));
            if (Data.farmMachineJobs == null) Data.farmMachineJobs = new List<FarmMachineJobSaveEntry>();
            if (Data.farmOrders == null) Data.farmOrders = new List<FarmOrderSaveEntry>();
            for (int i = 0; i < Data.farmOrders.Count; i++)
            {
                FarmOrderSaveEntry o = Data.farmOrders[i];
                if (o == null) { Data.farmOrders[i] = new FarmOrderSaveEntry(); continue; }
                if (o.items == null) o.items = new List<int>();
                if (o.counts == null) o.counts = new List<int>();
                if (o.customerId == null) o.customerId = string.Empty;
            }
            Data.CloseOldSites();
            if (Data.bestFishName == null)
            {
                Data.bestFishName = string.Empty;
            }
            if (Data.ownedVehicleIds == null)
            {
                Data.ownedVehicleIds = new List<string>();
            }
            if (!Data.ownedVehicleIds.Contains("car_classic_sedan"))
            {
                Data.ownedVehicleIds.Add("car_classic_sedan");
            }
            if (string.IsNullOrWhiteSpace(Data.activeOwnedVehicleId))
            {
                Data.activeOwnedVehicleId = "car_classic_sedan";
            }
            if (Data.dailyQuestDate == null)
            {
                Data.dailyQuestDate = string.Empty;
            }
            if (Data.savedActiveMissionId == null)
            {
                Data.savedActiveMissionId = string.Empty;
            }
            if (!Data.sultanbeyliChainInitialized)
            {
                Data.sultanbeyliChainInitialized = true;
                Data.savedInFreeRoam = true;
                Data.savedActiveMissionId = string.Empty;
                Data.hasVehicleKeys = true;
            }
            if (Data.backpackItems == null)
            {
                Data.backpackItems = new List<BackpackItemSaveEntry>();
            }
            else
            {
                Data.backpackItems.RemoveAll(e => e == null || string.IsNullOrEmpty(e.itemId) || e.count <= 0);
            }

            // Forward-compatibility guard: never auto-reset saves written by a newer schema version!
            if (Data.schemaVersion > CurrentSchemaVersion)
            {
                Debug.LogWarning($"[SaveManager] Loaded newer save schema v{Data.schemaVersion} (app supports v{CurrentSchemaVersion}); preserving user data without reset.");
            }
            else
            {
                // Safely upgrade older schema v1 saves so new fields have valid starting defaults
                if (Data.schemaVersion < 2)
                {
                    Data.schemaVersion = 2;
                    Data.money = 250;
                    Data.energy = 80f;
                    Data.timeOfDayHours = 9.0f;
                    Data.missionSedanFuel = 0.8f;
                    Data.savedVehicleFuel = 0.8f;
                    Data.languageCode = "tr";
                    Data.hasSavedPlayerState = false;
                }

                // Clear stale world coordinates from pre-v8 map layouts so player spawns safely in Selman Sokağı
                if (Data.schemaVersion < 3)
                {
                    Data.schemaVersion = 3;
                    Data.hasSavedPlayerState = false;
                }

                // Upgrade v3 -> v4: preserve all player progress & initialize open-world reputation/collectibles
                if (Data.schemaVersion < 4)
                {
                    Data.schemaVersion = 4;
                    if (Data.completedMissionIds.Count > 0 && Data.reputationXp <= 0)
                    {
                        Data.reputationXp = Data.completedMissionIds.Count * 45;
                    }
                    if (Data.completedMissionIds.Contains("m10_mahalle_senligi") && string.IsNullOrEmpty(Data.nextMissionId))
                    {
                        Data.nextMissionId = "m11_saat_kulesi_dosyasi";
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(Data.languageCode))
            {
                Data.languageCode = "tr";
            }

            Data.money = Mathf.Max(0, Data.money);
            Data.energy = Mathf.Clamp(Data.energy, 0f, 100f);
            Data.health = Data.health <= 0.01f ? 100f : Mathf.Clamp(Data.health, 1f, 100f);
            Data.hunger = Data.hunger <= 0.01f ? 85f : Mathf.Clamp(Data.hunger, 0f, 100f);
            Data.timeOfDayHours = Mathf.Repeat(Data.timeOfDayHours, 24f);
            Data.missionSedanFuel = Mathf.Clamp01(Data.missionSedanFuel);
            Data.savedVehicleFuel = Mathf.Clamp01(Data.savedVehicleFuel);
            Data.totalPlayTimeSeconds = Mathf.Max(0f, Data.totalPlayTimeSeconds);
            if (Data.processedIapOrderIds == null) Data.processedIapOrderIds = new List<string>();
            Data.equippedTacticalWeaponSkin = Mathf.Clamp(Data.equippedTacticalWeaponSkin, 0, 4);
            Data.equippedVipCarFinish = Mathf.Clamp(Data.equippedVipCarFinish, 0, 3);
        }

        public void Save() => TrySave();

        /// <summary>Atomic save returning true only when the save file was successfully persisted.</summary>
        public bool TrySave()
        {
            if (SuppressPersistence) return true;
            try
            {
                if (!_suppressSceneCapture)
                {
                    OnBeforeSave?.Invoke(Data);
                }

                _autoSaveTimer = 0f;
                string json = JsonUtility.ToJson(Data, true);
                if (string.IsNullOrWhiteSpace(json))
                {
                    Debug.LogError("[SaveManager] Refused to write empty save payload.");
                    return false;
                }

                string dir = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                // 1. Write to temporary file on the same filesystem first
                File.WriteAllText(TempSavePath, json);

                // 2. Preserve last known good save as .bak before replacing primary
                if (File.Exists(SavePath))
                {
                    try
                    {
                        File.Replace(TempSavePath, SavePath, BackupSavePath, ignoreMetadataErrors: true);
                    }
                    catch (Exception)
                    {
                        // Mobile / cross-FS safe fallback
                        File.Copy(SavePath, BackupSavePath, overwrite: true);
                        File.Copy(TempSavePath, SavePath, overwrite: true);
                        if (File.Exists(TempSavePath)) File.Delete(TempSavePath);
                    }
                }
                else
                {
                    File.Move(TempSavePath, SavePath);
                    File.Copy(SavePath, BackupSavePath, overwrite: true);
                }

                OnSaveUpdated?.Invoke(Data);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to save progress atomically: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Replaces the whole save with an externally supplied SaveData JSON (cloud restore).
        /// Writes it to disk without capturing the current scene state. Returns false if the JSON is unusable.
        /// Raises OnSaveLoaded so listening systems re-read the new data.
        /// </summary>
        public bool ReplaceWithExternalJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{")) return false;
            SaveData parsed;
            try
            {
                parsed = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] External save JSON invalid: {ex.Message}");
                return false;
            }
            if (parsed == null) return false;

            SaveData before = Data;
            Data = parsed;
            SanitizeAndMigrateLoadedData();
            KeepPurchases(before, Data);
            LastMoneyDelta = 0;
            _suppressSceneCapture = true;
            Save();
            _suppressSceneCapture = false;
            OnMoneyChanged?.Invoke(Data.money);
            OnSaveLoaded?.Invoke(Data);
            return true;
        }

        /// <summary>
        /// Starting over or restoring a backup must not lose a paid permanent pack, and must not forget which store
        /// orders were already paid out (the same order would then give its money twice).
        /// </summary>
        public static void KeepPurchases(SaveData from, SaveData to)
        {
            if (from == null || to == null || ReferenceEquals(from, to)) return;
            if (to.processedIapOrderIds == null) to.processedIapOrderIds = new List<string>();
            if (from.processedIapOrderIds != null)
                foreach (string id in from.processedIapOrderIds)
                    if (!to.processedIapOrderIds.Contains(id)) to.processedIapOrderIds.Add(id);
            to.ownsIapTacticalWeaponSkins |= from.ownsIapTacticalWeaponSkins;
            to.ownsIapLuxuryGarageBoat |= from.ownsIapLuxuryGarageBoat;
            to.ownsIapVipPetAccessories |= from.ownsIapVipPetAccessories;
            to.ownsIapFarmGoldenTractor |= from.ownsIapFarmGoldenTractor;
            to.ownsIapFishingCaptainRod |= from.ownsIapFishingCaptainRod;
            to.ownsIapAutoGoldChromeKit |= from.ownsIapAutoGoldChromeKit;
            to.ownsIapSportNeonCleats |= from.ownsIapSportNeonCleats;
            to.ownsIapValetVipTuxedo |= from.ownsIapValetVipTuxedo;
            // Simulation Special Permanent Pro Packs (Non-Consumable)
            to.ownsIapSimDivingScuba |= from.ownsIapSimDivingScuba || (from.diving != null && from.diving.specialTankOwned);
            if (to.ownsIapSimDivingScuba)
            {
                if (to.diving == null) to.diving = new DivingSave();
                to.diving.specialTankOwned = true;
            }
            to.ownsIapSimAgroMaster |= from.ownsIapSimAgroMaster;
            to.ownsIapSimFishingSonar |= from.ownsIapSimFishingSonar;
            to.ownsIapSimAutoProKit |= from.ownsIapSimAutoProKit;
            if (to.ownsIapSimAutoProKit) to.hasProObdScanner = true;
            to.ownsIapSimWashTurbo |= from.ownsIapSimWashTurbo;
            to.ownsIapSimValetVip |= from.ownsIapSimValetVip;
            if (to.ownsIapSimValetVip)
            {
                to.hasValetParkSensor = true;
                to.hasValetVipRadio = true;
                to.hasValetRedCarpet = true;
            }
            to.ownsIapSimParkingPilot |= from.ownsIapSimParkingPilot;
            if (to.ownsIapSimParkingPilot)
            {
                if (to.parking == null) to.parking = new ParkingSave();
                to.parking.frontSensors = to.parking.rearSensors = to.parking.rearCamera = to.parking.topCamera = to.parking.guides = true;
            }
            to.ownsIapSimSportsPro |= from.ownsIapSimSportsPro;
            to.ownsIapSimCarRaceNitro |= from.ownsIapSimCarRaceNitro;
            to.ownsIapSimMotoRaceGp |= from.ownsIapSimMotoRaceGp;
            to.ownsIapOutfitGoldTuxedo |= from.ownsIapOutfitGoldTuxedo;
            to.ownsIapOutfitCyberStreet |= from.ownsIapOutfitCyberStreet;
            to.ownsIapOutfitBosphorusCaptain |= from.ownsIapOutfitBosphorusCaptain;
            to.ownsIapOutfitGtRacer |= from.ownsIapOutfitGtRacer;
            to.ownsIapOutfitStreetKing |= from.ownsIapOutfitStreetKing;
            to.ownsIapOutfitObsidianBiker |= from.ownsIapOutfitObsidianBiker;
            to.ownsIapOutfitRoyalOttoman |= from.ownsIapOutfitRoyalOttoman;
            to.ownsIapOutfitRivieraBoss |= from.ownsIapOutfitRivieraBoss;
            if (string.IsNullOrEmpty(to.equippedPremiumOutfitId) && !string.IsNullOrEmpty(from.equippedPremiumOutfitId))
            {
                to.equippedPremiumOutfitId = from.equippedPremiumOutfitId;
            }
        }

        /// <summary>Tells the HUD about money that was already added to the save and written to disk (store purchases).</summary>
        public void AnnounceMoneyAdded(int amount)
        {
            LastMoneyDelta = amount;
            OnMoneyChanged?.Invoke(Data.money);
        }

        public void AddMoney(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Data.money += amount;
            LastMoneyDelta = amount;
            AnalyticsService.LogEvent("earn_virtual_currency",
                ("virtual_currency_name", "TL"), ("value", amount),
                ("screen_name", ScreenTimeTracker.Instance != null ? ScreenTimeTracker.Instance.CurrentScreen : "unknown"));
            OnMoneyChanged?.Invoke(Data.money);
            Save();

            if (OurWorld.Player.PlayerModeController.Instance != null)
            {
                VisualEffectsManager.SpawnFloatingText(
                    OurWorld.Player.PlayerModeController.Instance.ActiveWorldPosition + Vector3.up * 2.18f,
                    $"+{amount} ₺",
                    new Color(1.00f, 0.86f, 0.28f),
                    scale: 0.96f,
                    duration: 0.95f);
            }
        }

        public bool TrySpend(int cost)
        {
            if (cost < 0)
            {
                return false;
            }
            if (cost == 0)
            {
                return true;
            }
            if (Data.money < cost)
            {
                return false;
            }

            Data.money -= cost;
            LastMoneyDelta = -cost;
            AnalyticsService.LogEvent("spend_virtual_currency",
                ("virtual_currency_name", "TL"), ("value", cost),
                ("item_name", ScreenTimeTracker.Instance != null ? ScreenTimeTracker.Instance.CurrentScreen : "unknown"));
            OnMoneyChanged?.Invoke(Data.money);
            Save();
            return true;
        }

        public bool IsMissionCompleted(string missionId)
        {
            return !string.IsNullOrEmpty(missionId) && Data.completedMissionIds.Contains(missionId);
        }

        public void MarkMissionCompleted(string missionId, string nextMissionId)
        {
            if (!string.IsNullOrEmpty(missionId) && !Data.completedMissionIds.Contains(missionId))
            {
                Data.completedMissionIds.Add(missionId);
            }

            Data.nextMissionId = nextMissionId ?? string.Empty;
            Save();
        }

        public void SetVehicleKeysUnlocked(bool unlocked)
        {
            if (Data.hasVehicleKeys == unlocked)
            {
                return;
            }

            Data.hasVehicleKeys = unlocked;
            Save();
        }

        public void SetGraphicsTier(int tierIndex)
        {
            Data.graphicsTierIndex = Mathf.Clamp(tierIndex, 0, 3);
            Save();
        }

        public void SetLanguageCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return;
            }

            Data.languageCode = code;
            Save();
        }

        public void SetHouseColor(string id, Color color)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }

            if (Data.housePaint == null)
            {
                Data.housePaint = new List<HousePaintEntry>();
            }

            for (int i = 0; i < Data.housePaint.Count; i++)
            {
                HousePaintEntry existing = Data.housePaint[i];
                if (existing != null && string.Equals(existing.houseId, id, StringComparison.Ordinal))
                {
                    existing.r = color.r;
                    existing.g = color.g;
                    existing.b = color.b;
                    Save();
                    return;
                }
            }

            Data.housePaint.Add(new HousePaintEntry
            {
                houseId = id,
                r = color.r,
                g = color.g,
                b = color.b
            });
            Save();
        }

        public bool TryGetHouseColor(string id, out Color color)
        {
            color = Color.white;
            if (string.IsNullOrEmpty(id) || Data == null || Data.housePaint == null)
            {
                return false;
            }

            for (int i = 0; i < Data.housePaint.Count; i++)
            {
                HousePaintEntry entry = Data.housePaint[i];
                if (entry != null && string.Equals(entry.houseId, id, StringComparison.Ordinal))
                {
                    color = new Color(entry.r, entry.g, entry.b, 1f);
                    return true;
                }
            }

            return false;
        }

        public void ResetSave()
        {
            SaveData before = Data;
            Data = new SaveData
            {
                sultanbeyliChainInitialized = true,
                savedInFreeRoam = true,
                hasVehicleKeys = true,
                oldSitesClosed = true
            };
            Data.ownedVehicleIds.Add("car_classic_sedan");
            KeepPurchases(before, Data);
            OurWorld.World.ShootingRangeStore.ResetAll();
            LastMoneyDelta = 0;

            if (!SuppressPersistence)
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
                if (File.Exists(BackupSavePath)) File.Delete(BackupSavePath);
                if (File.Exists(TempSavePath)) File.Delete(TempSavePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Could not delete save file: {ex.Message}");
            }

            _suppressSceneCapture = true;
            Save();
            _suppressSceneCapture = false;

            OnMoneyChanged?.Invoke(Data.money);
        }
    }
}
