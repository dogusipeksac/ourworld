using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Safe-area modal shop panel for Café and Market counters:
    /// 3 energy-restoring items (Kahve 15 ₺ +25, Sandviç 22 ₺ +35, Sıcak Yemek 30 ₺ +50) + Close,
    /// animated with 0.2 s CanvasGroup fade + scale using unscaled time.
    /// </summary>
    public class ShopMenuPanel : MonoBehaviour
    {
        public static ShopMenuPanel Instance { get; private set; }

        [SerializeField] private GameObject panelRoot;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text balanceSubLabel;
        [SerializeField] private Button[] itemButtons = new Button[5];
        [SerializeField] private Text[] itemLabels = new Text[5];
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;

        private UiShell _shell;

        private enum ShopOfferKind
        {
            Energy,
            RunningShoes,
            TurboKit,
            JacketColor,
            FuelCan,
            SpecialScubaTank
        }

        private struct ShopOffer
        {
            public string LabelTr;
            public int Price;
            public ShopOfferKind Kind;
            public float Param;
            public ConsumeAnimKind ConsumeKind;
        }

        private static readonly ShopOffer[] FoodShopOffers =
        {
            new ShopOffer { LabelTr = "Türk Kahvesi · 15 ₺ (+25 Enerji)",           Price = 15, Kind = ShopOfferKind.Energy, Param = 25f,  ConsumeKind = ConsumeAnimKind.DrinkHotCup },
            new ShopOffer { LabelTr = "Soğuk Su (0.5L) · 6 ₺ (+18 Enerji)",         Price = 6,  Kind = ShopOfferKind.Energy, Param = 18f,  ConsumeKind = ConsumeAnimKind.DrinkWater },
            new ShopOffer { LabelTr = "Kaşarlı Tost · 25 ₺ (+40 Enerji)",           Price = 25, Kind = ShopOfferKind.Energy, Param = 40f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Sıcak Yemek / Pizza · 40 ₺ (+65 Enerji)",    Price = 40, Kind = ShopOfferKind.Energy, Param = 65f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Enerji İçeceği · 55 ₺ (Tam Enerji %100)",    Price = 55, Kind = ShopOfferKind.Energy, Param = 100f, ConsumeKind = ConsumeAnimKind.DrinkWater }
        };

        private static readonly ShopOffer[] GearVendorOffers =
        {
            new ShopOffer { LabelTr = "Özel Dalış Tüpü (1 Saat) · 50 ₺ (1 Saat Su Altı)", Price = 50, Kind = ShopOfferKind.SpecialScubaTank, Param = 0f, ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Koşu Ayakkabısı · 180 ₺ (Kalıcı +%22 Hız)",   Price = 180, Kind = ShopOfferKind.RunningShoes, Param = 0f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Bordo Deri Ceket · 220 ₺ (Kıyafet Değiştir)", Price = 220, Kind = ShopOfferKind.JacketColor,  Param = 1f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Zeytin Parka · 220 ₺ (Kıyafet Değiştir)",     Price = 220, Kind = ShopOfferKind.JacketColor,  Param = 2f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Antrasit Ceket · 220 ₺ (Kıyafet Değiştir)",   Price = 220, Kind = ShopOfferKind.JacketColor,  Param = 3f,  ConsumeKind = ConsumeAnimKind.None }
        };

        private static readonly ShopOffer[] AutoVendorOffers =
        {
            new ShopOffer { LabelTr = "Turbo Motor Kiti · 350 ₺ (Kalıcı +%28 Güç)",  Price = 350, Kind = ShopOfferKind.TurboKit,    Param = 0f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Acil Yakıt Bidonu · 60 ₺ (Depoyu Doldur)",    Price = 60,  Kind = ShopOfferKind.FuelCan,     Param = 0f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Klasik Lacivert Ceket · 120 ₺ (Kıyafet)",     Price = 120, Kind = ShopOfferKind.JacketColor, Param = 0f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Tamirci Kahvesi · 15 ₺ (+25 Enerji)",         Price = 15,  Kind = ShopOfferKind.Energy,      Param = 25f, ConsumeKind = ConsumeAnimKind.DrinkHotCup },
            new ShopOffer { LabelTr = "Enerji Barı · 35 ₺ (+55 Enerji)",             Price = 35,  Kind = ShopOfferKind.Energy,      Param = 55f, ConsumeKind = ConsumeAnimKind.EatFood }
        };

        private static readonly ShopOffer[] SimitVendorOffers =
        {
            new ShopOffer { LabelTr = "Sıcak Susamlı Simit · 12 ₺ (+22 Enerji)",       Price = 12, Kind = ShopOfferKind.Energy,  Param = 22f, ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "İnce Belli Demli Çay · 10 ₺ (+18 Enerji)",      Price = 10, Kind = ShopOfferKind.Energy,  Param = 18f, ConsumeKind = ConsumeAnimKind.DrinkHotCup },
            new ShopOffer { LabelTr = "Sıcak Kaşarlı Poğaça · 18 ₺ (+32 Enerji)",      Price = 18, Kind = ShopOfferKind.Energy,  Param = 32f, ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Simit + Ayran Menüsü · 24 ₺ (+44 Enerji)",      Price = 24, Kind = ShopOfferKind.Energy,  Param = 44f, ConsumeKind = ConsumeAnimKind.DrinkWater },
            new ShopOffer { LabelTr = "Büyük Termos Çay & Simit · 45 ₺ (+85 Enerji)",  Price = 45, Kind = ShopOfferKind.Energy,  Param = 85f, ConsumeKind = ConsumeAnimKind.DrinkHotCup }
        };

        private static readonly ShopOffer[] ManavOffers =
        {
            new ShopOffer { LabelTr = "Taze Portakal & Mandalina · 18 ₺ (+30 Enerji)", Price = 18, Kind = ShopOfferKind.Energy,  Param = 30f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Tarla Domatesi & Biber · 22 ₺ (+35 Enerji)",    Price = 22, Kind = ShopOfferKind.Energy,  Param = 35f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Çamtepe Elması & Muz · 28 ₺ (+45 Enerji)",        Price = 28, Kind = ShopOfferKind.Energy,  Param = 45f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Karışık Vitamin Sepeti · 42 ₺ (+75 Enerji)",    Price = 42, Kind = ShopOfferKind.Energy,  Param = 75f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Aile Boyu Manav Kasası · 60 ₺ (%100 Enerji)",   Price = 60, Kind = ShopOfferKind.Energy,  Param = 100f, ConsumeKind = ConsumeAnimKind.EatFood }
        };

        private static readonly ShopOffer[] SarkuteriOffers =
        {
            new ShopOffer { LabelTr = "Ezine Beyaz Peynir · 24 ₺ (+38 Enerji)",        Price = 24, Kind = ShopOfferKind.Energy,  Param = 38f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Gemlik Siyah Zeytin · 20 ₺ (+30 Enerji)",       Price = 20, Kind = ShopOfferKind.Energy,  Param = 30f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Kayseri Sucuklu Tost · 36 ₺ (+58 Enerji)",      Price = 36, Kind = ShopOfferKind.Energy,  Param = 58f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Taze Kaşar & Bal Kaymak · 48 ₺ (+80 Enerji)",   Price = 48, Kind = ShopOfferKind.Energy,  Param = 80f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Serpme Kahvaltı Paketi · 68 ₺ (%100 Enerji)",   Price = 68, Kind = ShopOfferKind.Energy,  Param = 100f, ConsumeKind = ConsumeAnimKind.EatFood }
        };

        private static readonly ShopOffer[] DondurmaOffers =
        {
            new ShopOffer { LabelTr = "Soğuk Su (0.5L) · 6 ₺ (+18 Enerji)",            Price = 6,  Kind = ShopOfferKind.Energy,  Param = 18f,  ConsumeKind = ConsumeAnimKind.DrinkWater },
            new ShopOffer { LabelTr = "Külah Dondurma · 15 ₺ (+24 Enerji)",            Price = 15, Kind = ShopOfferKind.Energy,  Param = 24f,  ConsumeKind = ConsumeAnimKind.EatIceCream },
            new ShopOffer { LabelTr = "Buz Gibi Yayık Ayran · 14 ₺ (+25 Enerji)",      Price = 14, Kind = ShopOfferKind.Energy,  Param = 25f,  ConsumeKind = ConsumeAnimKind.DrinkWater },
            new ShopOffer { LabelTr = "Soğuk Gazoz & Limonata · 18 ₺ (+32 Enerji)",    Price = 18, Kind = ShopOfferKind.Energy,  Param = 32f,  ConsumeKind = ConsumeAnimKind.DrinkWater },
            new ShopOffer { LabelTr = "Soğuk Enerji İçeceği · 50 ₺ (%100 Enerji)",     Price = 50, Kind = ShopOfferKind.Energy,  Param = 100f, ConsumeKind = ConsumeAnimKind.DrinkWater }
        };

        private static readonly ShopOffer[] CayOcagiOffers =
        {
            new ShopOffer { LabelTr = "İnce Belli Demli Çay · 10 ₺ (+20 Enerji)",      Price = 10, Kind = ShopOfferKind.Energy,  Param = 20f,  ConsumeKind = ConsumeAnimKind.DrinkHotCup },
            new ShopOffer { LabelTr = "Közde Türk Kahvesi · 20 ₺ (+35 Enerji)",        Price = 20, Kind = ShopOfferKind.Energy,  Param = 35f,  ConsumeKind = ConsumeAnimKind.DrinkHotCup },
            new ShopOffer { LabelTr = "Oralet / Kuşburnu · 14 ₺ (+26 Enerji)",         Price = 14, Kind = ShopOfferKind.Energy,  Param = 26f,  ConsumeKind = ConsumeAnimKind.DrinkHotCup },
            new ShopOffer { LabelTr = "Kaşarlı Karışık Tost · 32 ₺ (+55 Enerji)",      Price = 32, Kind = ShopOfferKind.Energy,  Param = 55f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Esnaf Kahvaltı Tabağı · 55 ₺ (%100 Enerji)",    Price = 55, Kind = ShopOfferKind.Energy,  Param = 100f, ConsumeKind = ConsumeAnimKind.EatFood }
        };

        private static readonly ShopOffer[] SelmanBakkalOffers =
        {
            new ShopOffer { LabelTr = "Soğuk Su (0.5L) · 6 ₺ (+18 Enerji)",            Price = 6,  Kind = ShopOfferKind.Energy,  Param = 18f,  ConsumeKind = ConsumeAnimKind.DrinkWater },
            new ShopOffer { LabelTr = "Buz Gibi Ayran · 14 ₺ (+26 Enerji)",            Price = 14, Kind = ShopOfferKind.Energy,  Param = 26f,  ConsumeKind = ConsumeAnimKind.DrinkWater },
            new ShopOffer { LabelTr = "Taze Somun Ekmek & Peynir · 18 ₺ (+32 Enerji)", Price = 18, Kind = ShopOfferKind.Energy,  Param = 32f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Şarküteri Sucuklu Tost · 35 ₺ (+58 Enerji)",    Price = 35, Kind = ShopOfferKind.Energy,  Param = 58f,  ConsumeKind = ConsumeAnimKind.EatFood },
            new ShopOffer { LabelTr = "Haftalık Market Kumanyası · 68 ₺ (Enerji+Depo)",Price = 68, Kind = ShopOfferKind.FuelCan, Param = 100f, ConsumeKind = ConsumeAnimKind.EatFood }
        };

        private static readonly ShopOffer[] HafsaTesisatOffers =
        {
            new ShopOffer { LabelTr = "Acil Yakıt Bidonu · 55 ₺ (Depoyu Doldur)",        Price = 55,  Kind = ShopOfferKind.FuelCan,      Param = 0f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Turbo & Tesisat Kiti · 320 ₺ (Kalıcı +%28 Güç)",  Price = 320, Kind = ShopOfferKind.TurboKit,     Param = 0f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Rahat Yürüyüş Ayakkabısı · 165 ₺ (+%22 Hız)",     Price = 165, Kind = ShopOfferKind.RunningShoes, Param = 0f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Zeytin İş Parkası · 200 ₺ (Kıyafet Değiştir)",    Price = 200, Kind = ShopOfferKind.JacketColor,  Param = 2f,  ConsumeKind = ConsumeAnimKind.None },
            new ShopOffer { LabelTr = "Usta İkramı Çay & Kek · 12 ₺ (+22 Enerji)",       Price = 12,  Kind = ShopOfferKind.Energy,       Param = 22f, ConsumeKind = ConsumeAnimKind.DrinkHotCup }
        };

        private ShopOffer[] GetActiveOffers()
        {
            string id = (_activeShopId ?? string.Empty).ToLowerInvariant();
            if (id.Contains("vendor_bakery") || id.Contains("simit")) return SimitVendorOffers;
            if (id.Contains("manav")) return ManavOffers;
            if (id.Contains("sarkuteri")) return SarkuteriOffers;
            if (id.Contains("dondurma")) return DondurmaOffers;
            if (id.Contains("shop_hafsa") || id.Contains("hafsa")) return HafsaTesisatOffers;
            if (id.Contains("shop_bakkal") || id.Contains("bakkal")) return SelmanBakkalOffers;
            if (id.Contains("coffee") || id.Contains("cay")) return CayOcagiOffers;
            if (id.Contains("vendor_gear")) return GearVendorOffers;
            if (id.Contains("vendor_auto")) return AutoVendorOffers;
            return FoodShopOffers;
        }

        private string _activeShopId = string.Empty;
        private int _openedFrame = -1;

        public bool IsOpen => _shell != null && _shell.Root.activeSelf;

        public void WireReferences(
            GameObject root,
            CanvasGroup group,
            Text titleTxt,
            Text balanceTxt,
            Button[] buttons,
            Text[] labels,
            Button closeBtn,
            Text closeTxt)
        {
            panelRoot = root;
            canvasGroup = group;
            titleLabel = titleTxt;
            balanceSubLabel = balanceTxt;
            itemButtons = buttons;
            itemLabels = labels;
            closeButton = closeBtn;
            closeLabel = closeTxt;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnMoneyChanged += HandleMoneyChanged;
            }

            RefreshLabels();
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnMoneyChanged -= HandleMoneyChanged;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleLanguageChanged(string _) => RefreshLabels();
        private void HandleMoneyChanged(int _) => RefreshLabels();

        public void Open(string shopId)
        {
            if (panelRoot != null) panelRoot.SetActive(false); // the old text list of the scene
            _shell ??= UiShell.Create(new GameObject("OurWorld_CounterShop").transform, "CounterShop", 160, new Vector2(1240f, 790f), OurWorldIconId.FarmBasket, OurWorldUiKit.AccentGold, Close, 3, 306f);
            _activeShopId = shopId ?? string.Empty;
            _openedFrame = Time.frameCount;
            _shell.Root.SetActive(true);
            _shell.Say("");
            RefreshLabels();
            PlayerModeController.Instance?.SetModalLock(this, true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            PlayerModeController.Instance?.SetModalLock(this, false);
            _shell.Root.SetActive(false);
        }

        private void TryBuyItem(int index)
        {
            ShopOffer[] offers = GetActiveOffers();
            if (index < 0 || index >= offers.Length || SaveManager.Instance == null)
            {
                return;
            }

            ShopOffer offer = offers[index];
            SaveData data = SaveManager.Instance.Data;

            bool en = LocalizationService.IsEnglish;
            if (offer.Kind == ShopOfferKind.RunningShoes && data.hasRunningShoes)
            {
                if (PlayerModeController.Instance != null)
                {
                    PlayerModeController.Instance.RaiseStatusMessage(en ? "You already own the running shoes!" : "Koşu ayakkabısına zaten sahipsin!");
                }
                return;
            }
            if (offer.Kind == ShopOfferKind.SpecialScubaTank)
            {
                if (OurWorld.World.FishingSimulationEconomy.HasSpecialTank)
                {
                    PlayerModeController.Instance?.RaiseStatusMessage(en ? "Special 1-Hour Scuba Tank is already active!" : "Özel 1 Saatlik Dalış Tüpü zaten aktif!");
                    return;
                }
                OurWorldIapManager iap = OurWorldIapManager.EnsureInstance();
                iap.Buy(OurWorldIapCatalog.SimDivingScubaId);
                if (!string.IsNullOrEmpty(iap.LastStatusMessage))
                    PlayerModeController.Instance?.RaiseStatusMessage(iap.LastStatusMessage);
                RefreshLabels();
                return;
            }
            if (offer.Kind == ShopOfferKind.TurboKit && data.hasTurboKit)
            {
                if (PlayerModeController.Instance != null)
                {
                    PlayerModeController.Instance.RaiseStatusMessage(en ? "Turbo Engine Kit is already installed on your car!" : "Turbo Motor Kiti aracında zaten takılı!");
                }
                return;
            }

            float disc = OurWorld.World.DynamicStreetEventManager.GetMarketDiscountMultiplier()
                         * OurWorld.World.SocialContactsAndSquadManager.GetActiveShopDiscountMultiplier();
            int finalPrice = Mathf.Max(1, Mathf.RoundToInt(offer.Price * disc));
            if (!SaveManager.Instance.TrySpend(finalPrice))
            {
                if (PlayerModeController.Instance != null)
                {
                    PlayerModeController.Instance.RaiseStatusMessage(LocalizationService.Tr("ui.shop.no_money", "Yetersiz bakiye!"));
                }
                return;
            }

            GameFeelAudio.PlayCoinChime();
            if (PlayerModeController.Instance != null)
            {
                GameFeelAudio.SpawnBurst(PlayerModeController.Instance.ActiveWorldPosition + Vector3.up * 1.25f, new Color(0.98f, 0.82f, 0.28f), count: 10, spread: 0.45f);
            }

            string feedback = en ? "Purchased!" : "Satın alındı!";
            bool triggerConsumeAnim = false;
            switch (offer.Kind)
            {
                case ShopOfferKind.Energy:
                    if (offer.ConsumeKind != ConsumeAnimKind.None &&
                        PlayerModeController.Instance != null &&
                        PlayerModeController.Instance.FootController != null &&
                        PlayerModeController.Instance.CurrentMode == ControlMode.OnFoot)
                    {
                        triggerConsumeAnim = true;
                        feedback = en ? "Picking off the shelf..." : "Raftan alınıyor...";
                    }
                    else
                    {
                        if (PlayerNeedsController.Instance != null)
                        {
                            PlayerNeedsController.Instance.RestoreEnergy(offer.Param);
                        }
                        feedback = en ? $"Enjoy! +{Mathf.RoundToInt(offer.Param)} Energy" : $"Afiyet olsun! +{Mathf.RoundToInt(offer.Param)} Enerji";
                    }
                    break;

                case ShopOfferKind.RunningShoes:
                    data.hasRunningShoes = true;
                    SaveManager.Instance.Save();
                    feedback = en ? "Running Shoes purchased! Sprint speed permanently +22%." : "Koşu Ayakkabısı alındı! Koşma hızın kalıcı olarak +%22 arttı.";
                    break;

                case ShopOfferKind.TurboKit:
                    data.hasTurboKit = true;
                    SaveManager.Instance.Save();
                    feedback = en ? "Turbo Engine Kit installed! Car torque & speed permanently +28%." : "Turbo Motor Kiti takıldı! Araç tork ve hızı kalıcı olarak +%28 arttı.";
                    break;

                case ShopOfferKind.JacketColor:
                    int colorIdx = Mathf.RoundToInt(offer.Param);
                    data.playerJacketColorIndex = colorIdx;
                    SaveManager.Instance.Save();
                    if (PlayerModeController.Instance != null && PlayerModeController.Instance.FootController != null)
                    {
                        PlayerModeController.Instance.FootController.ApplyJacketColor(colorIdx);
                    }
                    feedback = en ? "Equipped your new jacket! Looking sharp." : "Yeni ceketin üzerine giyildi! Harika görünüyor.";
                    break;

                case ShopOfferKind.FuelCan:
                    if (offer.Param > 0f && PlayerNeedsController.Instance != null)
                    {
                        PlayerNeedsController.Instance.RestoreEnergy(offer.Param);
                    }
                    if (PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan != null)
                    {
                        PlayerModeController.Instance.PlayerSedan.SetFuel(1f);
                    }
                    data.missionSedanFuel = 1f;
                    SaveManager.Instance.Save();
                    feedback = en ? "Sedan fuel tank refilled to 100%!" : "Sedan yakıt deposu %100 dolduruldu!";
                    break;
            }

            RefreshLabels();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(feedback);
            }

            if (triggerConsumeAnim && PlayerModeController.Instance != null && PlayerModeController.Instance.FootController != null)
            {
                string capturedShopId = _activeShopId;
                Close();
                PlayerConsumeAnimator.PlayPurchase(
                    PlayerModeController.Instance.FootController,
                    capturedShopId,
                    offer.ConsumeKind,
                    offer.LabelTr,
                    offer.Param);
            }
        }

        private static readonly (string id, string tr, string en, string subTr, string subEn)[] Shops =
        {
            ("vendor_bakery", "Hasan Usta", "Hasan Usta", "Simit ve çay", "Simit and tea"), ("simit", "Hasan Usta", "Hasan Usta", "Simit ve çay", "Simit and tea"),
            ("manav", "Selman Manav", "Selman Greengrocer", "Taze meyve ve sebze", "Fresh fruit and vegetables"), ("sarkuteri", "Selman Şarküteri", "Selman Deli", "Peynir, zeytin, sucuk", "Cheese, olives, sausage"),
            ("dondurma", "Soğuk Dolap", "Cold Drinks", "İçecek ve dondurma", "Drinks and ice cream"), ("hafsa", "Hafsa Nalbur", "Hafsa Hardware", "Tesisat ve araç", "Tools and car parts"),
            ("bakkal", "Selman Bakkal", "Selman Grocery", "Mahallenin bakkalı", "Your corner shop"), ("coffee", "Çay Ocağı", "Tea House", "Rıza Abi", "Rıza Abi"), ("cay", "Çay Ocağı", "Tea House", "Rıza Abi", "Rıza Abi"),
            ("vendor_gear", "Kerem'in Tezgâhı", "Kerem's Stall", "Giyim ve spor", "Clothes and sport"), ("vendor_auto", "Tarık Oto", "Tarık Auto", "Parça ve modifiye", "Parts and tuning"),
            ("market", "Selman Bakkal", "Selman Grocery", "Mahallenin bakkalı", "Your corner shop"), ("pizza", "Çınarlı Fırın", "Çınarlı Bakery", "Pide ve pizza", "Pide and pizza")
        };

        private static readonly System.Collections.Generic.Dictionary<string, string> OfferNamesEn = new System.Collections.Generic.Dictionary<string, string>
        {
            ["Türk Kahvesi"] = "Turkish Coffee", ["Soğuk Su (0.5L)"] = "Cold Water", ["Kaşarlı Tost"] = "Cheese Toast", ["Sıcak Yemek / Pizza"] = "Hot Pizza", ["Enerji İçeceği"] = "Energy Drink",
            ["Özel Dalış Tüpü (1 Saat)"] = "Special 1-Hour Scuba Tank",
            ["Koşu Ayakkabısı"] = "Running Shoes", ["Bordo Deri Ceket"] = "Burgundy Jacket", ["Zeytin Parka"] = "Olive Parka", ["Antrasit Ceket"] = "Charcoal Jacket", ["Soğuk Meyve Suyu"] = "Cold Fruit Juice",
            ["Turbo Motor Kiti"] = "Turbo Kit", ["Acil Yakıt Bidonu"] = "Fuel Can", ["Klasik Lacivert Ceket"] = "Navy Jacket", ["Tamirci Kahvesi"] = "Mechanic's Coffee", ["Enerji Barı"] = "Energy Bar",
            ["Sıcak Susamlı Simit"] = "Hot Sesame Simit", ["İnce Belli Demli Çay"] = "Turkish Tea", ["Sıcak Kaşarlı Poğaça"] = "Cheese Pastry", ["Simit + Ayran Menüsü"] = "Simit and Ayran", ["Büyük Termos Çay & Simit"] = "Tea Flask and Simit",
            ["Taze Portakal & Mandalina"] = "Fresh Oranges", ["Tarla Domatesi & Biber"] = "Tomatoes and Peppers", ["Çamtepe Elması & Muz"] = "Apples and Bananas", ["Karışık Vitamin Sepeti"] = "Vitamin Basket", ["Aile Boyu Manav Kasası"] = "Family Fruit Crate",
            ["Ezine Beyaz Peynir"] = "White Cheese", ["Gemlik Siyah Zeytin"] = "Black Olives", ["Kayseri Sucuklu Tost"] = "Sausage Toast", ["Taze Kaşar & Bal Kaymak"] = "Cheese, Honey and Cream", ["Serpme Kahvaltı Paketi"] = "Full Breakfast",
            ["Külah Dondurma"] = "Ice Cream Cone", ["Buz Gibi Yayık Ayran"] = "Ice Cold Ayran", ["Soğuk Gazoz & Limonata"] = "Soda and Lemonade", ["Soğuk Enerji İçeceği"] = "Cold Energy Drink", ["Közde Türk Kahvesi"] = "Coal Brewed Coffee",
            ["Oralet / Kuşburnu"] = "Rosehip Tea", ["Kaşarlı Karışık Tost"] = "Mixed Toast", ["Esnaf Kahvaltı Tabağı"] = "Breakfast Plate", ["Buz Gibi Ayran"] = "Ice Cold Ayran", ["Taze Somun Ekmek & Peynir"] = "Bread and Cheese",
            ["Şarküteri Sucuklu Tost"] = "Sausage Toast", ["Haftalık Market Kumanyası"] = "Weekly Groceries", ["Turbo & Tesisat Kiti"] = "Turbo Kit", ["Rahat Yürüyüş Ayakkabısı"] = "Walking Shoes", ["Zeytin İş Parkası"] = "Olive Work Parka", ["Usta İkramı Çay & Kek"] = "Tea and Cake"
        };

        private static string OfferName(ShopOffer o, bool en)
        {
            int i = o.LabelTr.IndexOf(" · ", System.StringComparison.Ordinal);
            string tr = i > 0 ? o.LabelTr.Substring(0, i) : o.LabelTr;
            return en && OfferNamesEn.TryGetValue(tr, out string e) ? e : tr;
        }

        public void RefreshLabels()
        {
            if (!IsOpen) return;
            bool en = LocalizationService.IsEnglish;
            string id = _activeShopId.ToLowerInvariant();
            _shell.Title.text = en ? "Street Shops" : "Mahalle Esnafı";
            _shell.Sub.text = "";
            foreach (var s in Shops)
                if (id.Contains(s.id)) { _shell.Title.text = en ? s.en : s.tr; _shell.Sub.text = en ? s.subEn : s.subTr; break; }

            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int money = data != null ? data.money : 0;
            _shell.SetMoney(money);
            _shell.Clear();
            float disc = OurWorld.World.DynamicStreetEventManager.GetMarketDiscountMultiplier() * OurWorld.World.SocialContactsAndSquadManager.GetActiveShopDiscountMultiplier();
            ShopOffer[] offers = GetActiveOffers();
            for (int i = 0; i < offers.Length; i++)
            {
                int index = i;
                ShopOffer o = offers[i];
                bool isSpecialIap = o.Kind == ShopOfferKind.SpecialScubaTank;
                bool owned = data != null && ((o.Kind == ShopOfferKind.RunningShoes && data.hasRunningShoes) || (o.Kind == ShopOfferKind.TurboKit && data.hasTurboKit) || (isSpecialIap && OurWorld.World.FishingSimulationEconomy.HasSpecialTank));
                int price = isSpecialIap ? OurWorld.World.FishingSimulationEconomy.SpecialTankCost : Mathf.Max(1, Mathf.RoundToInt(o.Price * disc));
                string iapPrice = isSpecialIap
                    ? (OurWorldIapManager.Instance != null ? OurWorldIapManager.Instance.GetLocalizedPrice(OurWorldIapCatalog.SimDivingScubaId) : "₺50")
                    : null;
                bool jacket = o.Kind == ShopOfferKind.JacketColor;
                Color tint = jacket ? Color.Lerp(PlayerFootController.GetJacketColor(Mathf.RoundToInt(o.Param)), Color.white, .25f)
                    : isSpecialIap ? OurWorldUiKit.AccentGold
                    : o.ConsumeKind == ConsumeAnimKind.DrinkWater ? OurWorldUiKit.AccentSky : o.ConsumeKind == ConsumeAnimKind.EatFood ? OurWorldUiKit.AccentGold : o.ConsumeKind == ConsumeAnimKind.None ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentCoral;
                string line = isSpecialIap ? (en ? "1-hr air, faster swim & +50% dive rewards (Store)" : "1 saat oksijen, hızlı yüzme ve +%50 ödül (Mağaza)")
                    : o.Kind == ShopOfferKind.RunningShoes ? (en ? "Run 22% faster, for good" : "Kalıcı olarak %22 hızlı koş") : o.Kind == ShopOfferKind.TurboKit ? (en ? "Car power +28%, for good" : "Araç gücü kalıcı +%28")
                    : jacket ? (en ? "Changes your outfit" : "Kıyafetini değiştirir") : o.Kind == ShopOfferKind.FuelCan ? (en ? "Fills your tank" : "Depoyu doldurur") : o.ConsumeKind == ConsumeAnimKind.EatFood || o.ConsumeKind == ConsumeAnimKind.EatIceCream ? (en ? "Eat it now" : "Hemen yenir") : (en ? "Drink it now" : "Hemen içilir");
                _shell.Add(new UiArt.Tile
                {
                    Name = "Offer_" + i, Icon = jacket ? OurWorldIconId.StyleJacketPlain : OurWorldItemIcons.ResolveIconIdForText(o.LabelTr), IconTint = jacket ? tint : (Color?)null, Accent = tint, PictureHeight = 158f, Title = OfferName(o, en), TitleSize = 21, Line = line, Done = owned,
                    Status = o.Kind == ShopOfferKind.Energy ? new UiArt.Chip($"+{Mathf.RoundToInt(o.Param)}", OurWorldIconId.UiEnergy) : isSpecialIap ? new UiArt.Chip(en ? "STORE · PRO" : "ÖZEL · MAĞAZA", OurWorldIconId.UiCrown, OurWorldUiKit.AccentGold) : (UiArt.Chip?)null,
                    Value = owned ? (UiArt.Chip?)null : new UiArt.Chip(isSpecialIap ? iapPrice : $"{price} ₺", isSpecialIap ? OurWorldIconId.UiCrown : OurWorldIconId.UiCoins),
                    Button = owned ? (en ? "Owned" : "Sahipsin") : isSpecialIap ? (en ? $"Buy · {iapPrice}" : $"Al · {iapPrice}") : money >= price ? (en ? "Buy" : "Satın Al") : (en ? "Not Enough Money" : "Paran Yetmiyor"),
                    ButtonOn = !owned && (isSpecialIap || money >= price), ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => TryBuyItem(index)
                });
            }
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _openedFrame) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) { TryBuyItem(0); return; }
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) { TryBuyItem(1); return; }
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) { TryBuyItem(2); return; }
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) { TryBuyItem(3); return; }
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) { TryBuyItem(4); }
        }
    }
}
