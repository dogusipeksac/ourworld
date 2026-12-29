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
    /// Unity IAP v5.6+ StoreController manager: game money packs, developer support, and the older packs past owners keep.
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
        public bool IsBusy { get => _busy; private set { _busy = value; if (value) _busyUntil = Time.realtimeSinceStartup + BusySeconds; } }
        /// <summary>The store cannot be reached or sent no products; <see cref="RetryStore"/> tries again.</summary>
        public bool IsStoreUnavailable { get; private set; }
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
        private bool _busy;
        private float _busyUntil, _nextRetry;
        private const float BusySeconds = 180f, RetrySeconds = 20f;
        // Paid orders the store has not been told about yet (save failed, or confirming failed while offline).
        private readonly Dictionary<string, PendingOrder> _openOrders = new Dictionary<string, PendingOrder>();
        private readonly HashSet<string> _announceLater = new HashSet<string>();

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
            IsStoreUnavailable = false;
            try
            {
                UnsubscribeStoreEvents(); // the controller is shared; a second try must not listen twice
                _store = UnityIAPServices.StoreController();
                SubscribeStoreEvents();
                await _store.Connect();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OurWorldIAP] Connect exception: {ex.Message}");
                StoreLost();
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
            IsBusy = false;
            Debug.LogWarning($"[OurWorldIAP] Store disconnected: {desc?.Message}");
            StoreLost();
        }

        private void StoreLost()
        {
            _connecting = false;
            IsInitialized = false;
            IsStoreUnavailable = true;
            OnProductsLoaded?.Invoke();
        }

        /// <summary>Connects or asks for the products again after a failure; does nothing while the store works.</summary>
        public void RetryStore()
        {
            if (!IsInitialized) InitializeStore();
            else if (!IsProductsLoaded && IsStoreUnavailable)
            {
                IsStoreUnavailable = false;
                _store.FetchProducts(OurWorldIapCatalog.BuildProductDefinitions());
            }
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
            IsStoreUnavailable = !IsProductsLoaded;
            OnProductsLoaded?.Invoke();

            // Fetch existing purchases on startup to keep non-consumable entitlements synchronized
            _store?.FetchPurchases();
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failure)
        {
            // Also raised after a good fetch when only some IDs are missing in the store (the hidden packs), so keep what came.
            IsProductsLoaded = _productsById.Count > 0;
            IsStoreUnavailable = !IsProductsLoaded;
            Debug.LogWarning($"[OurWorldIAP] Products missing from the store: {failure?.FailureReason}");
            OnProductsLoaded?.Invoke();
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
                    // Used-up products were paid out when their order was open; listing them again must not pay again.
                    if (prod == null || prod.definition == null || OurWorldIapCatalog.IsConsumableProduct(prod.definition.id)) continue;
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
            if (orders.DeferredOrders != null && orders.DeferredOrders.Count > 0) HandlePurchaseDeferred(orders.DeferredOrders[0]);
        }

        private void HandlePurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            string msg = failure != null ? $"{failure.FailureReason}: {failure.Message}" : "FetchPurchases failed";
            Debug.LogWarning($"[OurWorldIAP] Purchases fetch failed: {msg}");
        }

        private void HandlePurchasePending(PendingOrder pendingOrder)
        {
            string txId = pendingOrder?.Info?.TransactionID;
            Product prod = GetFirstProduct(pendingOrder);
            if (prod == null || prod.definition == null || string.IsNullOrEmpty(txId))
            {
                // Without an order number we could neither confirm it nor tell a repeat from a new order.
                IsBusy = false;
                LastStatusMessage = LocalizationService.IsEnglish ? "The store did not send a valid order. Nothing was added." : "Mağaza geçerli bir sipariş göndermedi. Bir şey eklenmedi.";
                Debug.LogWarning("[OurWorldIAP] PendingOrder without a product or transaction ID.");
                OnPurchaseFailed?.Invoke(prod?.definition?.id ?? string.Empty, "InvalidOrder");
                return;
            }
            _openOrders[txId] = pendingOrder;
            IsBusy = false;
            SettleOrder(txId, pendingOrder);
        }

        public enum Settlement { NotReady, AlreadyPaid, Paid }

        /// <summary>
        /// Gives an order's content at most once and writes it to disk. The order number and the content go into the same
        /// save file, so a crash leaves either both or neither. Only confirm the order with the store when the result is
        /// not NotReady; otherwise the store delivers it again.
        /// </summary>
        public static Settlement Settle(SaveData d, Func<bool> save, string productId, string txId)
        {
            if (d == null || save == null || string.IsNullOrEmpty(txId) || OurWorldIapCatalog.Find(productId) == null) return Settlement.NotReady;
            bool fresh = d.processedIapOrderIds == null || !d.processedIapOrderIds.Contains(txId);
            if (fresh) ApplyEntitlement(d, productId, txId);
            if (!save()) return Settlement.NotReady;
            return fresh ? Settlement.Paid : Settlement.AlreadyPaid;
        }

        private void SettleOrder(string txId, PendingOrder order)
        {
            SaveManager saves = SaveManager.Instance;
            string productId = GetFirstProduct(order).definition.id;
            Settlement result = saves == null ? Settlement.NotReady : Settle(saves.Data, saves.TrySave, productId, txId);
            bool en = LocalizationService.IsEnglish;
            if (result == Settlement.NotReady)
            {
                _announceLater.Add(txId);
                // Stays in _openOrders: Update tries again, and the store delivers it again after a restart.
                Debug.LogError($"[OurWorldIAP] Could not save {productId}; the order stays open.");
                LastStatusMessage = en ? "Payment received, saving is not finished yet. We will keep trying." : "Ödeme alındı ama kayıt tamamlanamadı. Tekrar denenecek.";
                OnPurchaseFailed?.Invoke(productId, "SaveFailed");
                return;
            }

            _store?.ConfirmPurchase(order);
            // The first save may have failed after the content was added, so a paid order can come back as AlreadyPaid.
            bool late = _announceLater.Remove(txId);
            if (result == Settlement.AlreadyPaid && !late) return;

            int money = OurWorldIapCatalog.GetGameMoney(productId);
            if (money > 0) saves.AnnounceMoneyAdded(money);
            ApplyAllCosmeticsLive();
            LastStatusMessage = SuccessMessage(productId, en);
            GameFeelAudio.PlayMilestoneFanfare();
            PlayerModeController.Instance?.RaiseStatusMessage(LastStatusMessage);
            OnEntitlementsChanged?.Invoke();
            OnPurchaseSuccess?.Invoke(productId);
        }

        public static string SuccessMessage(string productId, bool en)
        {
            if (OurWorldIapCatalog.IsDeveloperSupport(productId)) return en ? "Thank you so much for your support!" : "Desteğin için çok teşekkürler!";
            OurWorldIapProductSpec spec = OurWorldIapCatalog.Find(productId);
            string title = spec != null ? (en ? spec.TitleEn : spec.TitleTr) : productId;
            if (OurWorldIapCatalog.GetGameMoney(productId) > 0) return en ? $"{title} added to your wallet." : $"{title} cüzdanına eklendi.";
            return en ? $"Unlocked: {title}" : $"Açıldı: {title}";
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            IsBusy = false;
            if (order is ConfirmedOrder && order.Info != null && !string.IsNullOrEmpty(order.Info.TransactionID)) _openOrders.Remove(order.Info.TransactionID);
            else if (order is FailedOrder failed) Debug.LogWarning($"[OurWorldIAP] ConfirmPurchase failed: {failed.FailureReason} ({failed.Details})");
        }

        private void Update()
        {
            if (IsBusy && Time.realtimeSinceStartup > _busyUntil)
            {
                // The payment window went away without an answer. A late answer is still handled when it comes.
                IsBusy = false;
                LastStatusMessage = LocalizationService.IsEnglish ? "No answer from the store. If you paid, it will arrive by itself." : "Mağazadan yanıt gelmedi. Ödeme yaptıysan kendiliğinden gelir.";
                OnPurchaseFailed?.Invoke(string.Empty, "Timeout");
            }
            if (_openOrders.Count == 0 || Time.realtimeSinceStartup < _nextRetry) return;
            _nextRetry = Time.realtimeSinceStartup + RetrySeconds;
            foreach (KeyValuePair<string, PendingOrder> open in _openOrders.ToArray()) SettleOrder(open.Key, open.Value);
        }

        private void HandlePurchaseFailed(FailedOrder failedOrder)
        {
            IsBusy = false;
            Product prod = GetFirstProduct(failedOrder);
            string productId = prod != null && prod.definition != null ? prod.definition.id : string.Empty;
            PurchaseFailureReason reason = failedOrder != null ? failedOrder.FailureReason : PurchaseFailureReason.Unknown;
            LastStatusMessage = FailureMessage(reason, LocalizationService.IsEnglish);
            // An earlier paid order of this product is still open: ask the store to deliver it.
            if (reason == PurchaseFailureReason.ExistingPurchasePending || reason == PurchaseFailureReason.DuplicateTransaction || reason == PurchaseFailureReason.PurchaseMissing) _store?.FetchPurchases();
            OnPurchaseFailed?.Invoke(productId, reason.ToString());
        }

        public static string FailureMessage(PurchaseFailureReason reason, bool en)
        {
            switch (reason)
            {
                case PurchaseFailureReason.UserCancelled:
                case PurchaseFailureReason.OrderCancelled: return en ? "Purchase cancelled. You were not charged." : "Satın alma iptal edildi. Ücret alınmadı.";
                case PurchaseFailureReason.PaymentDeclined: return en ? "The payment was declined." : "Ödeme kabul edilmedi.";
                case PurchaseFailureReason.PurchasingUnavailable: return en ? "Purchases are turned off on this device." : "Bu cihazda satın alma kapalı.";
                case PurchaseFailureReason.ProductUnavailable: return en ? "This item is not in the store right now." : "Bu ürün şu an mağazada yok.";
                case PurchaseFailureReason.UserNotAuthenticated: return en ? "Sign in to your store account first." : "Önce mağaza hesabına giriş yap.";
                case PurchaseFailureReason.StoreNotConnected: return en ? "Could not reach the store. Check your internet." : "Mağazaya ulaşılamadı. İnternetini kontrol et.";
                case PurchaseFailureReason.ExistingPurchasePending:
                case PurchaseFailureReason.DuplicateTransaction:
                case PurchaseFailureReason.PurchaseMissing: return en ? "An earlier purchase is still being completed." : "Önceki satın alma henüz tamamlanıyor.";
                default: return en ? "The purchase did not go through. Please try again." : "Satın alma tamamlanamadı. Tekrar dene.";
            }
        }

        private void HandlePurchaseDeferred(DeferredOrder deferredOrder)
        {
            IsBusy = false;
            Product prod = GetFirstProduct(deferredOrder);
            string productId = prod != null && prod.definition != null ? prod.definition.id : string.Empty;
            LastStatusMessage = WaitingMessage;
            OnPurchaseDeferred?.Invoke(productId);
        }

        private static string WaitingMessage => LocalizationService.IsEnglish ? "Your payment is waiting for approval. It arrives once approved." : "Ödemen onay bekliyor. Onaylanınca kendiliğinden gelir.";

        private void HandleCheckEntitlement(Entitlement entitlement)
        {
            if (entitlement == null || entitlement.Product == null || entitlement.Product.definition == null) return;
            if (entitlement.Status == EntitlementStatus.FullyEntitled && !OurWorldIapCatalog.IsConsumableProduct(entitlement.Product.definition.id))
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
            else if (productId == OurWorldIapCatalog.SimDivingScubaId && (d.ownsIapSimDivingScuba || (d.diving != null && d.diving.specialTankOwned)))
            {
                d.ownsIapSimDivingScuba = false;
                if (d.diving != null) d.diving.specialTankOwned = false;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimAgroMasterId && d.ownsIapSimAgroMaster) { d.ownsIapSimAgroMaster = false; changed = true; }
            else if (productId == OurWorldIapCatalog.SimFishingSonarId && d.ownsIapSimFishingSonar) { d.ownsIapSimFishingSonar = false; changed = true; }
            else if (productId == OurWorldIapCatalog.SimAutoProKitId && d.ownsIapSimAutoProKit) { d.ownsIapSimAutoProKit = false; changed = true; }
            else if (productId == OurWorldIapCatalog.SimWashTurboId && d.ownsIapSimWashTurbo) { d.ownsIapSimWashTurbo = false; changed = true; }
            else if (productId == OurWorldIapCatalog.SimValetVipId && d.ownsIapSimValetVip) { d.ownsIapSimValetVip = false; changed = true; }
            else if (productId == OurWorldIapCatalog.SimParkingPilotId && d.ownsIapSimParkingPilot) { d.ownsIapSimParkingPilot = false; changed = true; }
            else if (productId == OurWorldIapCatalog.SimSportsProId && d.ownsIapSimSportsPro) { d.ownsIapSimSportsPro = false; changed = true; }
            else if (productId == OurWorldIapCatalog.SimCarRaceNitroId && d.ownsIapSimCarRaceNitro) { d.ownsIapSimCarRaceNitro = false; changed = true; }
            else if (productId == OurWorldIapCatalog.SimMotoRaceGpId && d.ownsIapSimMotoRaceGp) { d.ownsIapSimMotoRaceGp = false; changed = true; }
            else if (RevokeOutfitEntitlement(d, productId)) { changed = true; }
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

        /// <summary>The price the store sent for this player, or null while the store has not answered.</summary>
        public string GetStorePrice(string productId)
        {
            string price = !string.IsNullOrEmpty(productId) && _productsById.TryGetValue(productId, out Product p) ? p?.metadata?.localizedPriceString : null;
            return string.IsNullOrEmpty(price) ? null : price;
        }

        /// <summary>Older packs are shown only to players who already own them.</summary>
        public static bool IsVisibleInMenus(string productId) => OurWorldIapCatalog.IsOnSale(productId) || IsOwned(productId);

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

        public static bool HasSimDivingScuba  => IsOwned(OurWorldIapCatalog.SimDivingScubaId);
        public static bool HasSimAgroMaster   => IsOwned(OurWorldIapCatalog.SimAgroMasterId);
        public static bool HasSimFishingSonar => IsOwned(OurWorldIapCatalog.SimFishingSonarId);
        public static bool HasSimAutoProKit   => IsOwned(OurWorldIapCatalog.SimAutoProKitId);
        public static bool HasSimWashTurbo    => IsOwned(OurWorldIapCatalog.SimWashTurboId);
        public static bool HasSimValetVip     => IsOwned(OurWorldIapCatalog.SimValetVipId);
        public static bool HasSimParkingPilot => IsOwned(OurWorldIapCatalog.SimParkingPilotId);
        public static bool HasSimSportsPro    => IsOwned(OurWorldIapCatalog.SimSportsProId);
        public static bool HasSimCarRaceNitro => IsOwned(OurWorldIapCatalog.SimCarRaceNitroId);
        public static bool HasSimMotoRaceGp   => IsOwned(OurWorldIapCatalog.SimMotoRaceGpId);

        public static bool IsOwned(string productId)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return false;
            if (productId == OurWorldIapCatalog.SimDivingScubaId) return d.ownsIapSimDivingScuba || (d.diving != null && d.diving.specialTankOwned);
            if (productId == OurWorldIapCatalog.SimAgroMasterId) return d.ownsIapSimAgroMaster;
            if (productId == OurWorldIapCatalog.SimFishingSonarId) return d.ownsIapSimFishingSonar;
            if (productId == OurWorldIapCatalog.SimAutoProKitId) return d.ownsIapSimAutoProKit;
            if (productId == OurWorldIapCatalog.SimWashTurboId) return d.ownsIapSimWashTurbo;
            if (productId == OurWorldIapCatalog.SimValetVipId) return d.ownsIapSimValetVip;
            if (productId == OurWorldIapCatalog.SimParkingPilotId) return d.ownsIapSimParkingPilot;
            if (productId == OurWorldIapCatalog.SimSportsProId) return d.ownsIapSimSportsPro;
            if (productId == OurWorldIapCatalog.SimCarRaceNitroId) return d.ownsIapSimCarRaceNitro;
            if (productId == OurWorldIapCatalog.SimMotoRaceGpId) return d.ownsIapSimMotoRaceGp;
            if (productId == OurWorldIapCatalog.OutfitGoldTuxedoId) return d.ownsIapOutfitGoldTuxedo;
            if (productId == OurWorldIapCatalog.OutfitCyberStreetId) return d.ownsIapOutfitCyberStreet;
            if (productId == OurWorldIapCatalog.OutfitBosphorusCaptainId) return d.ownsIapOutfitBosphorusCaptain;
            if (productId == OurWorldIapCatalog.OutfitGtRacerId) return d.ownsIapOutfitGtRacer;
            if (productId == OurWorldIapCatalog.OutfitStreetKingId) return d.ownsIapOutfitStreetKing;
            if (productId == OurWorldIapCatalog.OutfitObsidianBikerId) return d.ownsIapOutfitObsidianBiker;
            if (productId == OurWorldIapCatalog.OutfitRoyalOttomanId) return d.ownsIapOutfitRoyalOttoman;
            if (productId == OurWorldIapCatalog.OutfitRivieraBossId) return d.ownsIapOutfitRivieraBoss;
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
            if (!OurWorldIapCatalog.IsOnSale(productId) || IsBusy) return;
            if (!OurWorldIapCatalog.IsConsumableProduct(productId) && IsOwned(productId))
            {
                LastStatusMessage = en ? "You already own this item." : "Bu ürüne zaten sahipsin.";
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
                        if (p != null && !OurWorldIapCatalog.IsConsumableProduct(p.definition.id)) _store.CheckEntitlement(p);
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

        private static bool ApplyEntitlementInSave(string productId, string transactionId) => ApplyEntitlement(SaveManager.Instance != null ? SaveManager.Instance.Data : null, productId, transactionId);

        private static bool ApplyEntitlement(SaveData d, string productId, string transactionId)
        {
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
            else if (OurWorldIapCatalog.GetGameMoney(productId) > 0)
            {
                d.money = (int)Math.Min(int.MaxValue, (long)d.money + OurWorldIapCatalog.GetGameMoney(productId));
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
            else if (productId == OurWorldIapCatalog.SimDivingScubaId && (!d.ownsIapSimDivingScuba || d.diving == null || !d.diving.specialTankOwned))
            {
                d.ownsIapSimDivingScuba = true;
                if (d.diving == null) d.diving = new DivingSave();
                d.diving.specialTankOwned = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimAgroMasterId && !d.ownsIapSimAgroMaster)
            {
                d.ownsIapSimAgroMaster = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimFishingSonarId && !d.ownsIapSimFishingSonar)
            {
                d.ownsIapSimFishingSonar = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimAutoProKitId && !d.ownsIapSimAutoProKit)
            {
                d.ownsIapSimAutoProKit = true;
                d.hasProObdScanner = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimWashTurboId && !d.ownsIapSimWashTurbo)
            {
                d.ownsIapSimWashTurbo = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimValetVipId && !d.ownsIapSimValetVip)
            {
                d.ownsIapSimValetVip = true;
                d.hasValetParkSensor = true;
                d.hasValetVipRadio = true;
                d.hasValetRedCarpet = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimParkingPilotId && !d.ownsIapSimParkingPilot)
            {
                d.ownsIapSimParkingPilot = true;
                if (d.parking == null) d.parking = new ParkingSave();
                d.parking.frontSensors = true;
                d.parking.rearSensors = true;
                d.parking.rearCamera = true;
                d.parking.topCamera = true;
                d.parking.guides = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimSportsProId && !d.ownsIapSimSportsPro)
            {
                d.ownsIapSimSportsPro = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimCarRaceNitroId && !d.ownsIapSimCarRaceNitro)
            {
                d.ownsIapSimCarRaceNitro = true;
                changed = true;
            }
            else if (productId == OurWorldIapCatalog.SimMotoRaceGpId && !d.ownsIapSimMotoRaceGp)
            {
                d.ownsIapSimMotoRaceGp = true;
                changed = true;
            }
            else if (GrantOutfitEntitlement(d, productId))
            {
                changed = true;
            }

            if (!string.IsNullOrEmpty(transactionId))
            {
                if (d.processedIapOrderIds == null) d.processedIapOrderIds = new List<string>();
                if (!d.processedIapOrderIds.Contains(transactionId)) d.processedIapOrderIds.Add(transactionId);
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
            if (d.ownsIapSimDivingScuba || (d.diving != null && d.diving.specialTankOwned))
            {
                OurWorld.Diving.DiveSystem.Instance?.OnSpecialTankPurchased();
            }
            PlayerModeController.Instance?.FootController?.ApplySavedAppearance();
            FishingSimulationEconomy.NotifyChanged();
            SportsCareerSimulation.NotifyChanged();
        }

        private static bool GrantOutfitEntitlement(SaveData d, string productId)
        {
            bool granted = false;
            if (productId == OurWorldIapCatalog.OutfitGoldTuxedoId && !d.ownsIapOutfitGoldTuxedo) { d.ownsIapOutfitGoldTuxedo = true; granted = true; }
            else if (productId == OurWorldIapCatalog.OutfitCyberStreetId && !d.ownsIapOutfitCyberStreet) { d.ownsIapOutfitCyberStreet = true; granted = true; }
            else if (productId == OurWorldIapCatalog.OutfitBosphorusCaptainId && !d.ownsIapOutfitBosphorusCaptain) { d.ownsIapOutfitBosphorusCaptain = true; granted = true; }
            else if (productId == OurWorldIapCatalog.OutfitGtRacerId && !d.ownsIapOutfitGtRacer) { d.ownsIapOutfitGtRacer = true; granted = true; }
            else if (productId == OurWorldIapCatalog.OutfitStreetKingId && !d.ownsIapOutfitStreetKing) { d.ownsIapOutfitStreetKing = true; granted = true; }
            else if (productId == OurWorldIapCatalog.OutfitObsidianBikerId && !d.ownsIapOutfitObsidianBiker) { d.ownsIapOutfitObsidianBiker = true; granted = true; }
            else if (productId == OurWorldIapCatalog.OutfitRoyalOttomanId && !d.ownsIapOutfitRoyalOttoman) { d.ownsIapOutfitRoyalOttoman = true; granted = true; }
            else if (productId == OurWorldIapCatalog.OutfitRivieraBossId && !d.ownsIapOutfitRivieraBoss) { d.ownsIapOutfitRivieraBoss = true; granted = true; }
            if (granted) d.equippedPremiumOutfitId = productId; // Immediately wear newly bought luxury outfit!
            return granted;
        }

        private static bool RevokeOutfitEntitlement(SaveData d, string productId)
        {
            bool revoked = false;
            if (productId == OurWorldIapCatalog.OutfitGoldTuxedoId && d.ownsIapOutfitGoldTuxedo) { d.ownsIapOutfitGoldTuxedo = false; revoked = true; }
            else if (productId == OurWorldIapCatalog.OutfitCyberStreetId && d.ownsIapOutfitCyberStreet) { d.ownsIapOutfitCyberStreet = false; revoked = true; }
            else if (productId == OurWorldIapCatalog.OutfitBosphorusCaptainId && d.ownsIapOutfitBosphorusCaptain) { d.ownsIapOutfitBosphorusCaptain = false; revoked = true; }
            else if (productId == OurWorldIapCatalog.OutfitGtRacerId && d.ownsIapOutfitGtRacer) { d.ownsIapOutfitGtRacer = false; revoked = true; }
            else if (productId == OurWorldIapCatalog.OutfitStreetKingId && d.ownsIapOutfitStreetKing) { d.ownsIapOutfitStreetKing = false; revoked = true; }
            else if (productId == OurWorldIapCatalog.OutfitObsidianBikerId && d.ownsIapOutfitObsidianBiker) { d.ownsIapOutfitObsidianBiker = false; revoked = true; }
            else if (productId == OurWorldIapCatalog.OutfitRoyalOttomanId && d.ownsIapOutfitRoyalOttoman) { d.ownsIapOutfitRoyalOttoman = false; revoked = true; }
            else if (productId == OurWorldIapCatalog.OutfitRivieraBossId && d.ownsIapOutfitRivieraBoss) { d.ownsIapOutfitRivieraBoss = false; revoked = true; }
            if (revoked && d.equippedPremiumOutfitId == productId) d.equippedPremiumOutfitId = string.Empty;
            return revoked;
        }

        private static Product GetFirstProduct(Order order)
        {
            if (order == null || order.CartOrdered == null) return null;
            return order.CartOrdered.Items().FirstOrDefault()?.Product;
        }
    }
}
