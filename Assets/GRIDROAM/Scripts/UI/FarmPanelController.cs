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
    /// FarmVille-style Interactive Farm &amp; Live Commodity Trading Hub (3 Tabs):
    /// 1. Tarlalarım: 10-crop seed selector, FarmVille bulk tools (Plant All / Water All / Fertilize / Harvest All)
    ///    and an interactive live grid of every unlocked 3D plot!
    /// 2. Tarım Borsası: Live fluctuating market prices (updates every 3 min) with per-item Sell (1 / All),
    ///    trend badges (▲/▼/★), Net Profit tracker, Sell All &amp; Workshop shortcut!
    /// 3. Genişlet &amp; Hayvanlar: Buy expandable 3D land parcels (+6 plots each), livestock, sprinklers &amp; supplies.
    /// </summary>
    public sealed class FarmPanelController : MonoBehaviour
    {
        public static FarmPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private enum FarmTab { Plots = 0, Market = 1, Upgrades = 2 }
        private FarmTab _activeTab = FarmTab.Plots;

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;

        // Header
        private Text _titleText;
        private Text _masteryText;
        private Text _moneyText;
        private Text _statusFooterText;

        // Tab buttons & containers
        private readonly Image[] _tabBgs = new Image[3];
        private readonly Text[] _tabLabels = new Text[3];
        private readonly GameObject[] _tabBodies = new GameObject[3];

        // Tab 0: Plots (FarmVille Grid)
        private readonly List<Image> _seedBtnBgs = new List<Image>(12);
        private readonly List<Text> _seedBtnLabels = new List<Text>(12);
        private Text _bulkPlantTxt;
        private Text _bulkWaterTxt;
        private Text _bulkFertTxt;
        private Text _bulkHarvestTxt;
        private Transform _plotGridContent;
        private readonly List<PlotCardWidgets> _plotCards = new List<PlotCardWidgets>(36);

        // Tab 1: Live Commodity Market
        private Text _marketTickerText;
        private Text _sellAllBtnText;
        private Text _workshopBtnText;
        private Transform _marketListContent;
        private readonly List<MarketRowWidgets> _marketRows = new List<MarketRowWidgets>(30);

        // Tab 2: Expand & Livestock
        private Text _parcelTitleText;
        private Text _parcelBtnText;
        private Image _parcelBtnBg;
        private Text _chickenBtnText;
        private Text _sheepBtnText;
        private Text _cowBtnText;
        private Text _sprinklerBtnText;
        private Text _fertilizerBtnText;
        private Text _feedBtnText;
        private Text _iapFarmGoldTxt;
        private Text _iapFarmBundleTxt;

        private float _liveRefreshTimer;

        private struct PlotCardWidgets
        {
            public GameObject Root;
            public Image Bg;
            public Image ProgressFill;
            public Text Label;
            public Button Btn;
            public FarmPlotInteractable Plot;
        }

        private struct MarketRowWidgets
        {
            public GameObject Root;
            public FarmItem Item;
            public Text NameAndStock;
            public Text PriceAndTrend;
            public Button SellOneBtn;
            public Button SellAllBtn;
            public Text SellOneTxt;
            public Text SellAllTxt;
        }

        private static readonly Color CardBg       = new Color(0.095f, 0.140f, 0.215f, 0.96f);
        private static readonly Color CardActive   = new Color(0.090f, 0.360f, 0.340f, 0.98f);
        private static readonly Color PlotEmptyBg  = new Color(0.20f,  0.16f,  0.12f,  0.95f);
        private static readonly Color PlotDryBg    = new Color(0.36f,  0.24f,  0.11f,  0.96f);
        private static readonly Color PlotGrowBg   = new Color(0.10f,  0.30f,  0.22f,  0.96f);
        private static readonly Color PlotRipeBg   = new Color(0.56f,  0.40f,  0.08f,  0.98f);
        private static readonly Color AccentTeal   = new Color(0.14f,  0.74f,  0.66f,  1f);
        private static readonly Color AccentGold   = new Color(0.98f,  0.78f,  0.28f,  1f);
        private static readonly Color AccentGreen  = new Color(0.22f,  0.80f,  0.46f,  1f);
        private static readonly Color AccentRed    = new Color(0.92f,  0.36f,  0.34f,  1f);
        private static readonly Color TextLight    = new Color(0.96f,  0.98f,  1f,     1f);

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

        private void Update()
        {
            if (!IsOpen) return;
            _liveRefreshTimer += Time.unscaledDeltaTime;
            if (_liveRefreshTimer >= 1.0f)
            {
                _liveRefreshTimer = 0f;
                RefreshAll();
            }
        }

        public void Open()
        {
            if (_panelRoot == null) BuildUi();
            IsOpen = true;
            _liveRefreshTimer = 0f;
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

        private void SelectTab(FarmTab tab)
        {
            _activeTab = tab;
            for (int i = 0; i < 3; i++)
            {
                bool active = i == (int)tab;
                if (_tabBodies[i] != null) _tabBodies[i].SetActive(active);
                if (_tabBgs[i] != null) _tabBgs[i].color = active ? AccentTeal : CardBg;
                if (_tabLabels[i] != null) _tabLabels[i].color = active ? new Color(0.04f, 0.08f, 0.12f, 1f) : TextLight;
            }
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        // =====================================================================
        // UI CONSTRUCTION
        // =====================================================================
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

            // Spacious FarmVille Management Card (1420 x 880)
            GameObject card = CreateRect("Card", _panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1420f, 880f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.62f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentTeal, heightPx: 140f, alpha: 0.14f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentTeal.r, AccentTeal.g, AccentTeal.b, 0.36f));

            // Top Header
            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -14f), new Vector2(860f, 38f), 28, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _masteryText = CreateText("MasteryLine", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -52f), new Vector2(980f, 26f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject walletPill = CreateRect("WalletPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-108f, -44f), new Vector2(190f, 44f), new Color(0.08f, 0.24f, 0.22f, 0.96f), OurWorldUiKit.PillSprite);
            _moneyText = CreateText("Money", walletPill.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 22, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            Button closeBtn = CreateButton("CloseBtn", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-42f, -44f), new Vector2(54f, 44f), new Color(0.55f, 0.18f, 0.20f, 0.95f),
                "✕", 22, TextLight, out _);
            closeBtn.onClick.AddListener(Close);

            // 3 Navigation Tabs
            string[] tabNames = { "🌱 Tarlalarım", "📈 Tarım Borsası", "🚜 Genişlet & Hayvanlar" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button tb = CreateButton($"Tab_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f + i * 316f, -110f), new Vector2(304f, 48f), CardBg,
                    tabNames[i], 20, TextLight, out Text tLbl, out Image tBg);
                _tabBgs[i] = tBg;
                _tabLabels[i] = tLbl;
                tb.onClick.AddListener(() => SelectTab((FarmTab)idx));
            }

            // Tab bodies (y: -146 down to -824 -> height 678)
            for (int i = 0; i < 3; i++)
            {
                GameObject body = CreateRect($"TabBody_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f, -148f), new Vector2(1352f, 676f), Color.clear, null, pivotTopLeft: true);
                _tabBodies[i] = body;
            }

            BuildPlotsTab(_tabBodies[0].transform);
            BuildMarketTab(_tabBodies[1].transform);
            BuildUpgradesTab(_tabBodies[2].transform);

            // Status Footer
            _statusFooterText = CreateText("StatusFooter", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 14f), new Vector2(-68f, 34f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            RectTransform sRt = _statusFooterText.rectTransform;
            sRt.pivot = new Vector2(0.5f, 0f);
            sRt.anchoredPosition = new Vector2(0f, 14f);

            SelectTab(FarmTab.Plots);
            _panelRoot.SetActive(false);
        }

        // ---------------------------------------------------------------------
        // TAB 0: FARMVILLE INTERACTIVE PLOTS & BULK TOOLS
        // ---------------------------------------------------------------------
        private void BuildPlotsTab(Transform parent)
        {
            // 10-Crop Seed Selector (2 rows x 5 buttons)
            FarmCropSpec[] crops = FarmEconomyManager.Crops;
            _seedBtnBgs.Clear();
            _seedBtnLabels.Clear();
            for (int i = 0; i < crops.Length; i++)
            {
                int idx = i;
                int row = i / 5;
                int col = i % 5;
                Button sb = CreateButton($"Seed_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(col * 272f, -row * 74f), new Vector2(262f, 66f), CardBg,
                    string.Empty, 15, TextLight, out Text lbl, out Image bg, pivotTopLeft: true);
                _seedBtnBgs.Add(bg);
                _seedBtnLabels.Add(lbl);
                sb.onClick.AddListener(() =>
                {
                    FarmEconomyManager.SelectedSeedIndex = idx;
                    GameFeelAudio.PlayUiClick();
                    FarmCropSpec sp = FarmEconomyManager.Crops[idx];
                    ShowFooter(IsEn
                        ? $"Selected seed: {sp.NameEn} ({sp.SeedCost} ₺)"
                        : $"Seçili tohum: {sp.NameTr} ({sp.SeedCost} ₺)");
                    RefreshAll();
                });
            }

            // Bulk Action Bar (y = -156)
            Button plantAllBtn = CreateButton("BulkPlantBtn", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -156f), new Vector2(328f, 52f), new Color(0.14f, 0.56f, 0.34f, 0.98f),
                string.Empty, 18, TextLight, out _bulkPlantTxt, pivotTopLeft: true);
            plantAllBtn.onClick.AddListener(HandleBulkPlant);

            Button waterAllBtn = CreateButton("BulkWaterBtn", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(340f, -156f), new Vector2(328f, 52f), new Color(0.12f, 0.48f, 0.72f, 0.98f),
                string.Empty, 18, TextLight, out _bulkWaterTxt, pivotTopLeft: true);
            waterAllBtn.onClick.AddListener(HandleBulkWater);

            Button fertAllBtn = CreateButton("BulkFertBtn", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(680f, -156f), new Vector2(328f, 52f), new Color(0.56f, 0.38f, 0.14f, 0.98f),
                string.Empty, 18, TextLight, out _bulkFertTxt, pivotTopLeft: true);
            fertAllBtn.onClick.AddListener(HandleBulkFertilize);

            Button harvestAllBtn = CreateButton("BulkHarvestBtn", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1020f, -156f), new Vector2(332f, 52f), new Color(0.84f, 0.58f, 0.12f, 0.98f),
                string.Empty, 18, new Color(0.06f, 0.08f, 0.10f, 1f), out _bulkHarvestTxt, pivotTopLeft: true);
            harvestAllBtn.onClick.AddListener(HandleBulkHarvest);

            // Scrollable Interactive Plot Grid (y = -218, height = 452)
            _plotGridContent = CreateScrollGrid(parent, "PlotGridScroll", new Vector2(0f, -218f), new Vector2(1352f, 452f),
                cellSize: new Vector2(212f, 84f), spacing: new Vector2(10f, 10f), columns: 6);
        }

        // ---------------------------------------------------------------------
        // TAB 1: LIVE COMMODITY MARKET (BUY/SELL TRADING)
        // ---------------------------------------------------------------------
        private void BuildMarketTab(Transform parent)
        {
            GameObject topBar = CreateRect("MarketTopBar", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1352f, 64f), CardBg, OurWorldUiKit.PillSprite, pivotTopLeft: true);

            _marketTickerText = CreateText("MarketTicker", topBar.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(20f, 0f), new Vector2(780f, 0f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
            _marketTickerText.rectTransform.pivot = new Vector2(0f, 0.5f);

            Button sellAllBtn = CreateButton("MarketSellAllBtn", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-410f, 0f), new Vector2(250f, 46f), AccentGold,
                string.Empty, 18, new Color(0.06f, 0.08f, 0.10f, 1f), out _sellAllBtnText);
            sellAllBtn.onClick.AddListener(HandleSellAll);

            Button workshopBtn = CreateButton("MarketWorkshopBtn", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-140f, 0f), new Vector2(256f, 46f), AccentTeal,
                string.Empty, 17, new Color(0.04f, 0.09f, 0.12f, 1f), out _workshopBtnText);
            workshopBtn.onClick.AddListener(() =>
            {
                Close();
                FarmWorkshopPanelController.EnsureInstance().Open();
            });

            // One-Tap Quick Artisan Crafting Strip (process raw crops into high-margin artisan goods!)
            GameObject craftBar = CreateRect("QuickCraftStrip", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -72f), new Vector2(1352f, 54f), new Color(0.11f, 0.20f, 0.24f, 0.94f), OurWorldUiKit.PillSprite, pivotTopLeft: true);
            (FarmItem input, int qty, FarmItem output, string tr, string en)[] quickCrafts =
            {
                (FarmItem.Olive,  2, FarmItem.OliveOil,      "🫒 2 Zeytin → Zeytinyağı", "🫒 2 Olives → Olive Oil"),
                (FarmItem.Grape,  2, FarmItem.GrapeMolasses, "🍇 2 Üzüm → Pekmez",       "🍇 2 Grapes → Molasses"),
                (FarmItem.Milk,   2, FarmItem.Cheese,        "🧀 2 Süt → Peynir",        "🧀 2 Milk → Cheese"),
                (FarmItem.Tomato, 2, FarmItem.TomatoPaste,   "🥫 2 Domates → Salça",     "🥫 2 Tomato → Paste")
            };
            for (int cIdx = 0; cIdx < quickCrafts.Length; cIdx++)
            {
                var qc = quickCrafts[cIdx];
                Button qBtn = CreateButton($"QuickCraft_{cIdx}", craftBar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(174f + cIdx * 334f, 0f), new Vector2(322f, 40f), new Color(0.15f, 0.34f, 0.30f, 0.96f),
                    IsEn ? qc.en : qc.tr, 15, TextLight, out _);
                qBtn.onClick.AddListener(() =>
                {
                    SaveData sd = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                    if (sd == null || FarmItems.Count(sd, qc.input) < qc.qty)
                    {
                        ShowFooter(IsEn
                            ? $"Need {qc.qty}x {FarmItems.Name(qc.input, true)} to craft {FarmItems.Name(qc.output, true)}!"
                            : $"{FarmItems.Name(qc.output, false)} için {qc.qty}x {FarmItems.Name(qc.input, false)} gerekiyor!");
                        return;
                    }
                    FarmItems.Add(sd, qc.input, -qc.qty);
                    FarmItems.Add(sd, qc.output, 1);
                    sd.farmXp += 18;
                    SaveManager.Instance.Save();
                    GameFeelAudio.PlayCoinChime();
                    ShowFooter(IsEn
                        ? $"🏭 Crafted 1x {FarmItems.Name(qc.output, true)}! (+18 Farm XP)"
                        : $"🏭 1x {FarmItems.Name(qc.output, false)} üretildi! (+18 Çiftlik XP)");
                    RefreshAll();
                });
            }

            // Scrollable Market Commodity List (y = -136, height = 534)
            _marketListContent = CreateScrollVertical(parent, "MarketListScroll", new Vector2(0f, -136f), new Vector2(1352f, 534f), spacing: 8f);
        }

        // ---------------------------------------------------------------------
        // TAB 2: EXPAND LAND PARCELS, LIVESTOCK & SUPPLIES
        // ---------------------------------------------------------------------
        private void BuildUpgradesTab(Transform parent)
        {
            // Land Expansion Hero Banner
            GameObject parcelCard = CreateRect("ParcelCard", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1352f, 118f), new Color(0.09f, 0.24f, 0.20f, 0.96f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            OurWorldUiKit.AddHairlineBorder(parcelCard.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.45f));

            _parcelTitleText = CreateText("ParcelInfo", parcelCard.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(900f, 88f), 20, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _parcelTitleText.rectTransform.pivot = new Vector2(0f, 0.5f);

            Button parcelBtn = CreateButton("BuyParcelBtn", parcelCard.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-200f, 0f), new Vector2(340f, 64f), AccentGold,
                string.Empty, 20, new Color(0.06f, 0.08f, 0.10f, 1f), out _parcelBtnText, out _parcelBtnBg);
            parcelBtn.onClick.AddListener(() =>
            {
                FarmEconomyManager.TryBuyFarmParcel(out string fb);
                ShowFooter(fb);
                RefreshAll();
            });

            // Livestock & Equipment Grid (2 rows x 3 cards)
            float cardW = 438f;
            float cardH = 128f;
            float topY = -142f;

            Button chBtn = CreateButton("BuyChicken", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, topY), new Vector2(cardW, cardH), CardBg, string.Empty, 19, TextLight, out _chickenBtnText, pivotTopLeft: true);
            chBtn.onClick.AddListener(() => { FarmEconomyManager.TryBuyExtraAnimal(FarmAnimalKind.Chicken, out string fb); ShowFooter(fb); RefreshAll(); });

            Button shBtn = CreateButton("BuySheep", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(cardW + 19f, topY), new Vector2(cardW, cardH), CardBg, string.Empty, 19, TextLight, out _sheepBtnText, pivotTopLeft: true);
            shBtn.onClick.AddListener(() => { FarmEconomyManager.TryBuyExtraAnimal(FarmAnimalKind.Sheep, out string fb); ShowFooter(fb); RefreshAll(); });

            Button cwBtn = CreateButton("BuyCow", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2((cardW + 19f) * 2f, topY), new Vector2(cardW, cardH), CardBg, string.Empty, 19, TextLight, out _cowBtnText, pivotTopLeft: true);
            cwBtn.onClick.AddListener(() => { FarmEconomyManager.TryBuyExtraAnimal(FarmAnimalKind.Cow, out string fb); ShowFooter(fb); RefreshAll(); });

            float row2Y = topY - cardH - 20f;
            Button spBtn = CreateButton("BuySprinkler", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, row2Y), new Vector2(cardW, cardH), new Color(0.10f, 0.28f, 0.34f, 0.96f), string.Empty, 19, TextLight, out _sprinklerBtnText, pivotTopLeft: true);
            spBtn.onClick.AddListener(() => { FarmEconomyManager.TryBuyAutoSprinkler(out string fb); ShowFooter(fb); RefreshAll(); });

            Button fertBtn = CreateButton("BuyFert", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(cardW + 19f, row2Y), new Vector2(cardW, cardH), new Color(0.14f, 0.32f, 0.18f, 0.96f), string.Empty, 19, TextLight, out _fertilizerBtnText, pivotTopLeft: true);
            fertBtn.onClick.AddListener(() => { FarmEconomyManager.TryBuyFertilizerPack(out string fb); ShowFooter(fb); RefreshAll(); });

            Button feedBtn = CreateButton("BuyFeed", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2((cardW + 19f) * 2f, row2Y), new Vector2(cardW, cardH), new Color(0.32f, 0.24f, 0.11f, 0.96f), string.Empty, 19, TextLight, out _feedBtnText, pivotTopLeft: true);
            feedBtn.onClick.AddListener(() => { FarmEconomyManager.TryBuyAnimalFeedPack(out string fb); ShowFooter(fb); RefreshAll(); });

            // Real-Money Micro-IAP Row (₺9,99 – ₺14,99 Cosmetic & Starter Packs)
            float row3Y = row2Y - cardH - 24f;
            Button iapGold = CreateButton("IapFarmGold", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, row3Y), new Vector2(666f, 118f), new Color(0.42f, 0.30f, 0.08f, 0.96f), string.Empty, 18, AccentGold, out _iapFarmGoldTxt, pivotTopLeft: true);
            iapGold.onClick.AddListener(() => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.FarmGoldenTractorId));

            Button iapBundle = CreateButton("IapFarmBundle", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(686f, row3Y), new Vector2(666f, 118f), new Color(0.12f, 0.36f, 0.24f, 0.96f), string.Empty, 18, TextLight, out _iapFarmBundleTxt, pivotTopLeft: true);
            iapBundle.onClick.AddListener(() => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.FarmSeedBundleId));
        }

        // =====================================================================
        // FARMVILLE BULK & SINGLE PLOT ACTIONS
        // =====================================================================
        private List<FarmPlotInteractable> GetActivePlots()
        {
            var list = new List<FarmPlotInteractable>(FarmPlotInteractable.AllPlots.Count);
            for (int i = 0; i < FarmPlotInteractable.AllPlots.Count; i++)
            {
                FarmPlotInteractable p = FarmPlotInteractable.AllPlots[i];
                if (p != null && p.gameObject.activeInHierarchy) list.Add(p);
            }
            return list;
        }

        private void HandlePlotCardClick(FarmPlotInteractable plot)
        {
            if (plot == null || !plot.gameObject.activeInHierarchy) return;
            bool en = IsEn;
            FarmCropSpec spec = FarmEconomyManager.SelectedCropSpec;

            // Validate pre-conditions before walking Deniz over in 3D!
            if (plot.CurrentCrop == FarmCropType.None)
            {
                if (!FarmRealism.CanPlant(spec.Type))
                {
                    ShowFooter(en ? $"{spec.NameEn} is out of season ({FarmRealism.SeasonName(true)})." : $"{spec.NameTr} şu an mevsim dışı ({FarmRealism.SeasonName(false)}).");
                    return;
                }
                if (SaveManager.Instance == null || SaveManager.Instance.Data.money < spec.SeedCost)
                {
                    ShowFooter(en ? $"Need {spec.SeedCost} ₺ for {spec.NameEn} seeds." : $"{spec.NameTr} tohumu için {spec.SeedCost} ₺ gerekli.");
                    return;
                }
            }

            // When near the farm/garden, walk Deniz to the actual 3D plot so the player watches the real action!
            if (FarmLiveActionRunner.CanRunLiveAt(plot.transform))
            {
                var runner = FarmLiveActionRunner.EnsureInstance();
                if (runner.IsRunning) return;

                FarmToolKind tool;
                string label;
                Color col;
                if (plot.IsRipe)
                {
                    string nm = FarmEconomyManager.GetCropName(plot.CurrentCrop);
                    tool = FarmToolKind.HarvestBasket;
                    label = en ? $"🌾 Harvesting {nm}" : $"🌾 {nm} Hasat Ediliyor";
                    col = AccentGold;
                }
                else if (plot.CurrentCrop == FarmCropType.None)
                {
                    string nm = en ? spec.NameEn : spec.NameTr;
                    tool = FarmToolKind.Trowel;
                    label = en ? $"🌱 Planting {nm}" : $"🌱 {nm} Ekiliyor";
                    col = AccentGreen;
                }
                else if (!plot.IsWatered)
                {
                    string nm = FarmEconomyManager.GetCropName(plot.CurrentCrop);
                    tool = FarmToolKind.WateringCan;
                    label = en ? $"💧 Watering {nm}" : $"💧 {nm} Sulanıyor";
                    col = new Color(0.28f, 0.78f, 0.98f, 1f);
                }
                else if (!plot.IsFertilized && FarmEconomyManager.Data != null && FarmEconomyManager.Data.invFertilizer > 0)
                {
                    string nm = FarmEconomyManager.GetCropName(plot.CurrentCrop);
                    tool = FarmToolKind.SeedSack;
                    label = en ? $"✨ Fertilizing {nm}" : $"✨ {nm} Gübreleniyor";
                    col = AccentGold;
                }
                else if (plot.Pests >= 0.05f || plot.Weeds >= 0.05f || plot.GrowthProgress < 0.99f)
                {
                    string nm = FarmEconomyManager.GetCropName(plot.CurrentCrop);
                    tool = FarmToolKind.Trowel;
                    label = en ? $"🌿 Tending {nm}" : $"🌿 {nm} Çapalanıyor";
                    col = AccentTeal;
                }
                else
                {
                    string left = FarmEconomyManager.FormatDuration(plot.RemainingSeconds, en);
                    ShowFooter(en ? $"Growing... ready in {left}." : $"Büyüyor... hasada {left} kaldı.");
                    return;
                }

                runner.RunPlotAction(plot, tool, label, col, 1.55f, reopenPanelAfter: true, onClimax: () => ExecuteSinglePlotStep(plot, en));
                return;
            }

            ExecuteSinglePlotStep(plot, en);
            RefreshAll();
        }

        private void ExecuteSinglePlotStep(FarmPlotInteractable plot, bool en)
        {
            if (plot == null || !plot.gameObject.activeInHierarchy) return;
            if (plot.IsRipe)
            {
                if (plot.TryHarvestQuick(out int qty, out bool golden))
                {
                    GameFeelAudio.PlayCoinChime();
                    string msg = en
                        ? (golden ? $"✨ Grade {plot.LastHarvestGrade}: +{qty} crops stored!" : $"🌾 Grade {plot.LastHarvestGrade}: +{qty} crops!")
                        : (golden ? $"✨ Kalite {plot.LastHarvestGrade}: +{qty} ürün ambara alındı!" : $"🌾 Kalite {plot.LastHarvestGrade}: +{qty} ürün!");
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
            }
            else if (plot.CurrentCrop == FarmCropType.None)
            {
                FarmCropSpec spec = FarmEconomyManager.SelectedCropSpec;
                if (plot.TryPlantQuick(spec.Type))
                {
                    GameFeelAudio.PlayEggPickup();
                    string msg = en ? $"🌱 Planted {spec.NameEn} (-{spec.SeedCost} ₺)" : $"🌱 {spec.NameTr} ekildi (-{spec.SeedCost} ₺)";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
            }
            else if (!plot.IsWatered)
            {
                if (plot.TryWaterQuick())
                {
                    GameFeelAudio.PlayWaterSplash();
                    string msg = en ? "💧 Plot watered — growing faster!" : "💧 Tarla sulandı — hızla büyüyor!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
            }
            else if (!plot.IsFertilized && FarmEconomyManager.Data != null && FarmEconomyManager.Data.invFertilizer > 0 && plot.TryFertilizeQuick())
            {
                GameFeelAudio.PlayCoinChime();
                string msg = en ? "✨ Fertilizer: fertility +28%, growth +12%." : "✨ Gübre serpildi: verimlilik +%28, büyüme +%12.";
                ShowFooter(msg);
                PlayerModeController.Instance?.RaiseStatusMessage(msg);
            }
            else if (plot.TryTendQuick())
            {
                string msg = en ? "🌿 Weeds cleared & soil aerated (+16% growth)!" : "🌿 Otlar temizlendi & toprak çapalandı (+%16 büyüme)!";
                ShowFooter(msg);
                PlayerModeController.Instance?.RaiseStatusMessage(msg);
            }
            else if (plot.TryCompostQuick())
            {
                ShowFooter(en ? "Compost applied (2 residues)." : "Kompost uygulandı (2 artık).");
            }
            else
            {
                string left = FarmEconomyManager.FormatDuration(plot.RemainingSeconds, en);
                ShowFooter(en ? $"Growing... ready in {left}." : $"Büyüyor... hasada {left} kaldı.");
            }
        }

        private void HandleBulkPlant()
        {
            if (!FarmRealism.TryTractor(out string tractorMessage)) { ShowFooter(tractorMessage); return; }
            FarmCropSpec spec = FarmEconomyManager.SelectedCropSpec;
            if (!FarmRealism.CanPlant(spec.Type))
            {
                ShowFooter(IsEn ? $"{spec.NameEn} is out of season." : $"{spec.NameTr} şu an mevsim dışı.");
                return;
            }
            var plots = GetActivePlots();
            FarmPlotInteractable firstTarget = null;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].CurrentCrop == FarmCropType.None) { firstTarget = plots[i]; break; }
            }
            if (firstTarget == null)
            {
                ShowFooter(IsEn ? "No empty plots available." : "Boş tarla kalmadı.");
                return;
            }

            Action doBulk = () =>
            {
                int planted = 0;
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i].CurrentCrop == FarmCropType.None && plots[i].TryPlantQuick(spec.Type))
                    {
                        planted++;
                        GameFeelAudio.SpawnBurst(plots[i].transform.position + Vector3.up * 0.3f, AccentGreen, count: 6, spread: 0.35f);
                    }
                }
                if (planted > 0)
                {
                    GameFeelAudio.PlayEggPickup();
                    string msg = IsEn
                        ? $"🌱 Planted {planted} plots with {spec.NameEn} (-{planted * spec.SeedCost} ₺)!"
                        : $"🌱 {planted} tarlaya {spec.NameTr} ekildi (-{planted * spec.SeedCost} ₺)!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
                RefreshAll();
            };

            if (FarmLiveActionRunner.CanRunLiveAt(firstTarget.transform))
            {
                string nm = IsEn ? spec.NameEn : spec.NameTr;
                FarmLiveActionRunner.EnsureInstance().RunPlotAction(
                    firstTarget, FarmToolKind.Trowel,
                    IsEn ? $"🚜 Planting Field ({nm})" : $"🚜 Tarlalara {nm} Ekiliyor",
                    AccentGreen, 1.75f, reopenPanelAfter: true, onClimax: doBulk);
                return;
            }
            doBulk();
        }

        private void HandleBulkWater()
        {
            var plots = GetActivePlots();
            FarmPlotInteractable firstTarget = null;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].CurrentCrop != FarmCropType.None && !plots[i].IsWatered && !plots[i].IsRipe)
                {
                    firstTarget = plots[i];
                    break;
                }
            }
            if (firstTarget == null)
            {
                ShowFooter(IsEn ? "All planted plots are already watered." : "Ekili tüm tarlalar zaten sulanmış.");
                return;
            }

            Action doBulk = () =>
            {
                int watered = 0;
                Color wCol = new Color(0.32f, 0.82f, 1f);
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i].TryWaterQuick())
                    {
                        watered++;
                        GameFeelAudio.SpawnBurst(plots[i].transform.position + Vector3.up * 0.35f, wCol, count: 7, spread: 0.4f);
                    }
                }
                if (watered > 0)
                {
                    GameFeelAudio.PlayWaterSplash();
                    string msg = IsEn ? $"💧 Watered {watered} plots!" : $"💧 {watered} tarla sulandı!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
                RefreshAll();
            };

            if (FarmLiveActionRunner.CanRunLiveAt(firstTarget.transform))
            {
                FarmLiveActionRunner.EnsureInstance().RunPlotAction(
                    firstTarget, FarmToolKind.WateringCan,
                    IsEn ? "💧 Watering Farm Plots" : "💧 Tarlalar Sulanıyor",
                    new Color(0.28f, 0.78f, 0.98f, 1f), 1.70f, reopenPanelAfter: true, onClimax: doBulk);
                return;
            }
            doBulk();
        }

        private void HandleBulkFertilize()
        {
            var plots = GetActivePlots();
            if (FarmEconomyManager.Data == null || FarmEconomyManager.Data.invFertilizer <= 0)
            {
                ShowFooter(IsEn ? "No organic fertilizer left — buy a pack in Tab 3!" : "Organik gübre kalmadı — 3. sekmeden gübre paketi al!");
                return;
            }
            FarmPlotInteractable firstTarget = null;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].CurrentCrop != FarmCropType.None && !plots[i].IsFertilized && !plots[i].IsRipe)
                {
                    firstTarget = plots[i];
                    break;
                }
            }
            if (firstTarget == null)
            {
                ShowFooter(IsEn ? "No unfertilized growing plots." : "Gübrelenecek büyüyen tarla yok.");
                return;
            }

            Action doBulk = () =>
            {
                int count = 0;
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i].TryFertilizeQuick())
                    {
                        count++;
                        GameFeelAudio.SpawnBurst(plots[i].transform.position + Vector3.up * 0.35f, AccentGold, count: 6, spread: 0.35f);
                    }
                }
                if (count > 0)
                {
                    GameFeelAudio.PlayCoinChime();
                    string msg = IsEn ? $"✨ Fertilized {count} growing plots!" : $"✨ {count} tarla organik gübreyle beslendi!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
                RefreshAll();
            };

            if (FarmLiveActionRunner.CanRunLiveAt(firstTarget.transform))
            {
                FarmLiveActionRunner.EnsureInstance().RunPlotAction(
                    firstTarget, FarmToolKind.SeedSack,
                    IsEn ? "✨ Spreading Organic Fertilizer" : "✨ Organik Gübre Serpiliyor",
                    AccentGold, 1.65f, reopenPanelAfter: true, onClimax: doBulk);
                return;
            }
            doBulk();
        }

        private void HandleBulkHarvest()
        {
            var plots = GetActivePlots();
            FarmPlotInteractable firstTarget = null;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].IsRipe) { firstTarget = plots[i]; break; }
            }
            if (firstTarget == null)
            {
                ShowFooter(IsEn ? "No ripe crops ready to harvest yet." : "Henüz hasada hazır ürün yok.");
                return;
            }

            Action doBulk = () =>
            {
                int plotsHarvested = 0;
                int totalYield = 0;
                int goldenCount = 0;
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i].TryHarvestQuick(out int qty, out bool golden))
                    {
                        plotsHarvested++;
                        totalYield += qty;
                        if (golden) goldenCount++;
                        GameFeelAudio.SpawnBurst(plots[i].transform.position + Vector3.up * 0.4f, AccentGold, count: 9, spread: 0.45f);
                    }
                }
                if (plotsHarvested > 0)
                {
                    GameFeelAudio.PlayCoinChime();
                    string msg = IsEn
                        ? $"🌾 Harvested {plotsHarvested} plots -> +{totalYield} crops{(goldenCount > 0 ? $" ({goldenCount} Grade A!)" : "")}!"
                        : $"🌾 {plotsHarvested} tarla hasat edildi -> +{totalYield} ürün{(goldenCount > 0 ? $" ({goldenCount} A Kalite!)" : "")}!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
                RefreshAll();
            };

            if (FarmLiveActionRunner.CanRunLiveAt(firstTarget.transform))
            {
                FarmLiveActionRunner.EnsureInstance().RunPlotAction(
                    firstTarget, FarmToolKind.HarvestBasket,
                    IsEn ? "🌾 Harvesting Ripe Crops" : "🌾 Olgun Ürünler Hasat Ediliyor",
                    AccentGold, 1.75f, reopenPanelAfter: true, onClimax: doBulk);
                return;
            }
            doBulk();
        }

        private void HandleSellAll()
        {
            Vector3 fxPos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            int earned = FarmEconomyManager.SellAllProduce(fxPos, IsEn ? "Kuzeyyaka Farm Market" : "Kuzeyyaka Tarım Borsası");
            ShowFooter(earned > 0
                ? (IsEn ? $"💰 Sold entire silo for +{earned} ₺!" : $"💰 Tüm ambar satıldı! +{earned} ₺")
                : (IsEn ? "Nothing to sell yet — harvest crops first!" : "Satılacak ürün yok — önce hasat yap!"));
            RefreshAll();
        }

        // =====================================================================
        // LIVE REFRESH
        // =====================================================================
        private void RefreshAll()
        {
            if (!IsOpen || _panelRoot == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int money = d != null ? d.money : 0;

            FarmEconomyManager.GetFarmLevelProgress(out int lv, out int curXp, out int nextXp);
            FarmItem hotItem = FarmEconomyManager.GetHotDemandItem();
            string hotName = FarmItems.Name(hotItem, en);
            int netProfit = FarmEconomyManager.GetNetFarmProfit();
            string profitStr = netProfit >= 0 ? $"+{netProfit} ₺" : $"{netProfit} ₺";
            var activePlots = GetActivePlots();

            _titleText.text = en ? "🌾 Kuzeyyaka Farm & Live Crop Exchange" : "🌾 Kuzeyyaka Çiftlik & Tarım Borsası";
            _masteryText.text = en
                ? $"Lv.{lv} ({curXp}/{nextXp} XP) · {FarmRealism.SeasonName(en)} · {activePlots.Count} Plots · Net Profit: {profitStr} · ★ Hot Deal: {hotName} (+20%)"
                : $"Sv.{lv} ({curXp}/{nextXp} XP) · {FarmRealism.SeasonName(en)} · {activePlots.Count} Tarla · Net Kâr: {profitStr} · ★ Fırsat: {hotName} (+%20)";
            _moneyText.text = $"{money} ₺";

            _tabLabels[0].text = en ? "🌱 My Fields" : "🌱 Tarlalarım";
            _tabLabels[1].text = en ? "📈 Crop Market" : "📈 Tarım Borsası";
            _tabLabels[2].text = en ? "🚜 Expand & Barn" : "🚜 Genişlet & Hayvanlar";

            if (_activeTab == FarmTab.Plots) RefreshPlotsTab(activePlots, d, en);
            else if (_activeTab == FarmTab.Market) RefreshMarketTab(d, en);
            else RefreshUpgradesTab(d, en);
        }

        private void RefreshPlotsTab(List<FarmPlotInteractable> plots, SaveData d, bool en)
        {
            int selIdx = FarmEconomyManager.SelectedSeedIndex;
            FarmCropSpec[] crops = FarmEconomyManager.Crops;
            for (int i = 0; i < _seedBtnLabels.Count && i < crops.Length; i++)
            {
                FarmCropSpec sp = crops[i];
                bool selected = i == selIdx;
                _seedBtnBgs[i].color = selected ? CardActive : CardBg;
                string dur = FarmRealism.CanPlant(sp.Type) ? $"{FarmRealism.GrowthDays(sp.Type)} {(en ? "days" : "gün")}" : (en ? "Out of season" : "Mevsim dışı");
                FarmItem fItem = CropToFarmItem(sp.Type);
                int livePrice = FarmEconomyManager.GetEffectiveSellPrice(fItem);
                int trend = FarmEconomyManager.GetMarketTrendPercent(fItem);
                string arrow = trend >= 15 ? $"▲{livePrice}₺" : (trend <= -10 ? $"▼{livePrice}₺" : $"{livePrice}₺");
                _seedBtnLabels[i].text = $"{(selected ? "✓ " : "")}{(en ? sp.NameEn : sp.NameTr)}\n{sp.SeedCost}₺ · {dur} · {arrow}";
            }

            int emptyCount = 0, dryCount = 0, ripeCount = 0;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].CurrentCrop == FarmCropType.None) emptyCount++;
                else if (plots[i].IsRipe) ripeCount++;
                else if (!plots[i].IsWatered) dryCount++;
            }
            int fertHave = d != null ? d.invFertilizer : 0;

            _bulkPlantTxt.text = d != null && !d.farmTractor ? (en ? "Buy tractor · 900 ₺" : "Traktör al · 900 ₺") : en ? $"🌱 Plant Empty ({emptyCount})" : $"🌱 Boşlara Ek ({emptyCount})";
            _bulkWaterTxt.text   = en ? $"💧 Water All ({dryCount})" : $"💧 Tümünü Sula ({dryCount})";
            _bulkFertTxt.text    = en ? $"✨ Fertilize (x{fertHave})" : $"✨ Gübrele (x{fertHave})";
            _bulkHarvestTxt.text = en ? $"🌾 Harvest Ripe ({ripeCount})" : $"🌾 Hazırları Topla ({ripeCount})";

            // Ensure plot card pool matches active plot count
            while (_plotCards.Count < plots.Count)
            {
                int slot = _plotCards.Count;
                GameObject cardGo = new GameObject($"PlotCard_{slot}", typeof(RectTransform), typeof(Image), typeof(Button));
                cardGo.transform.SetParent(_plotGridContent, false);
                Image bg = cardGo.GetComponent<Image>();
                bg.sprite = OurWorldUiKit.PillSprite;
                bg.type = Image.Type.Sliced;
                bg.color = PlotEmptyBg;
                Text lbl = CreateText("Lbl", cardGo.transform, Vector2.zero, Vector2.one, new Vector2(0f, 6f), new Vector2(-12f, -18f),
                    15, FontStyle.Bold, TextLight, TextAnchor.MiddleCenter);

                // Visual growth progress bar along the bottom of each plot card
                GameObject pBg = new GameObject("ProgBg", typeof(RectTransform), typeof(Image));
                pBg.transform.SetParent(cardGo.transform, false);
                RectTransform pBgRt = (RectTransform)pBg.transform;
                pBgRt.anchorMin = new Vector2(0.08f, 0.08f); pBgRt.anchorMax = new Vector2(0.92f, 0.18f);
                pBgRt.offsetMin = Vector2.zero; pBgRt.offsetMax = Vector2.zero;
                pBg.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.12f, 0.72f);

                GameObject pFill = new GameObject("ProgFill", typeof(RectTransform), typeof(Image));
                pFill.transform.SetParent(pBg.transform, false);
                RectTransform pFillRt = (RectTransform)pFill.transform;
                pFillRt.anchorMin = Vector2.zero; pFillRt.anchorMax = new Vector2(0f, 1f);
                pFillRt.offsetMin = Vector2.zero; pFillRt.offsetMax = Vector2.zero;
                Image pFillImg = pFill.GetComponent<Image>();
                pFillImg.color = AccentGreen;

                Button btn = cardGo.GetComponent<Button>();
                btn.targetGraphic = bg;
                int capturedSlot = slot;
                btn.onClick.AddListener(() =>
                {
                    if (capturedSlot < _plotCards.Count) HandlePlotCardClick(_plotCards[capturedSlot].Plot);
                });
                _plotCards.Add(new PlotCardWidgets { Root = cardGo, Bg = bg, ProgressFill = pFillImg, Label = lbl, Btn = btn });
            }

            for (int i = 0; i < _plotCards.Count; i++)
            {
                PlotCardWidgets w = _plotCards[i];
                if (i >= plots.Count)
                {
                    w.Root.SetActive(false);
                    continue;
                }
                w.Root.SetActive(true);
                FarmPlotInteractable p = plots[i];
                w.Plot = p;
                _plotCards[i] = w;

                if (p.CurrentCrop == FarmCropType.None)
                {
                    w.Bg.color = PlotEmptyBg;
                    if (w.ProgressFill != null) w.ProgressFill.rectTransform.anchorMax = new Vector2(0f, 1f);
                    w.Label.text = en ? $"#{i + 1} Empty\nTap to Plant" : $"#{i + 1} Boş Tarla\nEkmek için Dokun";
                }
                else if (p.IsRipe)
                {
                    w.Bg.color = PlotRipeBg;
                    if (w.ProgressFill != null) { w.ProgressFill.rectTransform.anchorMax = Vector2.one; w.ProgressFill.color = AccentGold; }
                    w.Label.text = en
                        ? $"✨ {FarmEconomyManager.GetCropName(p.CurrentCrop)}\nREADY · {p.HarvestGrade}"
                        : $"✨ {FarmEconomyManager.GetCropName(p.CurrentCrop)}\nHAZIR · {p.HarvestGrade}";
                }
                else if (!p.IsWatered)
                {
                    w.Bg.color = PlotDryBg;
                    if (w.ProgressFill != null) { w.ProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p.GrowthProgress), 1f); w.ProgressFill.color = new Color(0.92f, 0.54f, 0.20f, 1f); }
                    w.Label.text = en
                        ? $"{FarmEconomyManager.GetCropName(p.CurrentCrop)}\n💧 {p.SoilMoisture:P0} · Water"
                        : $"{FarmEconomyManager.GetCropName(p.CurrentCrop)}\n💧 {p.SoilMoisture:P0} · Sula";
                }
                else
                {
                    w.Bg.color = PlotGrowBg;
                    int pct = Mathf.RoundToInt(p.GrowthProgress * 100f);
                    if (w.ProgressFill != null) { w.ProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p.GrowthProgress), 1f); w.ProgressFill.color = AccentGreen; }
                    string left = FarmEconomyManager.FormatDuration(p.RemainingSeconds, en);
                    string star = p.IsFertilized ? " ★" : "";
                    w.Label.text = $"{FarmEconomyManager.GetCropName(p.CurrentCrop)}{star} · {pct}%\n{(en ? "Soil" : "Toprak")} {p.SoilFertility:P0} · {(en ? "Pests" : "Zararlı")} {p.Pests:P0}";
                }
            }
        }

        private void RefreshMarketTab(SaveData d, bool en)
        {
            int totalCount = FarmEconomyManager.GetTotalProduceCount();
            int totalVal = FarmEconomyManager.GetTotalProduceValue();
            string nextCycle = FarmEconomyManager.FormatDuration(FarmEconomyManager.GetMarketCycleSecondsRemaining(), en);

            _marketTickerText.text = en
                ? $"Live Exchange · Refresh: {nextCycle} · Silo Value: {totalVal} ₺ ({totalCount} items)"
                : $"Canlı Tarım Borsası · Yeni Fiyat: {nextCycle} · Ambar: {totalVal} ₺ ({totalCount} ürün)";
            _sellAllBtnText.text = en ? $"💰 Sell All (+{totalVal} ₺)" : $"💰 Hepsini Sat (+{totalVal} ₺)";
            _workshopBtnText.text = en ? "🏭 Workshop & Orders" : "🏭 Atölye & Siparişler";

            // Sort items: owned items first (highest value), then unowned market quotes
            var ordered = new List<FarmItem>(FarmItems.AllSellableItems);
            ordered.Sort((a, b) =>
            {
                int ca = FarmItems.Count(d, a);
                int cb = FarmItems.Count(d, b);
                if ((ca > 0) != (cb > 0)) return cb > 0 ? 1 : -1;
                return FarmEconomyManager.GetMarketTrendPercent(b).CompareTo(FarmEconomyManager.GetMarketTrendPercent(a));
            });

            while (_marketRows.Count < ordered.Count)
            {
                int idx = _marketRows.Count;
                GameObject row = new GameObject($"MarketRow_{idx}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                row.transform.SetParent(_marketListContent, false);
                LayoutElement le = row.GetComponent<LayoutElement>();
                le.preferredHeight = 58f;
                le.minHeight = 58f;
                Image rBg = row.GetComponent<Image>();
                rBg.sprite = OurWorldUiKit.PillSprite;
                rBg.type = Image.Type.Sliced;
                rBg.color = CardBg;

                Text nameTxt = CreateText("Name", row.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(22f, 0f), new Vector2(440f, 0f), 18, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
                nameTxt.rectTransform.pivot = new Vector2(0f, 0.5f);

                Text priceTxt = CreateText("Price", row.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(475f, 0f), new Vector2(400f, 0f), 18, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
                priceTxt.rectTransform.pivot = new Vector2(0f, 0.5f);

                int captured = idx;
                Button s1 = CreateButton("SellOne", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-280f, 0f), new Vector2(140f, 42f), new Color(0.14f, 0.52f, 0.44f, 0.96f),
                    "Sat (1)", 16, TextLight, out Text s1Txt);
                s1.onClick.AddListener(() =>
                {
                    if (captured < _marketRows.Count)
                    {
                        Vector3 pos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
                        FarmEconomyManager.SellSingleItem(_marketRows[captured].Item, 1, pos);
                        RefreshAll();
                    }
                });

                Button sAll = CreateButton("SellAllItem", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-110f, 0f), new Vector2(176f, 42f), AccentGold,
                    "Hepsini Sat", 16, new Color(0.06f, 0.08f, 0.10f, 1f), out Text sAllTxt);
                sAll.onClick.AddListener(() =>
                {
                    if (captured < _marketRows.Count)
                    {
                        Vector3 pos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
                        FarmItem it = _marketRows[captured].Item;
                        int have = FarmItems.Count(FarmEconomyManager.Data, it);
                        if (have > 0) FarmEconomyManager.SellSingleItem(it, have, pos);
                        RefreshAll();
                    }
                });

                _marketRows.Add(new MarketRowWidgets
                {
                    Root = row,
                    NameAndStock = nameTxt,
                    PriceAndTrend = priceTxt,
                    SellOneBtn = s1,
                    SellAllBtn = sAll,
                    SellOneTxt = s1Txt,
                    SellAllTxt = sAllTxt
                });
            }

            FarmItem hot = FarmEconomyManager.GetHotDemandItem();
            for (int i = 0; i < ordered.Count; i++)
            {
                FarmItem item = ordered[i];
                MarketRowWidgets rw = _marketRows[i];
                rw.Item = item;
                _marketRows[i] = rw;

                int have = FarmItems.Count(d, item);
                int liveUnit = Mathf.RoundToInt(FarmEconomyManager.GetEffectiveSellPrice(item) * FarmEconomyManager.GetFarmPriceMultiplier());
                int trend = FarmEconomyManager.GetMarketTrendPercent(item);
                bool isHot = item == hot;

                string tag = isHot ? (en ? "★ HOT +60%" : "★ FIRSAT +%60")
                    : (trend >= 0 ? $"▲ +%{trend}" : $"▼ -%{Mathf.Abs(trend)}");

                rw.NameAndStock.text = $"{FarmItems.Name(item, en)}   (Stok: {have})";
                rw.PriceAndTrend.text = $"{liveUnit} ₺   [{tag}]";
                rw.PriceAndTrend.color = isHot ? AccentGold : (trend >= 5 ? AccentGreen : (trend <= -5 ? AccentRed : TextLight));

                rw.SellOneBtn.interactable = have > 0;
                rw.SellAllBtn.interactable = have > 0;
                rw.SellOneTxt.text = en ? "Sell 1" : "1 Sat";
                rw.SellAllTxt.text = have > 0
                    ? (en ? $"Sell {have} (+{have * liveUnit}₺)" : $"{have} Sat (+{have * liveUnit}₺)")
                    : (en ? "No Stock" : "Stok Yok");
            }
        }

        private void RefreshUpgradesTab(SaveData d, bool en)
        {
            int unlocked = d != null ? Mathf.Clamp(d.unlockedFarmParcels, 0, FarmEconomyManager.MaxFarmParcels) : 0;
            if (unlocked < FarmEconomyManager.MaxFarmParcels)
            {
                string nextName = en ? FarmEconomyManager.ParcelNamesEn[unlocked] : FarmEconomyManager.ParcelNamesTr[unlocked];
                int cost = FarmEconomyManager.ParcelCosts[unlocked];
                _parcelTitleText.text = en
                    ? $"🚜 Expand Your 3D Farm ({unlocked}/{FarmEconomyManager.MaxFarmParcels} Unlocked)\nNext Parcel: {nextName}"
                    : $"🚜 3D Çiftliğini Genişlet ({unlocked}/{FarmEconomyManager.MaxFarmParcels} Parsel Açık)\nSıradaki Arazi: {nextName}";
                _parcelBtnText.text = en ? $"Buy Parcel ({cost} ₺)" : $"Parseli Satın Al ({cost} ₺)";
                _parcelBtnBg.color = AccentGold;
            }
            else
            {
                _parcelTitleText.text = en
                    ? "🏆 Maximum Farm Expansion Reached!\nAll 3D land parcels in Çamtepe Valley are unlocked & active."
                    : "🏆 Tüm Çiftlik Arazileri Açıldı!\nÇamtepe Vadisi'ndeki tüm 3D tarlalar aktif ve üretime hazır.";
                _parcelBtnText.text = en ? "✓ Fully Expanded" : "✓ Tam Genişletildi";
                _parcelBtnBg.color = AccentTeal;
            }

            int ch = d != null ? d.extraChickens : 0;
            int sh = d != null ? d.extraSheep : 0;
            int cw = d != null ? d.extraCows : 0;
            bool sp = d != null && d.hasAutoSprinkler;
            int fert = d != null ? d.invFertilizer : 0;
            int feed = d != null ? d.invAnimalFeed : 0;

            _chickenBtnText.text = ch >= FarmEconomyManager.MaxExtraChickens
                ? (en ? $"🐔 Chickens MAX ({ch}/{FarmEconomyManager.MaxExtraChickens})" : $"🐔 Tavuk MAX ({ch}/{FarmEconomyManager.MaxExtraChickens})")
                : (en ? $"🐔 Buy Chicken\n{FarmEconomyManager.ExtraChickenCost} ₺ ({ch}/{FarmEconomyManager.MaxExtraChickens})" : $"🐔 Tavuk Al\n{FarmEconomyManager.ExtraChickenCost} ₺ ({ch}/{FarmEconomyManager.MaxExtraChickens})");

            _sheepBtnText.text = sh >= FarmEconomyManager.MaxExtraSheep
                ? (en ? $"🐑 Sheep MAX ({sh}/{FarmEconomyManager.MaxExtraSheep})" : $"🐑 Koyun MAX ({sh}/{FarmEconomyManager.MaxExtraSheep})")
                : (en ? $"🐑 Buy Sheep\n{FarmEconomyManager.ExtraSheepCost} ₺ ({sh}/{FarmEconomyManager.MaxExtraSheep})" : $"🐑 Koyun Al\n{FarmEconomyManager.ExtraSheepCost} ₺ ({sh}/{FarmEconomyManager.MaxExtraSheep})");

            _cowBtnText.text = cw >= FarmEconomyManager.MaxExtraCows
                ? (en ? $"🐄 Cows MAX ({cw}/{FarmEconomyManager.MaxExtraCows})" : $"🐄 İnek MAX ({cw}/{FarmEconomyManager.MaxExtraCows})")
                : (en ? $"🐄 Buy Cow\n{FarmEconomyManager.ExtraCowCost} ₺ ({cw}/{FarmEconomyManager.MaxExtraCows})" : $"🐄 İnek Al\n{FarmEconomyManager.ExtraCowCost} ₺ ({cw}/{FarmEconomyManager.MaxExtraCows})");

            _sprinklerBtnText.text = sp
                ? (en ? "💧 Auto-Sprinklers\n12 ₺/day" : "💧 Otomatik Fıskiye\n12 ₺/gün")
                : (en ? $"💧 Auto-Sprinklers\n{FarmEconomyManager.AutoSprinklerCost} ₺" : $"💧 Otomatik Fıskiye\n{FarmEconomyManager.AutoSprinklerCost} ₺");

            _fertilizerBtnText.text = en
                ? $"✨ Organic Fertilizer x{FarmEconomyManager.FertilizerPackAmount}\n{FarmEconomyManager.FertilizerPackCost} ₺ (Have: {fert})"
                : $"✨ Organik Gübre x{FarmEconomyManager.FertilizerPackAmount}\n{FarmEconomyManager.FertilizerPackCost} ₺ (Stok: {fert})";

            _feedBtnText.text = en
                ? $"🌾 Animal Feed x{FarmEconomyManager.AnimalFeedPackAmount}\n{FarmEconomyManager.AnimalFeedPackCost} ₺ (Have: {feed})"
                : $"🌾 Hayvan Yemi x{FarmEconomyManager.AnimalFeedPackAmount}\n{FarmEconomyManager.AnimalFeedPackCost} ₺ (Stok: {feed})";

            var iap = OurWorldIapManager.Instance;
            string pGold = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.FarmGoldenTractorId) : "₺14,99";
            string pBundle = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.FarmSeedBundleId) : "₺9,99";
            bool ownsGold = OurWorldIapManager.IsOwned(OurWorldIapCatalog.FarmGoldenTractorId);
            if (_iapFarmGoldTxt != null)
                _iapFarmGoldTxt.text = ownsGold
                    ? (en ? "👑 Golden Farm Prestige\n✓ OWNED & ACTIVE" : "👑 Altın Çiftlik Prestij Görünümü\n✓ SAHİPSİN & AKTİF")
                    : (en ? $"👑 Golden Farm Prestige (Cosmetic)\nReal-Money Store · {pGold}" : $"👑 Altın Çiftlik Prestij Görünümü (Kozmetik)\nMağaza Paketi · {pGold}");
            if (_iapFarmBundleTxt != null)
                _iapFarmBundleTxt.text = en
                    ? $"🎁 Exotic Farm Starter Pack (+6 Fert, +6 Feed, +500 ₺)\nBuy Now · {pBundle}"
                    : $"🎁 Egzotik Çiftlik Paketi (+6 Gübre, +6 Yem, +500 ₺)\nHemen Al · {pBundle}";
        }

        private static FarmItem CropToFarmItem(FarmCropType type)
        {
            switch (type)
            {
                case FarmCropType.Pepper: return FarmItem.Pepper;
                case FarmCropType.Strawberry: return FarmItem.Strawberry;
                case FarmCropType.Sunflower: return FarmItem.Sunflower;
                case FarmCropType.Wheat: return FarmItem.Wheat;
                case FarmCropType.Eggplant: return FarmItem.Eggplant;
                case FarmCropType.Corn: return FarmItem.Corn;
                case FarmCropType.Watermelon: return FarmItem.Watermelon;
                case FarmCropType.Grape: return FarmItem.Grape;
                case FarmCropType.Olive: return FarmItem.Olive;
                default: return FarmItem.Tomato;
            }
        }

        private void ShowFooter(string msg)
        {
            if (_statusFooterText != null) _statusFooterText.text = msg;
        }

        // =====================================================================
        // UI HELPERS
        // =====================================================================
        private Transform CreateScrollGrid(Transform parent, string name, Vector2 pos, Vector2 size, Vector2 cellSize, Vector2 spacing, int columns)
        {
            GameObject scrollGo = CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size,
                new Color(0.06f, 0.09f, 0.14f, 0.72f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;

            GameObject viewport = CreateRect("Viewport", scrollGo.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f),
                new Color(1f, 1f, 1f, 0.01f), null);
            viewport.AddComponent<RectMask2D>();
            sr.viewport = (RectTransform)viewport.transform;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform cRt = (RectTransform)content.transform;
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 0f);

            GridLayoutGroup glg = content.GetComponent<GridLayoutGroup>();
            glg.cellSize = cellSize;
            glg.spacing = spacing;
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = columns;
            glg.padding = new RectOffset(8, 8, 8, 8);

            ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = cRt;
            return content.transform;
        }

        private Transform CreateScrollVertical(Transform parent, string name, Vector2 pos, Vector2 size, float spacing)
        {
            GameObject scrollGo = CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size,
                new Color(0.06f, 0.09f, 0.14f, 0.72f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;

            GameObject viewport = CreateRect("Viewport", scrollGo.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f),
                new Color(1f, 1f, 1f, 0.01f), null);
            viewport.AddComponent<RectMask2D>();
            sr.viewport = (RectTransform)viewport.transform;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform cRt = (RectTransform)content.transform;
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = cRt;
            return content.transform;
        }

        private GameObject CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            Color color, Sprite sprite, bool pivotTopLeft = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            if (pivotTopLeft) rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.color = color;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }
            return go;
        }

        private Text CreateText(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            if (aMin == new Vector2(0f, 1f) && aMax == new Vector2(0f, 1f)) rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private Button CreateButton(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            Color bgColor, string label, int fontSize, Color textColor, out Text labelText, bool pivotTopLeft = false)
        {
            return CreateButton(name, parent, aMin, aMax, pos, size, bgColor, label, fontSize, textColor, out labelText, out _, pivotTopLeft);
        }

        private Button CreateButton(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            Color bgColor, string label, int fontSize, Color textColor, out Text labelText, out Image bgImage, bool pivotTopLeft = false)
        {
            GameObject go = CreateRect(name, parent, aMin, aMax, pos, size, bgColor, OurWorldUiKit.PillSprite, pivotTopLeft);
            bgImage = go.GetComponent<Image>();
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bgImage;
            labelText = CreateText("Label", go.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -6f),
                fontSize, FontStyle.Bold, textColor, TextAnchor.MiddleCenter);
            labelText.text = label;
            return btn;
        }
    }
}
