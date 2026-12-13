using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Mobile-ergonomic Farm & Bostan Management Hub:
    /// - Shows Farm Mastery Level (Lv.1-10) & Daily Hot Demand Crop (+45% market price)
    /// - Switch active planting seed across all 6 crops (Tomato, Pepper, Strawberry, Sunflower, Wheat, Eggplant)
    /// - Inspect live Farm Basket (raw + artisan goods), Sell All, or jump straight to Workshop & Orders
    /// - Buy livestock (Chickens, Sheep, Cows), Auto-Sprinklers, Organic Fertilizer (x3) & Animal Feed (x4)
    /// </summary>
    public sealed class FarmPanelController : MonoBehaviour
    {
        public static FarmPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private const int SeedCount = 6;

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;

        private Text _titleText;
        private Text _masteryText;
        private Text _moneyText;
        private Text _seedHeaderText;
        private Text _invHeaderText;
        private Text _invSummaryText;
        private Text _sellBtnText;
        private Text _workshopBtnText;
        private Text _upgradeHeaderText;
        private Text _statusFooterText;

        private readonly Image[] _seedBtnBgs = new Image[SeedCount];
        private readonly Text[] _seedBtnLabels = new Text[SeedCount];

        private Text _chickenBtnText;
        private Text _sheepBtnText;
        private Text _cowBtnText;
        private Text _sprinklerBtnText;
        private Text _fertilizerBtnText;
        private Text _feedBtnText;

        private static readonly Color CardBg = new Color(0.102f, 0.148f, 0.228f, 0.95f);
        private static readonly Color CardActive = new Color(0.095f, 0.36f, 0.34f, 0.98f);
        private static readonly Color AccentTeal = new Color(0.14f, 0.74f, 0.66f, 1f);
        private static readonly Color AccentGold = new Color(0.98f, 0.78f, 0.28f, 1f);
        private static readonly Color TextLight = new Color(0.96f, 0.98f, 1f, 1f);

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        public static FarmPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_FarmPanelController");
            return go.AddComponent<FarmPanelController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUi();
        }

        private void OnEnable()
        {
            FarmEconomyManager.OnFarmDataChanged += RefreshAll;
        }

        private void OnDisable()
        {
            FarmEconomyManager.OnFarmDataChanged -= RefreshAll;
            if (IsOpen && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            if (_panelRoot == null) BuildUi();
            IsOpen = true;
            _panelRoot.SetActive(true);
            if (_statusFooterText != null) _statusFooterText.text = string.Empty;
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, true);
            }
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
            GameFeelAudio.PlayUiClick();
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);

            _canvasObj = new GameObject("Canvas_OurWorld_FarmPanel");
            _canvasObj.layer = LayerMask.NameToLayer("UI");
            _canvasObj.transform.SetParent(transform, false);
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 190;

            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            OurWorldUiKit.EnsureInitialized();
            _panelRoot = new GameObject("FarmModalRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            // Centered spacious rounded card
            GameObject card = CreateRect("Card", _panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1280f, 820f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.60f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentTeal, heightPx: 140f, alpha: 0.14f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentTeal.r, AccentTeal.g, AccentTeal.b, 0.34f));

            // Top bar: Title + Mastery/HotDemand + Wallet Pill + Close X
            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -14f), new Vector2(760f, 38f), 28, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _masteryText = CreateText("MasteryLine", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -52f), new Vector2(920f, 28f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject moneyPill = CreateRect("MoneyPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-98f, -24f), new Vector2(190f, 44f), new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.14f), OurWorldUiKit.PillSprite);
            OurWorldUiKit.AddHairlineBorder(moneyPill.transform, OurWorldUiKit.PillOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.36f));
            _moneyText = OurWorldUiKit.CreateStretchText("Money", moneyPill.transform, "₺ 0", 24, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton(
                "BtnClose", card.transform, OurWorldUiKit.IconClose,
                diameter: 46f, iconSize: 18f,
                bgColor: new Color(0.14f, 0.19f, 0.27f, 0.94f),
                iconColor: OurWorldUiKit.TextSecondary,
                borderColor: OurWorldUiKit.BorderSubtle,
                onClick: Close);
            RectTransform closeRt = (RectTransform)closeBtn.transform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-32f, -22f);

            OurWorldUiKit.AddDividerLine(card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(36f, -86f), new Vector2(-36f, -84.5f));

            // --- SECTION 1: 6-SEED SELECTOR (3x2 grid) ---
            _seedHeaderText = CreateText("SeedHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -94f), new Vector2(1200f, 30f), 19, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);

            // Fixed icon order matching FarmEconomyManager.Crops[0..5]: Tomato, Pepper, Strawberry, Sunflower, Wheat, Eggplant
            OurWorldIconId[] seedIcons =
            {
                OurWorldIconId.FarmTomato,
                OurWorldIconId.FarmPepper,
                OurWorldIconId.FarmStrawberry,
                OurWorldIconId.FarmSunflower,
                OurWorldIconId.FarmSunflower,
                OurWorldIconId.FarmPepper
            };
            for (int i = 0; i < SeedCount; i++)
            {
                int seedIdx = i;
                int col = i % 3;
                int row = i / 3;
                float bx = 36f + col * 408f;
                float by = -128f - row * 94f;
                Button b = CreateButton($"SeedBtn_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(bx, by), new Vector2(394f, 84f), CardBg, "", 15, out Text lbl);
                AttachButtonLeftIcon(b, lbl, seedIcons[i], 50f, new Color(AccentTeal.r, AccentTeal.g, AccentTeal.b, 0.35f));
                _seedBtnBgs[i] = b.GetComponent<Image>();
                _seedBtnLabels[i] = lbl;
                b.onClick.AddListener(() =>
                {
                    FarmEconomyManager.SelectedSeedIndex = seedIdx;
                    GameFeelAudio.PlayUiClick();
                    SetFooter(IsEn
                        ? $"Selected seed: {FarmEconomyManager.SelectedCropSpec.NameEn}"
                        : $"Seçilen tohum: {FarmEconomyManager.SelectedCropSpec.NameTr}");
                });
            }

            // --- SECTION 2: HARVEST & ARTISAN BASKET + SELL ALL + WORKSHOP SHORTCUT ---
            _invHeaderText = CreateText("InvHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -326f), new Vector2(1200f, 30f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject invBox = CreateRect("InvBox", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -360f), new Vector2(770f, 166f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(invBox.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            _invSummaryText = CreateText("InvSummary", invBox.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 17, FontStyle.Normal, TextLight, TextAnchor.MiddleLeft);
            _invSummaryText.resizeTextForBestFit = true;
            _invSummaryText.resizeTextMinSize = 13;
            _invSummaryText.resizeTextMaxSize = 18;
            RectTransform irt = _invSummaryText.rectTransform;
            irt.offsetMin = new Vector2(18f, 8f);
            irt.offsetMax = new Vector2(-18f, -8f);

            Button sellBtn = CreateButton("BtnSellAll", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-248f, -360f), new Vector2(204f, 166f), AccentTeal, "", 18, out _sellBtnText);
            sellBtn.onClick.AddListener(() =>
            {
                Vector3 pos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
                int earned = FarmEconomyManager.SellAllProduce(pos);
                if (earned > 0)
                {
                    SetFooter(IsEn ? $"Sold all farm harvest for +{earned} ₺!" : $"Tüm çiftlik ürünleri satıldı! (+{earned} ₺)");
                }
                else
                {
                    SetFooter(IsEn ? "Harvest crops or collect eggs, milk & wool first." : "Önce hasat yap veya yumurta/süt/yün topla.");
                }
            });

            Button workshopBtn = CreateButton("BtnOpenWorkshop", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -360f), new Vector2(200f, 166f), new Color(0.76f, 0.54f, 0.14f, 1f), "", 18, out _workshopBtnText);
            workshopBtn.onClick.AddListener(() =>
            {
                Close();
                FarmWorkshopPanelController.EnsureInstance().Open(FarmWorkshopPanelController.Focus.Production);
            });

            // --- SECTION 3: LIVESTOCK, SPRINKLERS, FERTILIZER & FEED (6 cards in 1 row) ---
            _upgradeHeaderText = CreateText("UpgHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -540f), new Vector2(1200f, 30f), 19, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);

            float cardW = 192f;
            float gap = 11f;
            float uy = -576f;
            float uh = 166f;

            Button bChick = CreateButton("BtnBuyChicken", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f + 0 * (cardW + gap), uy), new Vector2(cardW, uh), CardBg, "", 15, out _chickenBtnText);
            bChick.onClick.AddListener(() => { FarmEconomyManager.TryBuyExtraAnimal(FarmAnimalKind.Chicken, out string msg); SetFooter(msg); });

            Button bSheep = CreateButton("BtnBuySheep", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f + 1 * (cardW + gap), uy), new Vector2(cardW, uh), CardBg, "", 15, out _sheepBtnText);
            bSheep.onClick.AddListener(() => { FarmEconomyManager.TryBuyExtraAnimal(FarmAnimalKind.Sheep, out string msg); SetFooter(msg); });

            Button bCow = CreateButton("BtnBuyCow", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f + 2 * (cardW + gap), uy), new Vector2(cardW, uh), CardBg, "", 15, out _cowBtnText);
            bCow.onClick.AddListener(() => { FarmEconomyManager.TryBuyExtraAnimal(FarmAnimalKind.Cow, out string msg); SetFooter(msg); });

            Button bSprink = CreateButton("BtnBuySprinkler", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f + 3 * (cardW + gap), uy), new Vector2(cardW, uh), CardBg, "", 15, out _sprinklerBtnText);
            bSprink.onClick.AddListener(() => { FarmEconomyManager.TryBuyAutoSprinkler(out string msg); SetFooter(msg); });

            Button bFert = CreateButton("BtnBuyFertilizer", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f + 4 * (cardW + gap), uy), new Vector2(cardW, uh), new Color(0.14f, 0.30f, 0.22f, 0.96f), "", 15, out _fertilizerBtnText);
            bFert.onClick.AddListener(() => { FarmEconomyManager.TryBuyFertilizerPack(out string msg); SetFooter(msg); });

            Button bFeed = CreateButton("BtnBuyFeed", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f + 5 * (cardW + gap), uy), new Vector2(cardW, uh), new Color(0.26f, 0.22f, 0.12f, 0.96f), "", 15, out _feedBtnText);
            bFeed.onClick.AddListener(() => { FarmEconomyManager.TryBuyAnimalFeedPack(out string msg); SetFooter(msg); });

            _statusFooterText = CreateText("FooterStatus", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 20f), new Vector2(-72f, 40f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            RectTransform frt = _statusFooterText.rectTransform;
            frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(0f, 18f);

            _panelRoot.SetActive(false);
        }

        private void SetFooter(string msg)
        {
            if (_statusFooterText != null) _statusFooterText.text = msg ?? string.Empty;
        }

        private void RefreshAll()
        {
            if (_panelRoot == null) return;
            bool en = IsEn;
            SaveData d = FarmEconomyManager.Data;
            int money = d != null ? d.money : 0;

            FarmEconomyManager.GetFarmLevelProgress(out int lv, out int curXp, out int needXp);
            FarmItem hotItem = FarmEconomyManager.GetHotDemandItem();
            string hotName = FarmItems.Name(hotItem, en);

            _titleText.text = en ? "AYDOS FARM & GARDEN HUB" : "AYDOS ÇİFTLİĞİ & BOSTAN YÖNETİMİ";
            _masteryText.text = en
                ? $"★ Farm Mastery Lv.{lv} ({curXp}/{needXp} XP · +{(lv - 1) * 5}% sales)   •   🔥 Hot Demand: {hotName} (+45%)"
                : $"★ Çiftlik Ustalığı Sv.{lv} ({curXp}/{needXp} XP · +%{(lv - 1) * 5} satış)   •   🔥 Günün Fırsatı: {hotName} (+%45)";
            _moneyText.text = $"₺ {money}";
            _seedHeaderText.text = en ? "1. SELECT ACTIVE SEED FOR PLANTING (6 CROPS)" : "1. EKİM İÇİN AKTİF TOHUM SEÇ (6 ÜRÜN)";
            _invHeaderText.text = en ? "2. FARM BASKET & WORKSHOP" : "2. ÇİFTLİK SEPETİ & ATÖLYE";
            _upgradeHeaderText.text = en ? "3. LIVESTOCK, IRRIGATION, FERTILIZER & FEED" : "3. HAYVANLAR, SULAMA, GÜBRE & YEM";

            int sel = FarmEconomyManager.SelectedSeedIndex;
            int countSeeds = Mathf.Min(SeedCount, FarmEconomyManager.Crops.Length);
            for (int i = 0; i < countSeeds; i++)
            {
                FarmCropSpec c = FarmEconomyManager.Crops[i];
                bool active = i == sel;
                _seedBtnBgs[i].color = active ? CardActive : CardBg;
                string nm = en ? c.NameEn : c.NameTr;
                string badge = active ? (en ? " ★" : " ★") : "";
                _seedBtnLabels[i].text = en
                    ? $"{nm}{badge}\nSeed {c.SeedCost} ₺ · Sell {c.SellPrice} ₺ · {FarmEconomyManager.FormatDuration(c.GrowSeconds, true)}"
                    : $"{nm}{badge}\nTohum {c.SeedCost} ₺ · Satış {c.SellPrice} ₺ · {FarmEconomyManager.FormatDuration(c.GrowSeconds, false)}";
            }

            if (d != null)
            {
                var lines = new List<string>(4);
                lines.Add(en
                    ? $"Crops: Tom {d.invTomatoes} · Pep {d.invPeppers} · Str {d.invStrawberries} · Sun {d.invSunflowers} · Wht {d.invWheat} · Eggpl {d.invEggplants}"
                    : $"Tarla: Domates {d.invTomatoes} · Biber {d.invPeppers} · Çilek {d.invStrawberries} · Ayçiçeği {d.invSunflowers} · Buğday {d.invWheat} · Patlıcan {d.invEggplants}");
                string fishPart = d.invFishCount > 0 ? (en ? $" · Fish {d.invFishCount}" : $" · Balık {d.invFishCount}") : "";
                lines.Add(en
                    ? $"Livestock: Eggs {d.invEggs} · Milk {d.invMilk} · Wool {d.invWool}{fishPart}   |   Supplies: Fertilizer {d.invFertilizer} · Feed {d.invAnimalFeed}"
                    : $"Hayvan: Yumurta {d.invEggs} · Süt {d.invMilk} · Yün {d.invWool}{fishPart}   |   Stok: Gübre {d.invFertilizer} · Yem {d.invAnimalFeed}");

                var artisanParts = new List<string>();
                foreach (FarmItem it in FarmItems.AllSellableItems)
                {
                    if (!FarmItems.IsProcessed(it)) continue;
                    int cnt = FarmItems.Count(d, it);
                    if (cnt > 0) artisanParts.Add($"{FarmItems.Name(it, en)} {cnt}");
                }
                if (artisanParts.Count > 0)
                {
                    lines.Add((en ? "Artisan: " : "Atölye: ") + string.Join(" · ", artisanParts));
                }
                _invSummaryText.text = string.Join("\n", lines);

                int count = FarmEconomyManager.GetTotalProduceCount();
                int estVal = Mathf.RoundToInt(FarmEconomyManager.GetTotalProduceValue() * NeighborhoodReputation.GetJobRewardMultiplier());
                _sellBtnText.text = count > 0
                    ? (en ? $"SELL ALL\n({count} items)\n+{estVal} ₺" : $"HEPSİNİ SAT\n({count} ürün)\n+{estVal} ₺")
                    : (en ? "BASKET\nEMPTY\n0 ₺" : "SEPET\nBOŞ\n0 ₺");

                int readyOrders = FarmOrderManager.DeliverableCount();
                _workshopBtnText.text = en
                    ? $"WORKSHOP\n& ORDERS\n{(readyOrders > 0 ? $"{readyOrders} ready!" : "4 Machines")}"
                    : $"ATÖLYE &\nSİPARİŞLER\n{(readyOrders > 0 ? $"{readyOrders} hazır!" : "4 Makine")}";

                _chickenBtnText.text = d.extraChickens >= FarmEconomyManager.MaxExtraChickens
                    ? (en ? $"CHICKENS\nMAXED\n({5 + d.extraChickens})" : $"TAVUK\nMAKSİMUM\n({5 + d.extraChickens})")
                    : (en ? $"+1 CHICKEN\n{FarmEconomyManager.ExtraChickenCost} ₺\n({5 + d.extraChickens} active)"
                          : $"+1 TAVUK\n{FarmEconomyManager.ExtraChickenCost} ₺\n({5 + d.extraChickens} adet)");

                _sheepBtnText.text = d.extraSheep >= FarmEconomyManager.MaxExtraSheep
                    ? (en ? $"SHEEP\nMAXED\n({4 + d.extraSheep})" : $"KOYUN\nMAKSİMUM\n({4 + d.extraSheep})")
                    : (en ? $"+1 SHEEP\n{FarmEconomyManager.ExtraSheepCost} ₺\n({4 + d.extraSheep} active)"
                          : $"+1 KOYUN\n{FarmEconomyManager.ExtraSheepCost} ₺\n({4 + d.extraSheep} adet)");

                _cowBtnText.text = d.extraCows >= FarmEconomyManager.MaxExtraCows
                    ? (en ? $"COWS\nMAXED\n({3 + d.extraCows})" : $"İNEK\nMAKSİMUM\n({3 + d.extraCows})")
                    : (en ? $"+1 COW\n{FarmEconomyManager.ExtraCowCost} ₺\n({3 + d.extraCows} active)"
                          : $"+1 İNEK\n{FarmEconomyManager.ExtraCowCost} ₺\n({3 + d.extraCows} adet)");

                _sprinklerBtnText.text = d.hasAutoSprinkler
                    ? (en ? "SPRINKLER\nACTIVE ✓" : "FISKİYE\nAKTİF ✓")
                    : (en ? $"SPRINKLER\n{FarmEconomyManager.AutoSprinklerCost} ₺\nAuto-water"
                          : $"FISKİYE\n{FarmEconomyManager.AutoSprinklerCost} ₺\nOto sulama");

                _fertilizerBtnText.text = en
                    ? $"FERTILIZER x{FarmEconomyManager.FertilizerPackAmount}\n{FarmEconomyManager.FertilizerPackCost} ₺\nHave: {d.invFertilizer}\n+55% & 2x"
                    : $"GÜBRE x{FarmEconomyManager.FertilizerPackAmount}\n{FarmEconomyManager.FertilizerPackCost} ₺\nStok: {d.invFertilizer}\n+%55 & 2x";

                _feedBtnText.text = en
                    ? $"FEED x{FarmEconomyManager.AnimalFeedPackAmount}\n{FarmEconomyManager.AnimalFeedPackCost} ₺\nHave: {d.invAnimalFeed}\n2x Livestock"
                    : $"YEM x{FarmEconomyManager.AnimalFeedPackAmount}\n{FarmEconomyManager.AnimalFeedPackCost} ₺\nStok: {d.invAnimalFeed}\n2x Hayvan";
            }
        }

        private GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color col, Sprite sprite = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x, anchorMax.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            if (sprite != null) OurWorldUiKit.ApplyRounded(img, sprite, col);
            else img.color = col;
            return go;
        }

        private Text CreateText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, int fontSize, FontStyle style, Color col, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x, anchorMax.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private Button CreateButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color col, string labelText, int fontSize, out Text outText)
        {
            GameObject go = CreateRect(name, parent, anchorMin, anchorMax, pos, size, col, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            Image bg = go.GetComponent<Image>();
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, bg);

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblObj.transform.SetParent(go.transform, false);
            RectTransform lrt = (RectTransform)lblObj.transform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(10f, 6f);
            lrt.offsetMax = new Vector2(-10f, -6f);
            Text txt = lblObj.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = TextLight;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.lineSpacing = 1.14f;
            txt.text = labelText;
            txt.raycastTarget = false;
            outText = txt;
            return btn;
        }

        private static void AttachButtonLeftIcon(Button btn, Text lbl, OurWorldIconId iconId, float iconSize, Color borderColor)
        {
            OurWorldItemIcons.AttachLeftIconBadge(btn.transform, OurWorldItemIcons.Get(iconId), iconSize, 10f, borderColor);
            if (lbl != null)
            {
                lbl.alignment = TextAnchor.MiddleLeft;
                lbl.rectTransform.offsetMin = new Vector2(iconSize + 18f, 6f);
                lbl.rectTransform.offsetMax = new Vector2(-8f, -6f);
            }
        }
    }
}
