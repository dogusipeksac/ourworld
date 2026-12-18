using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Purchasing;

namespace OurWorld.Core
{
    /// <summary>
    /// Unity IAP v5.6+ StoreController manager for Our World's Non-Consumable Cosmetic &amp; Luxury Packs.
    /// Follows v5 two-step purchase contract (grant -> atomic SaveManager.TrySave -> ConfirmPurchase),
    /// duplicate transaction guard via SaveData.processedIapOrderIds, Ask-to-Buy deferred handling,
    /// Apple refund revocation handling, and mandatory iOS RestoreTransactions support.
    /// </summary>
    public sealed class OurWorldIapManager : MonoBehaviour
    {
        public static OurWorldIapManager Instance { get; private set; }

        public static OurWorldIapManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_IapManager");
            DontDestroyOnLoad(go);
            return go.AddComponent<OurWorldIapManager>();
        }

        public bool IsInitialized { get; private set; }
        public bool IsProductsLoaded { get; private set; }
        public bool IsBusy { get; private set; }
        public string LastStatusMessage { get; private set; } = string.Empty;

        public event Action OnInitialized;
        public event Action OnProductsLoaded;
        public event Action<string> OnPurchaseSuccess;
        public event Action<string, string> OnPurchaseFailed;
        public event Action<string> OnPurchaseDeferred;
        public event Action OnEntitlementsChanged;

        private StoreController _store;
        private readonly Dictionary<string, Product> _productsById = new Dictionary<string, Product>(4);
        private bool _connecting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_IAPManager");
            DontDestroyOnLoad(go);
            go.AddComponent<OurWorldIapManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeStore();
        }

        private void OnDestroy()
        {
            UnsubscribeStoreEvents();
            if (Instance == this) Instance = null;
        }

        private async void InitializeStore()
        {
            if (_connecting || IsInitialized) return;
            _connecting = true;
            try
            {
                _store = UnityIAPServices.StoreController();
                SubscribeStoreEvents();
                await _store.Connect();
            }
            catch (Exception ex)
            {
                _connecting = false;
                LastStatusMessage = ex.Message;
                Debug.LogWarning($"[OurWorldIAP] Connect exception: {ex.Message}");
            }
        }

        private void SubscribeStoreEvents()
        {
            if (_store == null) return;
            _store.OnStoreConnected += HandleStoreConnected;
            _store.OnStoreDisconnected += HandleStoreDisconnected;
            _store.OnProductsFetched += HandleProductsFetched;
            _store.OnProductsFetchFailed += HandleProductsFetchFailed;
            _store.OnPurchasesFetched += HandlePurchasesFetched;
            _store.OnPurchasesFetchFailed += HandlePurchasesFetchFailed;
            _store.OnPurchasePending += HandlePurchasePending;
            _store.OnPurchaseConfirmed += HandlePurchaseConfirmed;
            _store.OnPurchaseFailed += HandlePurchaseFailed;
            _store.OnPurchaseDeferred += HandlePurchaseDeferred;
            _store.OnCheckEntitlement += HandleCheckEntitlement;

            IAppleStoreExtendedPurchaseService applePurchase = _store.AppleStoreExtendedPurchaseService;
            if (applePurchase != null)
            {
                applePurchase.OnEntitlementRevoked += HandleAppleEntitlementRevoked;
            }
        }

        private void UnsubscribeStoreEvents()
        {
            if (_store == null) return;
            _store.OnStoreConnected -= HandleStoreConnected;
            _store.OnStoreDisconnected -= HandleStoreDisconnected;
            _store.OnProductsFetched -= HandleProductsFetched;
            _store.OnProductsFetchFailed -= HandleProductsFetchFailed;
            _store.OnPurchasesFetched -= HandlePurchasesFetched;
            _store.OnPurchasesFetchFailed -= HandlePurchasesFetchFailed;
            _store.OnPurchasePending -= HandlePurchasePending;
            _store.OnPurchaseConfirmed -= HandlePurchaseConfirmed;
            _store.OnPurchaseFailed -= HandlePurchaseFailed;
            _store.OnPurchaseDeferred -= HandlePurchaseDeferred;
            _store.OnCheckEntitlement -= HandleCheckEntitlement;

            IAppleStoreExtendedPurchaseService applePurchase = _store.AppleStoreExtendedPurchaseService;
            if (applePurchase != null)
            {
                applePurchase.OnEntitlementRevoked -= HandleAppleEntitlementRevoked;
            }
        }

        private void HandleStoreConnected()
        {
            _connecting = false;
            IsInitialized = true;
            OnInitialized?.Invoke();
            _store.FetchProducts(OurWorldIapCatalog.BuildProductDefinitions());
        }

        private void HandleStoreDisconnected(StoreConnectionFailureDescription desc)
        {
            _connecting = false;
            IsBusy = false;
            LastStatusMessage = desc != null ? desc.Message : "Store disconnected";
            Debug.LogWarning($"[OurWorldIAP] Store disconnected: {LastStatusMessage}");
        }

        private void HandleProductsFetched(List<Product> products)
        {
            _productsById.Clear();
            if (products != null)
            {
                for (int i = 0; i < products.Count; i++)
                {
                    Product p = products[i];
                    if (p != null && p.definition != null && !string.IsNullOrEmpty(p.definition.id))
                    {
                        _productsById[p.definition.id] = p;
                    }
                }
            }
            IsProductsLoaded = _productsById.Count > 0;
            OnProductsLoaded?.Invoke();

            // Fetch existing purchases on startup to keep non-consumable entitlements synchronized
            _store?.FetchPurchases();
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failure)
        {
            IsProductsLoaded = false;
            string reason = failure != null ? failure.FailureReason : "Unknown";
            LastStatusMessage = reason;
            Debug.LogWarning($"[OurWorldIAP] Products fetch failed: {reason}");
        }

        private void HandlePurchasesFetched(Orders orders)
        {
            if (orders == null) return;
            bool changed = false;
            if (orders.ConfirmedOrders != null)
            {
                for (int i = 0; i < orders.ConfirmedOrders.Count; i++)
                {
                    ConfirmedOrder order = orders.ConfirmedOrders[i];
                    Product prod = GetFirstProduct(order);
                    if (prod == null || prod.definition == null) continue;
                    if (ApplyEntitlementInSave(prod.definition.id, order.Info?.TransactionID))
                    {
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                SaveManager.Instance?.TrySave();
                ApplyAllCosmeticsLive();
                OnEntitlementsChanged?.Invoke();
            }
        }

        private void HandlePurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            string msg = failure != null ? $"{failure.FailureReason}: {failure.Message}" : "FetchPurchases failed";
            Debug.LogWarning($"[OurWorldIAP] Purchases fetch failed: {msg}");
        }

        private void HandlePurchasePending(PendingOrder pendingOrder)
        {
            Product prod = GetFirstProduct(pendingOrder);
            if (prod == null || prod.definition == null)
            {
                IsBusy = false;
                Debug.LogWarning("[OurWorldIAP] PendingOrder missing product.");
                return;
            }

            string productId = prod.definition.id;
            string txId = pendingOrder.Info != null ? pendingOrder.Info.TransactionID : string.Empty;

            // Duplicate grant prevention: skip re-granting if order ID already recorded, still confirm to clear queue
            bool isSupportTip = OurWorldIapCatalog.IsDeveloperSupport(productId);
            bool alreadyProcessed = IsOrderAlreadyProcessed(txId);
            bool alreadyOwned = !isSupportTip && IsOwned(productId);
            if (!alreadyProcessed && !alreadyOwned)
            {
                ApplyEntitlementInSave(productId, txId);
            }
            else if (!alreadyProcessed && !string.IsNullOrEmpty(txId))
            {
                RecordProcessedOrderId(txId);
            }

            // Save-before-confirm contract: NEVER confirm before local save succeeds
            bool saved = SaveManager.Instance == null || SaveManager.Instance.TrySave();
            if (!saved)
            {
                IsBusy = false;
                Debug.LogError($"[OurWorldIAP] Save failed for {productId}; leaving order unconfirmed so store re-delivers.");
                return;
            }

            ApplyAllCosmeticsLive();
            _store?.ConfirmPurchase(pendingOrder);

            IsBusy = false;
            bool en = LocalizationService.IsEnglish;
            OurWorldIapProductSpec spec = OurWorldIapCatalog.Find(productId);
            string title = spec != null ? (en ? spec.TitleEn : spec.TitleTr) : productId;
            LastStatusMessage = isSupportTip
                ? (en ? $"❤ Thank you for supporting the developer ({title})!" : $"❤ Desteğin için çok teşekkürler ({title})!")
                : (en ? $"Unlocked: {title}!" : $"Açıldı: {title}!");
            GameFeelAudio.PlayMilestoneFanfare();
            PlayerModeController.Instance?.RaiseStatusMessage(LastStatusMessage);
            OnEntitlementsChanged?.Invoke();
            OnPurchaseSuccess?.Invoke(productId);
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            switch (order)
            {
                case ConfirmedOrder _:
                    IsBusy = false;
                    break;
                case FailedOrder failedOrder:
                    IsBusy = false;
                    Debug.LogWarning($"[OurWorldIAP] ConfirmPurchase failed: {failedOrder.FailureReason} ({failedOrder.Details})");
                    break;
            }
        }

        private void HandlePurchaseFailed(FailedOrder failedOrder)
        {
            IsBusy = false;
            Product prod = GetFirstProduct(failedOrder);
            string productId = prod != null && prod.definition != null ? prod.definition.id : string.Empty;
            string reason = failedOrder != null ? failedOrder.FailureReason.ToString() : "Unknown";
            bool en = LocalizationService.IsEnglish;
            bool cancelled = failedOrder != null && failedOrder.FailureReason == PurchaseFailureReason.UserCancelled;
            LastStatusMessage = cancelled
                ? (en ? "Purchase cancelled." : "Satın alma iptal edildi.")
                : (en ? $"Purchase failed ({reason})." : $"Satın alma başarısız ({reason}).");
            OnPurchaseFailed?.Invoke(productId, reason);
        }

        private void HandlePurchaseDeferred(DeferredOrder deferredOrder)
        {
            IsBusy = false;
            Product prod = GetFirstProduct(deferredOrder);
            string productId = prod != null && prod.definition != null ? prod.definition.id : string.Empty;
            bool en = LocalizationService.IsEnglish;
            LastStatusMessage = en
                ? "Purchase pending approval (Ask-to-Buy)."
                : "Satın alma ebeveyn/mağaza onayı bekliyor.";
            OnPurchaseDeferred?.Invoke(productId);
        }

        private void HandleCheckEntitlement(Entitlement entitlement)
        {
            if (entitlement == null || entitlement.Product == null || entitlement.Product.definition == null) return;
            if (entitlement.Status == EntitlementStatus.FullyEntitled)
            {
                if (ApplyEntitlementInSave(entitlement.Product.definition.id, null))
                {
                    SaveManager.Instance?.TrySave();
                    ApplyAllCosmeticsLive();
                    OnEntitlementsChanged?.Invoke();
                }
            }
        }

        private void HandleAppleEntitlementRevoked(string productId)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || string.IsNullOrEmpty(productId)) return;
            bool changed = false;
            if (productId == OurWorldIapCatalog.TacticalWeaponSkinsId && d.ownsIapTacticalWeaponSkins)
            {
                d.ownsIapTacticalWeaponSkins = false;
                d.equippedTacticalWeaponSkin = 0;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.LuxuryGarageBoatId && d.ownsIapLuxuryGarageBoat)
            {
                d.ownsIapLuxuryGarageBoat = false;
                d.equippedVipCarFinish = 0;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.VipPetAccessoriesId && d.ownsIapVipPetAccessories)
            {
                d.ownsIapVipPetAccessories = false;
                changed = true;
            }
            if (changed)
            {
                SaveManager.Instance.TrySave();
                ApplyAllCosmeticsLive();
                OnEntitlementsChanged?.Invoke();
            }
        }

        public bool IsProductAvailable(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return false;
            return _productsById.TryGetValue(productId, out Product p) && p != null && p.availableToPurchase;
        }

        public string GetLocalizedPrice(string productId)
        {
            if (_productsById.TryGetValue(productId, out Product p) && p != null && p.metadata != null &&
                !string.IsNullOrEmpty(p.metadata.localizedPriceString))
            {
                return p.metadata.localizedPriceString;
            }
            OurWorldIapProductSpec spec = OurWorldIapCatalog.Find(productId);
            if (spec == null) return string.Empty;
            return LocalizationService.IsEnglish ? spec.FallbackPriceEn : spec.FallbackPriceTr;
        }

        public static bool IsOwned(string productId)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return false;
            if (productId == OurWorldIapCatalog.TacticalWeaponSkinsId) return d.ownsIapTacticalWeaponSkins;
            if (productId == OurWorldIapCatalog.LuxuryGarageBoatId) return d.ownsIapLuxuryGarageBoat;
            if (productId == OurWorldIapCatalog.VipPetAccessoriesId) return d.ownsIapVipPetAccessories;
            if (productId == OurWorldIapCatalog.FarmGoldenTractorId) return d.ownsIapFarmGoldenTractor;
            if (productId == OurWorldIapCatalog.FishingCaptainRodId) return d.ownsIapFishingCaptainRod;
            if (productId == OurWorldIapCatalog.AutoGoldChromeKitId) return d.ownsIapAutoGoldChromeKit;
            if (productId == OurWorldIapCatalog.SportNeonCleatsId) return d.ownsIapSportNeonCleats;
            if (productId == OurWorldIapCatalog.ValetVipTuxedoId) return d.ownsIapValetVipTuxedo;
            return false;
        }

        public void Buy(string productId)
        {
            bool en = LocalizationService.IsEnglish;
            if (string.IsNullOrEmpty(productId)) return;
            if (!OurWorldIapCatalog.IsConsumableProduct(productId) && IsOwned(productId))
            {
                LastStatusMessage = en ? "Already owned!" : "Bu pakete zaten sahipsin!";
                OnEntitlementsChanged?.Invoke();
                return;
            }
            if (_store == null || !IsInitialized)
            {
                LastStatusMessage = en ? "Connecting to store, please retry..." : "Mağazaya bağlanılıyor, lütfen tekrar dene...";
                InitializeStore();
                OnPurchaseFailed?.Invoke(productId, "StoreNotConnected");
                return;
            }

            IAppleStoreExtendedService appleExt = _store.AppleStoreExtendedService;
            if (appleExt != null && !appleExt.canMakePayments)
            {
                LastStatusMessage = en ? "In-App Purchases are restricted on this device." : "Bu cihazda uygulama içi satın alımlar kısıtlı.";
                OnPurchaseFailed?.Invoke(productId, "PurchasingUnavailable");
                return;
            }

            if (!_productsById.TryGetValue(productId, out Product product) || product == null || !product.availableToPurchase)
            {
                LastStatusMessage = en ? "Product unavailable in store right now." : "Ürün şu an mağazada erişilemiyor.";
                _store.FetchProducts(OurWorldIapCatalog.BuildProductDefinitions());
                OnPurchaseFailed?.Invoke(productId, "ProductUnavailable");
                return;
            }

            IsBusy = true;
            LastStatusMessage = en ? "Processing purchase..." : "Satın alma işleniyor...";
            _store.PurchaseProduct(product);
        }

        public void RestorePurchases(Action<bool, string> callback = null)
        {
            bool en = LocalizationService.IsEnglish;
            if (_store == null || !IsInitialized)
            {
                string msg = en ? "Store is not connected yet." : "Mağaza bağlantısı henüz hazır değil.";
                LastStatusMessage = msg;
                callback?.Invoke(false, msg);
                return;
            }

            IsBusy = true;
            LastStatusMessage = en ? "Restoring purchases..." : "Satın alımlar geri yükleniyor...";
            _store.RestoreTransactions((success, error) =>
            {
                IsBusy = false;
                if (success)
                {
                    _store.FetchPurchases();
                    foreach (Product p in _productsById.Values)
                    {
                        if (p != null) _store.CheckEntitlement(p);
                    }
                    LastStatusMessage = en ? "Purchases restored." : "Satın alımlar kontrol edildi ve geri yüklendi.";
                }
                else
                {
                    LastStatusMessage = en
                        ? $"Restore failed: {error}"
                        : $"Geri yükleme başarısız: {error}";
                }
                OnEntitlementsChanged?.Invoke();
                callback?.Invoke(success, LastStatusMessage);
            });
        }

        public static bool ApplyEntitlementInSave(string productId, string transactionId)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return false;

            bool changed = false;
            if (productId == OurWorldIapCatalog.TacticalWeaponSkinsId && !d.ownsIapTacticalWeaponSkins)
            {
                d.ownsIapTacticalWeaponSkins = true;
                if (d.equippedTacticalWeaponSkin == 0) d.equippedTacticalWeaponSkin = 1; // Auto-equip Gold Sovereign!
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.LuxuryGarageBoatId && !d.ownsIapLuxuryGarageBoat)
            {
                d.ownsIapLuxuryGarageBoat = true;
                if (d.equippedVipCarFinish == 0) d.equippedVipCarFinish = 1; // Auto-equip Gold Chrome + Underglow!
                d.equipVipYachtTrim = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.VipPetAccessoriesId && !d.ownsIapVipPetAccessories)
            {
                d.ownsIapVipPetAccessories = true;
                d.equipVipPetCrown = true;
                d.equipVipPetCollarBowtie = true;
                changed = true;
            }
            else if (OurWorldIapCatalog.IsDeveloperSupport(productId))
            {
                d.devSupportCount++;
                d.devSupportTotalTl += OurWorldIapCatalog.GetDeveloperSupportTlAmount(productId);
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.FarmGoldenTractorId && !d.ownsIapFarmGoldenTractor)
            {
                d.ownsIapFarmGoldenTractor = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.FarmSeedBundleId)
            {
                d.invFertilizer += 6;
                d.invAnimalFeed += 6;
                d.money += 500;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.FishingCaptainRodId && !d.ownsIapFishingCaptainRod)
            {
                d.ownsIapFishingCaptainRod = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.FishingLegendaryBaitId)
            {
                if (d.baitCounts == null || d.baitCounts.Length < 4) d.baitCounts = new int[4];
                d.baitCounts[2] += 10; // Shrimp
                d.baitCounts[3] += 10; // Live Garfish
                d.selectedBaitIndex = 3;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.AutoGoldChromeKitId && !d.ownsIapAutoGoldChromeKit)
            {
                d.ownsIapAutoGoldChromeKit = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SportNeonCleatsId && !d.ownsIapSportNeonCleats)
            {
                d.ownsIapSportNeonCleats = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.ValetVipTuxedoId && !d.ownsIapValetVipTuxedo)
            {
                d.ownsIapValetVipTuxedo = true;
                changed = true;
            }

            if (!string.IsNullOrEmpty(transactionId))
            {
                RecordProcessedOrderId(transactionId);
            }
            return changed;
        }

        public static void ApplyAllCosmeticsLive()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;

            if (PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan != null)
            {
                PlayerModeController.Instance.PlayerSedan.ApplyTuningFromSave(d);
            }
            LakeBoatingManager.Instance?.RefreshVipYachtVisuals();
            PetCompanionManager.Instance?.RefreshVipAccessories();
            TacticalArenaMatch.Instance?.RefreshPlayerWeaponSkinLive();
        }

        private static bool IsOrderAlreadyProcessed(string transactionId)
        {
            if (string.IsNullOrEmpty(transactionId)) return false;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null && d.processedIapOrderIds != null && d.processedIapOrderIds.Contains(transactionId);
        }

        private static void RecordProcessedOrderId(string transactionId)
        {
            if (string.IsNullOrEmpty(transactionId)) return;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            if (d.processedIapOrderIds == null) d.processedIapOrderIds = new List<string>();
            if (!d.processedIapOrderIds.Contains(transactionId))
            {
                d.processedIapOrderIds.Add(transactionId);
            }
        }

        private static Product GetFirstProduct(Order order)
        {
            if (order == null || order.CartOrdered == null) return null;
            return order.CartOrdered.Items().FirstOrDefault()?.Product;
        }
    }
}
