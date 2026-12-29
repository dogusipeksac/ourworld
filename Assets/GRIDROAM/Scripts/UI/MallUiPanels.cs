using System;
using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    public struct MallShopItemDef
    {
        public string NameTr;
        public string NameEn;
        public string DescTr;
        public string DescEn;
        public int Price;
        public float EnergyRestore;
        public int ReputationXp;
        public ConsumeAnimKind ConsumeAnim;
        public string SpecialUpgradeId; // "", "running_shoes", "turbo_kit", "seed_pack"
        public Color SwatchColor;
    }

    public struct MallShopCatalog
    {
        public string ShopId;
        public string TitleTr;
        public string TitleEn;
        public string SubtitleTr;
        public string SubtitleEn;
        public Color AccentColor;
        public MallShopItemDef[] Items;
    }

    /// <summary>
    /// Flagship OurWorldUiKit runtime overlays for Hamidiye Atlas AVM:
    /// 1. Panoramic Glass Elevator Floor Selector (Floors 0..4)
    /// 2. Atlas Waikiki Fashion Boutique Wardrobe Picker (8 persistent jacket styles)
    /// 3. Universal Interactive Store / Coffee / Food Court Catalog Modal (with Consume animations & upgrades!)
    /// 4. CineAtlas Movie Ticket Selector + Live Widescreen Cinema Screening Sequence!
    /// </summary>
    public sealed class MallUiPanels : MonoBehaviour
    {
        public static MallUiPanels Instance { get; private set; }

        private Canvas _canvas;
        private GameObject _root;
        private UiShell _shell;

        // Live CineAtlas Widescreen Screening Overlay
        private GameObject _cinemaRoot;
        private Image _cinemaScreenBg;
        private Text _cinemaMovieTitle;
        private Text _cinemaCaption;
        private Image _cinemaProgressFill;
        private bool _skipCinemaRequested;

        public bool IsCinemaPlaying => _cinemaRoot != null && _cinemaRoot.activeSelf;
        public void SkipCinema() => _skipCinemaRequested = true;

        private static readonly string[] OutfitNamesTr =
        {
            "Klasik Lacivert",
            "Bordo Deri",
            "Zeytin Parka",
            "Antrasit Sokak",
            "Kuzeyyaka Adası Turkuazı",
            "Safran Hardal",
            "Krem Keten",
            "Mürdüm Kadife"
        };

        private static readonly string[] OutfitNamesEn =
        {
            "Classic Navy",
            "Burgundy Leather",
            "Olive Parka",
            "Charcoal Street",
            "Kuzeyyaka Island Turquoise",
            "Saffron Ochre",
            "Cream Linen",
            "Plum Velvet"
        };

        public bool IsOpen => (_root != null && _root.activeSelf) || (_cinemaRoot != null && _cinemaRoot.activeSelf);

        public static MallUiPanels EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_MallUiPanels");
            return go.AddComponent<MallUiPanels>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildBaseShell();
            BuildCinemaOverlay();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildBaseShell()
        {
            _shell = UiShell.Create(transform, "MallPanels", 148, new Vector2(1240f, 800f), OurWorldIconId.FarmBasket, OurWorldUiKit.AccentTeal, Close, 3, 312f);
            _canvas = _shell.Root.GetComponentInParent<Canvas>(true);
            _root = _shell.Root;
        }

        private static bool En => LocalizationService.IsEnglish;

        private void Begin(string title, string sub, int columns, float cell, OurWorldIconId icon = OurWorldIconId.FarmBasket)
        {
            _shell.Title.text = UiArt.Clean(title);
            _shell.Sub.text = UiArt.Clean(sub);
            _shell.SetIcon(icon);
            _shell.Say("");
            _shell.SetMoney(SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.money : 0);
            _shell.Clear(true);
            _shell.Content.GetComponent<UiGridFill>().Set(columns, cell);
        }

        private void BuildCinemaOverlay()
        {
            _cinemaRoot = new GameObject("CinemaScreeningOverlay", typeof(RectTransform), typeof(Image));
            _cinemaRoot.transform.SetParent(_canvas.transform, false);
            RectTransform crt = (RectTransform)_cinemaRoot.transform;
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;
            _cinemaRoot.GetComponent<Image>().color = new Color(0.015f, 0.018f, 0.032f, 0.94f);

            // Giant Widescreen Cinema Projection Canvas
            GameObject screenGo = new GameObject("ProjectionScreen", typeof(RectTransform), typeof(Image));
            screenGo.transform.SetParent(_cinemaRoot.transform, false);
            RectTransform srt = (RectTransform)screenGo.transform;
            srt.anchorMin = new Vector2(0.08f, 0.22f);
            srt.anchorMax = new Vector2(0.92f, 0.84f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            _cinemaScreenBg = OurWorldUiKit.ApplyRounded(screenGo.GetComponent<Image>(), OurWorldUiKit.CardSprite, new Color(0.101f, 0.258f, 0.385f, 1f));
            OurWorldUiKit.AddHairlineBorder(screenGo.transform, OurWorldUiKit.CardOutlineSprite, new Color(1f, 0.82f, 0.32f, 0.55f));
            OurWorldUiKit.AddSoftTopGlow(screenGo.transform, OurWorldUiKit.AccentGold, 220f, 0.22f);

            // Top Cinema Badge
            GameObject badgeGo = new GameObject("CinemaBadge", typeof(RectTransform), typeof(Text));
            badgeGo.transform.SetParent(screenGo.transform, false);
            RectTransform brt = (RectTransform)badgeGo.transform;
            brt.anchorMin = new Vector2(0f, 0.72f);
            brt.anchorMax = new Vector2(1f, 0.92f);
            brt.offsetMin = new Vector2(40f, 0f);
            brt.offsetMax = new Vector2(-40f, 0f);
            _cinemaMovieTitle = badgeGo.GetComponent<Text>();
            _cinemaMovieTitle.font = OurWorldUiKit.DefaultFont;
            _cinemaMovieTitle.fontSize = 44;
            _cinemaMovieTitle.fontStyle = FontStyle.Bold;
            _cinemaMovieTitle.color = OurWorldUiKit.AccentGold;
            _cinemaMovieTitle.alignment = TextAnchor.MiddleCenter;

            // Live Subtitle / Story Beat Text
            GameObject capGo = new GameObject("CinemaCaption", typeof(RectTransform), typeof(Text));
            capGo.transform.SetParent(screenGo.transform, false);
            RectTransform capRt = (RectTransform)capGo.transform;
            capRt.anchorMin = new Vector2(0.08f, 0.16f);
            capRt.anchorMax = new Vector2(0.92f, 0.66f);
            capRt.offsetMin = Vector2.zero;
            capRt.offsetMax = Vector2.zero;
            _cinemaCaption = capGo.GetComponent<Text>();
            _cinemaCaption.font = OurWorldUiKit.DefaultFont;
            _cinemaCaption.fontSize = 30;
            _cinemaCaption.fontStyle = FontStyle.Italic;
            _cinemaCaption.color = OurWorldUiKit.TextPrimary;
            _cinemaCaption.alignment = TextAnchor.MiddleCenter;

            // Progress Bar
            GameObject progBg = new GameObject("ProgressBg", typeof(RectTransform), typeof(Image));
            progBg.transform.SetParent(_cinemaRoot.transform, false);
            RectTransform pbrt = (RectTransform)progBg.transform;
            pbrt.anchorMin = new Vector2(0.18f, 0.13f);
            pbrt.anchorMax = new Vector2(0.82f, 0.148f);
            pbrt.offsetMin = Vector2.zero;
            pbrt.offsetMax = Vector2.zero;
            OurWorldUiKit.ApplyRounded(progBg.GetComponent<Image>(), OurWorldUiKit.PillSprite, OurWorldUiKit.SurfaceBg);

            GameObject progFill = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
            progFill.transform.SetParent(progBg.transform, false);
            RectTransform pfrt = (RectTransform)progFill.transform;
            pfrt.anchorMin = Vector2.zero;
            pfrt.anchorMax = Vector2.one;
            pfrt.offsetMin = Vector2.zero;
            pfrt.offsetMax = Vector2.zero;
            _cinemaProgressFill = progFill.GetComponent<Image>();
            _cinemaProgressFill.sprite = OurWorldUiKit.PillSprite;
            _cinemaProgressFill.type = Image.Type.Filled;
            _cinemaProgressFill.fillMethod = Image.FillMethod.Horizontal;
            _cinemaProgressFill.color = OurWorldUiKit.AccentGold;

            // Skip / Exit Button
            Button skipBtn = OurWorldUiKit.CreatePillButton(
                "SkipMovieBtn", _cinemaRoot.transform, "Filmi Bitir / Salondan Çık", 22,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () => _skipCinemaRequested = true);
            RectTransform skipRt = (RectTransform)skipBtn.transform;
            skipRt.anchorMin = new Vector2(0.5f, 0.045f);
            skipRt.anchorMax = new Vector2(0.5f, 0.045f);
            skipRt.pivot = new Vector2(0.5f, 0.5f);
            skipRt.sizeDelta = new Vector2(340f, 54f);

            _cinemaRoot.SetActive(false);
        }

        // =====================================================================
        // 1. PANORAMIC ELEVATOR FLOOR SELECTOR
        // =====================================================================
        public void ShowElevatorModal(int currentFloor, Action<int> onFloorSelected)
        {
            bool en = En;
            Begin(en ? "Elevator" : "Asansör", currentFloor < 0 ? (en ? "You are in the car park" : "Otoparktasın") : (en ? $"You are on floor {currentFloor}" : currentFloor == 0 ? "Zemin kattasın" : $"{currentFloor}. kattasın"), 3, 290f, OurWorldIconId.UiCompass);
            string[] tr = { "Otopark", "Zemin Kat", "Moda ve Teknoloji", "Yemek Katı", "Sinema ve Oyun", "Teras" };
            string[] eng = { "Car Park", "Ground Floor", "Fashion and Tech", "Food Court", "Cinema and Games", "Rooftop" };
            string[] lineTr = { "Aracın burada", "Market, kahve, eczane", "Giyim, telefon, ev, kitap", "Burger, döner, pizza, künefe", "Kuzey Perde, oyun salonu", "Kafe ve manzara dürbünü" };
            string[] lineEn = { "Your car is here", "Market, coffee, pharmacy", "Clothes, phones, home, books", "Burger, doner, pizza, dessert", "Movies and game hall", "Cafe and city view" };
            OurWorldIconId[] icons = { OurWorldIconId.CarSedan, OurWorldIconId.FarmBasket, OurWorldIconId.StyleJacket, OurWorldIconId.FoodBurger, OurWorldIconId.ShopTicket, OurWorldIconId.FoodCoffee };
            Color[] tints = { OurWorldUiKit.AccentSky, OurWorldUiKit.AccentTeal, new Color(.80f, .46f, .66f), OurWorldUiKit.AccentGold, OurWorldUiKit.AccentCoral, OurWorldUiKit.AccentGreen };
            for (int f = 4; f >= -1; f--)
            {
                int floor = f, i = f + 1;
                bool here = floor == currentFloor;
                _shell.Add(new UiArt.Tile
                {
                    Name = $"FloorBtn_{floor}", Icon = icons[i], Accent = tints[i], PictureHeight = 158f, Title = en ? eng[i] : tr[i], Line = en ? lineEn[i] : lineTr[i], Highlight = here,
                    Status = new UiArt.Chip(floor < 0 ? "B1" : floor.ToString()), Button = here ? (en ? "You Are Here" : "Buradasın") : (en ? "Go" : "Çık"), ButtonOn = !here, ButtonColor = OurWorldUiKit.AccentTeal,
                    OnButton = () =>
                    {
                        Close();
                        onFloorSelected?.Invoke(floor);
                    }
                });
            }
            OpenModal();
        }

        // =====================================================================
        // 2. UNIVERSAL INTERACTIVE RETAIL / CAFE / FOOD COURT CATALOG MODAL
        // =====================================================================
        public void ShowShopMenuModal(MallShopCatalog catalog, Transform counterTransform)
        {
            bool en = En;
            string full = en ? catalog.TitleEn : catalog.TitleTr;
            int cut = full.IndexOf('·');
            Begin(cut > 0 ? full.Substring(0, cut).Trim() : full, cut > 0 ? full.Substring(cut + 1).Trim() : (en ? "Tap to buy" : "Almak için dokun"), 3, 330f);
            if (catalog.Items != null)
            {
                for (int i = 0; i < catalog.Items.Length; i++)
                {
                    MallShopItemDef item = catalog.Items[i];
                    bool owned = IsPermanentUpgradeOwned(item.SpecialUpgradeId);
                    _shell.Add(new UiArt.Tile
                    {
                        Name = $"ShopItem_{i}", Icon = OurWorldItemIcons.ResolveIconIdForText($"{item.SpecialUpgradeId} {item.NameTr} {item.NameEn} {catalog.ShopId}"),
                        Accent = item.SwatchColor.a > .05f ? item.SwatchColor : catalog.AccentColor, PictureHeight = 176f, Title = en ? item.NameEn : item.NameTr, TitleSize = 21, Line = en ? item.DescEn : item.DescTr, LineSize = 16, Done = owned,
                        Status = item.EnergyRestore > 0f ? new UiArt.Chip($"+{Mathf.RoundToInt(item.EnergyRestore)}", OurWorldIconId.UiEnergy) : (UiArt.Chip?)null,
                        Value = owned ? (UiArt.Chip?)null : new UiArt.Chip($"{item.Price} ₺", OurWorldIconId.UiCoins), Button = owned ? (en ? "Owned" : "Sahipsin") : (en ? "Buy" : "Satın Al"), ButtonOn = !owned,
                        ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => PurchaseShopItem(catalog, item, counterTransform, en)
                    });
                }
            }
            OpenModal();
        }

        private void PurchaseShopItem(MallShopCatalog catalog, MallShopItemDef item, Transform counterTransform, bool isEn)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            SaveManager sm = SaveManager.Instance;

            if (IsPermanentUpgradeOwned(item.SpecialUpgradeId))
            {
                GameFeelAudio.PlayUiClick();
                mode?.RaiseStatusMessage(isEn ? "You already own this upgrade!" : "Bu yükseltmeye zaten sahipsin!");
                return;
            }

            if (sm != null && item.Price > 0 && !sm.TrySpend(item.Price))
            {
                GameFeelAudio.PlayUiClick();
                mode?.RaiseStatusMessage(isEn ? $"Not enough money ({item.Price} ₺ needed)!" : $"Yetersiz bakiye ({item.Price} ₺ gerekli)!");
                return;
            }

            string itemName = isEn ? item.NameEn : item.NameTr;

            // Permanent Upgrades & Special Packs
            if (!string.IsNullOrEmpty(item.SpecialUpgradeId) && sm != null && sm.Data != null)
            {
                switch (item.SpecialUpgradeId)
                {
                    case "running_shoes":
                        sm.Data.hasRunningShoes = true;
                        break;
                    case "turbo_kit":
                        sm.Data.hasTurboKit = true;
                        break;
                    case "seed_pack":
                        sm.Data.invTomatoes += 2;
                        sm.Data.invStrawberries += 2;
                        break;
                    case "sunglasses":
                        sm.Data.ownsSunglasses = true;
                        sm.Data.equipSunglasses = true;
                        mode?.FootController?.ApplySavedAppearance();
                        break;
                    case "street_cap":
                        sm.Data.ownsStreetCap = true;
                        sm.Data.equipStreetCap = true;
                        mode?.FootController?.ApplySavedAppearance();
                        break;
                }
                sm.Save();
            }

            DailyQuestAndAchievementSystem.RecordMallPurchase();

            if (item.ReputationXp > 0)
            {
                NeighborhoodReputation.AddReputation(item.ReputationXp);
            }

            // Close modal FIRST so PlayerConsumeAnimator can play cleanly without modal lock
            Close();

            if (item.ConsumeAnim != ConsumeAnimKind.None && mode != null && mode.FootController != null && mode.CurrentMode == ControlMode.OnFoot)
            {
                PlayerConsumeAnimator.PlayPurchase(mode.FootController, catalog.ShopId, item.ConsumeAnim, itemName, item.EnergyRestore, counterTransform);
            }
            else if (item.EnergyRestore > 0f)
            {
                PlayerNeedsController.Instance?.RestoreEnergy(item.EnergyRestore);
            }

            GameFeelAudio.PlayCoinChime();
            if (mode != null && mode.FootController != null)
            {
                GameFeelAudio.SpawnBurst(mode.FootController.transform.position + Vector3.up * 1.25f, catalog.AccentColor, 10, 0.55f);
            }

            string bonus = item.EnergyRestore > 0f ? $" · +{Mathf.RoundToInt(item.EnergyRestore)} {(isEn ? "Energy" : "Enerji")}" : string.Empty;
            if (item.ReputationXp > 0) bonus += $" · +{item.ReputationXp} XP";
            mode?.RaiseStatusMessage(isEn
                ? $"Purchased: {itemName} (-{item.Price} ₺{bonus})"
                : $"Alındı: {itemName} (-{item.Price} ₺{bonus})");
        }

        private static bool IsPermanentUpgradeOwned(string upgradeId)
        {
            if (string.IsNullOrEmpty(upgradeId)) return false;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return false;
            if (upgradeId == "running_shoes") return d.hasRunningShoes;
            if (upgradeId == "turbo_kit") return d.hasTurboKit;
            if (upgradeId == "sunglasses") return d.ownsSunglasses;
            if (upgradeId == "street_cap") return d.ownsStreetCap;
            return false;
        }

        // =====================================================================
        // 3. ATLAS WAIKIKI FASHION BOUTIQUE WARDROBE (8 PREMIUM + 8 CLASSIC)
        // =====================================================================
        private static readonly OurWorldIconId[] PremiumOutfitIcons =
        {
            OurWorldIconId.OutfitGoldTuxedo,
            OurWorldIconId.OutfitCyberStreet,
            OurWorldIconId.OutfitBosphorusCaptain,
            OurWorldIconId.OutfitGtRacer,
            OurWorldIconId.OutfitStreetKing,
            OurWorldIconId.OutfitObsidianBiker,
            OurWorldIconId.OutfitRoyalOttoman,
            OurWorldIconId.OutfitRivieraBoss,
        };

        public void ShowBoutiqueModal()
        {
            bool en = En;
            Begin(en ? "Moda Kıyısı Boutique" : "Moda Kıyısı Butik",
                en ? "3D Designer Outfits (20–30 TL) & Classic Jackets" : "3D Özel Tasarım Kıyafetler (20–30 ₺) & Klasik Ceketler",
                4, 306f, OurWorldIconId.StyleJacket);

            OurWorldIapManager iap = OurWorldIapManager.EnsureInstance();
            iap.RetryStore();
            string activePrem = PlayerPremiumOutfitSystem.GetEquippedProductId();

            for (int i = 0; i < OurWorldIapCatalog.PremiumOutfits.Length; i++)
            {
                OurWorldIapProductSpec spec = OurWorldIapCatalog.PremiumOutfits[i];
                bool owned = OurWorldIapManager.IsOwned(spec.ProductId);
                bool wearing = owned && activePrem == spec.ProductId;
                string price = iap.GetLocalizedPrice(spec.ProductId);
                _shell.Add(new UiArt.Tile
                {
                    Name = "PremOutfit_" + spec.ProductId.Substring(spec.ProductId.LastIndexOf('.') + 1),
                    Icon = PremiumOutfitIcons[i % PremiumOutfitIcons.Length],
                    Accent = spec.AccentColor,
                    PictureHeight = 160f,
                    Title = en ? spec.TitleEn : spec.TitleTr,
                    TitleSize = 18,
                    Line = en ? spec.DescEn : spec.DescTr,
                    Highlight = wearing,
                    Done = wearing,
                    Status = new UiArt.Chip(en ? "3D PREMIUM" : "3D ÖZEL", OurWorldIconId.UiCrown),
                    Value = owned ? (UiArt.Chip?)null : new UiArt.Chip(price, OurWorldIconId.UiCoins),
                    Button = wearing ? (en ? "Wearing" : "Üzerinde") : owned ? (en ? "Wear" : "Giy") : (en ? $"Buy · {price}" : $"Satın Al · {price}"),
                    ButtonOn = true,
                    ButtonColor = wearing ? OurWorldUiKit.AccentGold : owned ? OurWorldUiKit.AccentTeal : spec.AccentColor,
                    OnButton = () =>
                    {
                        if (OurWorldIapManager.IsOwned(spec.ProductId))
                        {
                            PlayerPremiumOutfitSystem.Equip(wearing ? string.Empty : spec.ProductId, playFeedback: true);
                            ShowBoutiqueModal();
                            return;
                        }
                        iap.Buy(spec.ProductId);
                    }
                });
            }

            int current = SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.playerJacketColorIndex : 0;
            bool classicActive = string.IsNullOrEmpty(activePrem);
            string[] names = en ? OutfitNamesEn : OutfitNamesTr;
            for (int i = 0; i < PlayerFootController.JacketColorCount; i++)
            {
                int idx = i;
                bool on = classicActive && idx == current;
                Color c = PlayerFootController.GetJacketColor(idx);
                string title = idx < names.Length ? names[idx] : $"{idx + 1}";
                _shell.Add(new UiArt.Tile
                {
                    Name = $"Outfit_{idx}", Icon = OurWorldIconId.StyleJacketPlain, IconTint = Color.Lerp(c, Color.white, .12f), Accent = Color.Lerp(c, Color.white, .25f), PictureHeight = 160f, Title = title, TitleSize = 18, Highlight = on, Done = on,
                    Value = on ? (UiArt.Chip?)null : new UiArt.Chip("35 ₺", OurWorldIconId.UiCoins), Button = on ? (en ? "Wearing" : "Üzerinde") : (en ? "Wear" : "Giy"), ButtonOn = !on, ButtonColor = OurWorldUiKit.AccentGold,
                    OnButton = () => SelectOutfit(idx, title, en)
                });
            }
            OpenModal();
        }

        private void SelectOutfit(int idx, string title, bool isEn)
        {
            SaveManager sm = SaveManager.Instance;
            PlayerModeController mode = PlayerModeController.Instance;
            int currentIdx = sm != null && sm.Data != null ? sm.Data.playerJacketColorIndex : 0;
            bool wasPremium = sm != null && sm.Data != null && !string.IsNullOrEmpty(sm.Data.equippedPremiumOutfitId);

            if (!wasPremium && idx == currentIdx)
            {
                Close();
                return;
            }

            const int price = 35;
            if (sm != null && !sm.TrySpend(price))
            {
                GameFeelAudio.PlayUiClick();
                mode?.RaiseStatusMessage(isEn ? "Not enough money (35 ₺ needed)!" : "Yetersiz bakiye (35 ₺ gerekli)!");
                return;
            }

            if (sm != null && sm.Data != null)
            {
                sm.Data.equippedPremiumOutfitId = string.Empty;
                sm.Data.playerJacketColorIndex = idx;
                sm.Save();
            }
            if (mode != null && mode.FootController != null)
            {
                if (wasPremium) mode.FootController.ApplySavedAppearance();
                else mode.FootController.ApplyJacketColor(idx);
                GameFeelAudio.SpawnBurst(mode.FootController.transform.position + Vector3.up * 1.2f,
                    PlayerFootController.GetJacketColor(idx), count: 10, spread: 0.55f);
            }

            GameFeelAudio.PlayCoinChime();
            mode?.RaiseStatusMessage(isEn ? $"New style equipped: {title} (-35 ₺)" : $"Yeni stil giyildi: {title} (-35 ₺)");
            Close();
        }

        // =====================================================================
        // 4. CINEATLAS CINEMA TICKET PICKER & LIVE WIDESCREEN SCREENING
        // =====================================================================
        public void ShowCinemaModal(Action<int> onWatchMovie)
        {
            bool en = En;
            Begin(en ? "Kuzey Perde Cinema" : "Kuzey Perde Sineması", en ? "Popcorn included" : "Patlamış mısır dahil", 3, 420f, OurWorldIconId.ShopTicket);
            (string tr, string eng, string kindTr, string kindEn, string photo, OurWorldIconId icon, int price, int energy)[] movies =
            {
                ("Ada Geceleri", "Island Nights", "Romantik dram", "Romantic drama", "lighthouse", OurWorldIconId.FriendsHeart, 35, 45),
                ("Hız Tutkusu", "Velocity", "Aksiyon ve yarış", "Action and racing", "night_race", OurWorldIconId.RaceFlag, 40, 50),
                ("Boğaz'ın Gizemi", "Göksu Mystery", "Macera ve gerilim", "Adventure and thriller", "castle", OurWorldIconId.StyleSunglasses, 35, 45)
            };
            for (int i = 0; i < movies.Length; i++)
            {
                int movie = i;
                var m = movies[i];
                _shell.Add(new UiArt.Tile
                {
                    Name = $"MovieBtn_{i}", Photo = m.photo, Icon = m.icon, Accent = OurWorldUiKit.AccentCoral, PictureHeight = 240f, Title = en ? m.eng : m.tr, Line = en ? m.kindEn : m.kindTr,
                    Status = new UiArt.Chip($"+{m.energy}", OurWorldIconId.UiEnergy), Value = new UiArt.Chip($"{m.price} ₺", OurWorldIconId.UiCoins), Button = en ? "Buy Ticket" : "Bilet Al", ButtonColor = OurWorldUiKit.AccentGold,
                    OnButton = () =>
                    {
                        SaveManager sm = SaveManager.Instance;
                        if (sm != null && !sm.TrySpend(m.price))
                        {
                            GameFeelAudio.PlayUiClick();
                            _shell.Say(en ? $"The ticket costs {m.price} ₺." : $"Bilet {m.price} ₺, paran yetmiyor.");
                            return;
                        }
                        Close();
                        onWatchMovie?.Invoke(movie);
                    }
                });
            }
            OpenModal();
        }

        public void StartCinemaScreening(int movieIdx, Action onFinished)
        {
            StartCoroutine(CinemaScreeningRoutine(movieIdx, onFinished));
        }

        private IEnumerator CinemaScreeningRoutine(int movieIdx, Action onFinished)
        {
            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            string[] titlesTr = { "KUZEY PERDE · KUZEYYAKA ADASI GECELERİ", "KUZEY PERDE · AYDOS'TA HIZ TUTKUSU", "KUZEY PERDE · BOĞAZ'IN GİZEMİ" };
            string[] titlesEn = { "KUZEY PERDE · KUZEYYAKA ISLAND NIGHTS", "KUZEY PERDE · AYDOS VELOCITY", "KUZEY PERDE · BOSPHORUS MYSTERY" };
            string[][] beatsTr =
            {
                new[] { "Işıklar sönüyor... Patlamış mısırın hazır, perde açılıyor!", "Fener Adacığı ışıkları Boğaz'da parlıyor — muhteşem bir açılış sahnesi...", "Salon alkışlarla inliyor! Harika bir Kuzeyyaka Adası filmiydi." },
                new[] { "Motor sesleri tüm salonu titretiyor!", "Çamtepe virajlarında nefes kesen gece yarışı doruğa ulaşıyor...", "Bitiş çizgisi geçildi! Adrenalin dolu muhteşem final!" },
                new[] { "Sisli bir Kuzeyyaka Adası sabahında eski bir harita bulunuyor...", "Tarihi yarımadada soluksuz bir gizem çözülüyor...", "Büyük sır aydınlandı! İzleyiciler ayakta alkışlıyor!" }
            };
            string[][] beatsEn =
            {
                new[] { "Lights dimming... Popcorn ready as the Kuzey Perde curtain rises!", "Lantern Islet glows over the Göksu Strait — breathtaking cinematography...", "Applause fills the auditorium! A timeless Kuzeyyaka Island classic." },
                new[] { "Engines roar across the theater!", "Midnight drifts through the Çamtepe mountain bends hit peak speed...", "Photo finish at the line! What an adrenaline rush!" },
                new[] { "An ancient Kuzeyyaka Island map surfaces in the morning mist...", "Clues unfold across historic streets at breakneck pace...", "The grand mystery is solved! Standing ovation in the hall!" }
            };
            Color[] sceneColors =
            {
                new Color(0.108f, 0.274f, 0.407f, 1f),
                new Color(0.24f, 0.10f, 0.16f, 1f),
                new Color(0.094f, 0.243f, 0.364f, 1f)
            };

            int idx = Mathf.Clamp(movieIdx, 0, 2);
            _skipCinemaRequested = false;
            _cinemaRoot.SetActive(true);
            _cinemaMovieTitle.text = isEn ? titlesEn[idx] : titlesTr[idx];
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();

            string[] beats = isEn ? beatsEn[idx] : beatsTr[idx];
            const float totalDur = 6.0f;
            float elapsed = 0f;
            while (elapsed < totalDur && !_skipCinemaRequested)
            {
                elapsed += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(elapsed / totalDur);
                int bIdx = Mathf.Clamp(Mathf.FloorToInt(p * beats.Length), 0, beats.Length - 1);
                _cinemaCaption.text = beats[bIdx];
                _cinemaProgressFill.fillAmount = p;
                _cinemaScreenBg.color = Color.Lerp(sceneColors[bIdx], sceneColors[(bIdx + 1) % sceneColors.Length], Mathf.Repeat(p * 3f, 1f));
                yield return null;
            }

            _cinemaRoot.SetActive(false);
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.SetModalLock(this, false);
            onFinished?.Invoke();
        }

        private void OpenModal()
        {
            _root.SetActive(true);
            GameFeelAudio.PlayUiClick();
            PlayerModeController.Instance?.SetModalLock(this, true);
        }

        public void Close()
        {
            if (_root == null || !_root.activeSelf) return;
            PlayerModeController.Instance?.SetModalLock(this, false);
            _root.SetActive(false);
        }
    }
}
