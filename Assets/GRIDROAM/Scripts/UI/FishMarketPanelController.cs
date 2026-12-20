using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// 3-Tab Fishing, Scuba Spearfishing &amp; Live Fish Market Hub:
    /// 1. Balık Pazarı: Live fluctuating fish prices (3-min cycle, ★ Fish of the Day +65%), per-species Sell (1 / All) &amp; Sell All!
    /// 2. Ekipman &amp; Yem: Upgrade Fishing Rod (Lv.1–5), Harpoon (Lv.1–4), Scuba Tank (Lv.1–4) &amp; buy/equip 4 Bait tiers!
    /// 3. Ansiklopedi: 14-species Trophy Log with personal best weights (kg), habitats &amp; Fishing Mastery level!
    /// </summary>
    public sealed class FishMarketPanelController : MonoBehaviour
    {
        public static FishMarketPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private enum FishTab { Market = 0, Gear = 1, Encyclopedia = 2 }
        private FishTab _activeTab = FishTab.Market;

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;

        private Text _titleText;
        private Text _subHeaderText;
        private Text _moneyText;
        private Text _footerText;

        private readonly Image[] _tabBgs = new Image[3];
        private readonly Text[] _tabLabels = new Text[3];
        private readonly GameObject[] _tabBodies = new GameObject[3];

        // Tab 0: Live Fish Market
        private Text _tickerText;
        private Text _sellAllTxt;
        private Text _orderText;
        private Button _orderBtn;
        private Text _orderBtnTxt;
        private Transform _marketContent;
        private readonly List<FishMarketRow> _marketRows = new List<FishMarketRow>(16);

        // Tab 1: Gear & Bait
        private Text _rodBtnTxt;
        private Text _harpoonBtnTxt;
        private Text _scubaBtnTxt;
        private Text _iapFishRodTxt;
        private Text _iapFishBaitTxt;
        private readonly Image[] _baitBgs = new Image[4];
        private readonly Text[] _baitLabels = new Text[4];

        // Tab 2: Encyclopedia
        private Transform _encContent;
        private readonly List<Text> _encLabels = new List<Text>(16);

        private float _refreshTimer;

        private struct FishMarketRow
        {
            public int SpeciesIdx;
            public Text NameTxt;
            public Text PriceTxt;
            public Button Sell1Btn;
            public Button SellAllBtn;
            public Text Sell1Txt;
            public Text SellAllTxt;
        }

        private static readonly Color CardBg     = new Color(0.085f, 0.145f, 0.225f, 0.96f);
        private static readonly Color CardActive = new Color(0.085f, 0.350f, 0.420f, 0.98f);
        private static readonly Color AccentAqua = new Color(0.18f,  0.78f,  0.88f,  1f);
        private static readonly Color AccentGold = new Color(0.98f,  0.78f,  0.28f,  1f);
        private static readonly Color AccentGreen= new Color(0.24f,  0.82f,  0.48f,  1f);
        private static readonly Color AccentRed  = new Color(0.92f,  0.36f,  0.34f,  1f);
        private static readonly Color TextLight  = new Color(0.96f,  0.98f,  1f,     1f);

        private static bool IsEn => LocalizationService.IsEnglish;

        public static FishMarketPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_FishMarketPanel");
            return go.AddComponent<FishMarketPanelController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        private void OnEnable() => FishingSimulationEconomy.OnFishingDataChanged += RefreshAll;

        private void OnDisable()
        {
            FishingSimulationEconomy.OnFishingDataChanged -= RefreshAll;
            if (IsOpen && PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen) return;
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 1f)
            {
                _refreshTimer = 0f;
                RefreshAll();
            }
        }

        public void Open(int initialTab = 0)
        {
            if (_panelRoot == null) BuildUi();
            IsOpen = true;
            _refreshTimer = 0f;
            _panelRoot.SetActive(true);
            if (_footerText != null) _footerText.text = string.Empty;
            if (PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, true);
            SelectTab((FishTab)Mathf.Clamp(initialTab, 0, 2));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            if (PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void SelectTab(FishTab tab)
        {
            _activeTab = tab;
            for (int i = 0; i < 3; i++)
            {
                bool active = i == (int)tab;
                if (_tabBodies[i] != null) _tabBodies[i].SetActive(active);
                if (_tabBgs[i] != null) _tabBgs[i].color = active ? AccentAqua : CardBg;
                if (_tabLabels[i] != null) _tabLabels[i].color = active ? new Color(0.04f, 0.08f, 0.12f, 1f) : TextLight;
            }
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);
            OurWorldUiKit.EnsureInitialized();

            _canvasObj = new GameObject("Canvas_OurWorld_FishMarket");
            _canvasObj.layer = LayerMask.NameToLayer("UI");
            _canvasObj.transform.SetParent(transform, false);
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 192;
            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("FishMarketRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero; rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject card = CreateRect("Card", _panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 870f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.62f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentAqua, heightPx: 140f, alpha: 0.15f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentAqua.r, AccentAqua.g, AccentAqua.b, 0.36f));

            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -14f), new Vector2(860f, 38f), 28, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _subHeaderText = CreateText("SubHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -52f), new Vector2(980f, 26f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject walletPill = CreateRect("WalletPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-108f, -44f), new Vector2(190f, 44f), new Color(0.08f, 0.24f, 0.28f, 0.96f), OurWorldUiKit.PillSprite);
            _moneyText = CreateText("Money", walletPill.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 22, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            Button closeBtn = CreateButton("CloseBtn", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-42f, -44f), new Vector2(54f, 44f), new Color(0.55f, 0.18f, 0.20f, 0.95f),
                "✕", 22, TextLight, out _);
            closeBtn.onClick.AddListener(Close);

            string[] tabs = { "🐟 Balık Pazarı", "🎣 Ekipman & Yem", "📖 Balık Ansiklopedisi" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button tb = CreateButton($"Tab_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f + i * 316f, -110f), new Vector2(304f, 48f), CardBg,
                    tabs[i], 20, TextLight, out Text tLbl, out Image tBg);
                _tabBgs[i] = tBg;
                _tabLabels[i] = tLbl;
                tb.onClick.AddListener(() => SelectTab((FishTab)idx));
            }

            for (int i = 0; i < 3; i++)
            {
                _tabBodies[i] = CreateRect($"TabBody_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f, -148f), new Vector2(1332f, 666f), Color.clear, null, pivotTopLeft: true);
            }

            BuildMarketTab(_tabBodies[0].transform);
            BuildGearTab(_tabBodies[1].transform);
            BuildEncyclopediaTab(_tabBodies[2].transform);

            _footerText = CreateText("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 14f), new Vector2(-68f, 34f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            _footerText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footerText.rectTransform.anchoredPosition = new Vector2(0f, 14f);

            _panelRoot.SetActive(false);
        }

        private void BuildMarketTab(Transform parent)
        {
            GameObject topBar = CreateRect("TopBar", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(1332f, 64f), CardBg, OurWorldUiKit.PillSprite, pivotTopLeft: true);

            _tickerText = CreateText("Ticker", topBar.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(22f, 0f), new Vector2(920f, 0f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
            _tickerText.rectTransform.pivot = new Vector2(0f, 0.5f);

            Button sellAllBtn = CreateButton("SellAllFishBtn", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-160f, 0f), new Vector2(280f, 46f), AccentGold,
                string.Empty, 18, new Color(0.06f, 0.08f, 0.10f, 1f), out _sellAllTxt);
            sellAllBtn.onClick.AddListener(() =>
            {
                Vector3 pos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
                int earned = FishingSimulationEconomy.SellAllCoolerFish(pos);
                ShowFooter(earned > 0
                    ? (IsEn ? $"💰 Sold all fish in cooler for +{earned} ₺!" : $"💰 Buzlu kasadaki tüm balıklar satıldı! (+{earned} ₺)")
                    : (IsEn ? "Ice cooler is empty — go fishing or spearfishing first!" : "Buzlu kasa boş — önce olta veya zıpkınla balık avla!"));
                RefreshAll();
            });

            // Coastal Restaurant Special Contract Strip (+25% Bonus!)
            GameObject orderBar = CreateRect("RestaurantOrderBar", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -72f), new Vector2(1332f, 58f), new Color(0.14f, 0.24f, 0.18f, 0.96f), OurWorldUiKit.PillSprite, pivotTopLeft: true);
            _orderText = CreateText("OrderTxt", orderBar.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(22f, 0f), new Vector2(960f, 0f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
            _orderText.rectTransform.pivot = new Vector2(0f, 0.5f);

            _orderBtn = CreateButton("OrderFulfillBtn", orderBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-160f, 0f), new Vector2(280f, 42f), AccentGreen,
                string.Empty, 16, new Color(0.04f, 0.08f, 0.10f, 1f), out _orderBtnTxt);
            _orderBtn.onClick.AddListener(() =>
            {
                FishingSimulationEconomy.TryFulfillRestaurantOrder(out string fb);
                ShowFooter(fb);
                RefreshAll();
            });

            _marketContent = CreateScrollVertical(parent, "FishMarketScroll", new Vector2(0f, -140f), new Vector2(1332f, 522f), spacing: 8f);
        }

        private void BuildGearTab(Transform parent)
        {
            float cardW = 430f;
            float cardH = 175f;

            Button rodBtn = CreateButton("UpgradeRod", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(cardW, cardH), new Color(0.10f, 0.25f, 0.32f, 0.96f),
                string.Empty, 19, TextLight, out _rodBtnTxt, pivotTopLeft: true);
            rodBtn.onClick.AddListener(() => { FishingSimulationEconomy.TryUpgradeRod(out string fb); ShowFooter(fb); RefreshAll(); });

            Button harpBtn = CreateButton("UpgradeHarpoon", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(cardW + 21f, 0f), new Vector2(cardW, cardH), new Color(0.32f, 0.18f, 0.12f, 0.96f),
                string.Empty, 19, TextLight, out _harpoonBtnTxt, pivotTopLeft: true);
            harpBtn.onClick.AddListener(() => { FishingSimulationEconomy.TryUpgradeHarpoon(out string fb); ShowFooter(fb); RefreshAll(); });

            Button scubaBtn = CreateButton("UpgradeScuba", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2((cardW + 21f) * 2f, 0f), new Vector2(cardW, cardH), new Color(0.08f, 0.30f, 0.36f, 0.96f),
                string.Empty, 19, TextLight, out _scubaBtnTxt, pivotTopLeft: true);
            scubaBtn.onClick.AddListener(() => { FishingSimulationEconomy.TryUpgradeScuba(out string fb); ShowFooter(fb); RefreshAll(); });

            Text baitHdr = CreateText("BaitHeader", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -196f), new Vector2(900f, 34f), 21, FontStyle.Bold, AccentAqua, TextAnchor.MiddleLeft);
            baitHdr.text = "🪱 Yem Seçimi & Yem Satın Al (Yüksek kalite yem nadir & efsanevi balık şansını artırır!)";

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button bBtn = CreateButton($"Bait_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * 338f, -240f), new Vector2(320f, 128f), CardBg,
                    string.Empty, 18, TextLight, out Text bLbl, out Image bBg, pivotTopLeft: true);
                _baitBgs[i] = bBg;
                _baitLabels[i] = bLbl;
                bBtn.onClick.AddListener(() =>
                {
                    if (idx == 0 || FishingSimulationEconomy.GetBaitCount(idx) > 0)
                    {
                        FishingSimulationEconomy.SelectBait(idx);
                        ShowFooter(IsEn ? $"Equipped bait: {FishingSimulationEconomy.BaitNamesEn[idx]}" : $"Aktif yem: {FishingSimulationEconomy.BaitNamesTr[idx]}");
                    }
                    else
                    {
                        FishingSimulationEconomy.TryBuyBait(idx, out string fb);
                        ShowFooter(fb);
                    }
                    RefreshAll();
                });
            }

            // Extra "Buy +5" quick buttons for paid baits (1..3)
            for (int i = 1; i < 4; i++)
            {
                int idx = i;
                Button buyMore = CreateButton($"BuyBaitMore_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * 338f, -380f), new Vector2(320f, 52f), AccentGold,
                    $"+5 Satın Al ({FishingSimulationEconomy.BaitPackCosts[i]} ₺)", 17, new Color(0.06f, 0.08f, 0.10f, 1f), out _, pivotTopLeft: true);
                buyMore.onClick.AddListener(() =>
                {
                    FishingSimulationEconomy.TryBuyBait(idx, out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                });
            }

            for (int i = 0; i < 3; i++)
            {
                int kind = i;
                string label = i == 0 ? (IsEn ? "Cooler +4 slots" : "Kasa +4 yer") : i == 1 ? (IsEn ? "Stronger line" : "Güçlü misina") : (IsEn ? "Faster reel" : "Hızlı makara");
                Button upgrade = CreateButton("Accessory" + i, parent, new Vector2(0,1), new Vector2(0,1),
                    new Vector2(i * 338, -580), new Vector2(320, 52), AccentAqua, label, 17, TextLight, out _, pivotTopLeft: true);
                upgrade.onClick.AddListener(() => { bool ok = FishingSimulationEconomy.UpgradeAccessory(kind); ShowFooter(ok ? (IsEn ? "Upgraded" : "Yükseltildi") : (IsEn ? "Max tier or insufficient funds" : "Son seviye veya yetersiz para")); RefreshAll(); });
            }
            Button tournament = CreateButton("Tournament", parent, new Vector2(0,1), new Vector2(0,1), new Vector2(1014,-580), new Vector2(318,52), AccentGold,
                IsEn ? "Tournament 06–10 · Claim" : "Turnuva 06–10 · Ödül", 17, TextLight, out _, pivotTopLeft: true);
            tournament.onClick.AddListener(() => ShowFooter((IsEn ? "Tournament prize: " : "Turnuva ödülü: ") + FishingSimulationEconomy.ClaimTournament() + " ₺"));
            // Real-Money Micro-IAP Row (₺9,99 – ₺14,99 Cosmetic Golden Rod & Legendary Bait Chest)
            Button iapRod = CreateButton("IapCaptainRod", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -456f), new Vector2(656f, 112f), new Color(0.40f, 0.28f, 0.08f, 0.96f),
                string.Empty, 18, AccentGold, out _iapFishRodTxt, pivotTopLeft: true);
            iapRod.onClick.AddListener(() => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.FishingCaptainRodId));

            Button iapBait = CreateButton("IapBaitChest", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(676f, -456f), new Vector2(656f, 112f), new Color(0.10f, 0.34f, 0.42f, 0.96f),
                string.Empty, 18, TextLight, out _iapFishBaitTxt, pivotTopLeft: true);
            iapBait.onClick.AddListener(() => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.FishingLegendaryBaitId));

            Text tipTxt = CreateText("DiveTip", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -635f), new Vector2(1332f, 70f), 16, FontStyle.Normal, new Color(0.78f, 0.90f, 0.96f), TextAnchor.MiddleLeft);
            tipTxt.text = "💡 İPUCU: Denize veya gölete yüzerek girdiğinde otomatik Dalış & Zıpkın menüsü açılır — açık okyanusta Dev Mavi Orkinos & Kılıç Balığı avlayabilirsin!";
        }

        private void BuildEncyclopediaTab(Transform parent)
        {
            _encContent = CreateScrollVertical(parent, "EncScroll", Vector2.zero, new Vector2(1332f, 660f), spacing: 8f);
            _encLabels.Clear();
            for (int i = 0; i < FishingSimulationEconomy.SpeciesCount; i++)
            {
                GameObject row = new GameObject($"EncRow_{i}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                row.transform.SetParent(_encContent, false);
                LayoutElement le = row.GetComponent<LayoutElement>();
                le.preferredHeight = 56f; le.minHeight = 56f;
                Image bg = row.GetComponent<Image>();
                bg.sprite = OurWorldUiKit.PillSprite; bg.type = Image.Type.Sliced; bg.color = CardBg;
                Text t = CreateText("Txt", row.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-36f, -6f),
                    17, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
                _encLabels.Add(t);
            }
        }

        private void RefreshAll()
        {
            if (!IsOpen || _panelRoot == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int money = d != null ? d.money : 0;

            FishingSimulationEconomy.GetFishingLevelProgress(out int lv, out int cxp, out int nxp);
            int disc = FishingSimulationEconomy.GetDiscoveredSpeciesCount();
            int hotIdx = FishingSimulationEconomy.GetHotFishIndex();
            string hotName = en ? FishingSimulationEconomy.Catalog[hotIdx].NameEn : FishingSimulationEconomy.Catalog[hotIdx].NameTr;

            _titleText.text = en ? "🎣 Kuzeyyaka Fish Market, Scuba & Angler Club" : "🎣 Kuzeyyaka Balık Pazarı, Dalış & Balıkçı Kulübü";
            _subHeaderText.text = en
                ? $"Angler Lv.{lv} ({cxp}/{nxp} XP) · Encyclopedia: {disc}/{FishingSimulationEconomy.SpeciesCount} · ★ Fish of the Day: {hotName} (+65%)"
                : $"Balıkçı Sv.{lv} ({cxp}/{nxp} XP) · Ansiklopedi: {disc}/{FishingSimulationEconomy.SpeciesCount} · ★ Günün Balığı: {hotName} (+%65)";
            _moneyText.text = $"{money} ₺";

            _tabLabels[0].text = en ? "🐟 Fish Market" : "🐟 Balık Pazarı";
            _tabLabels[1].text = en ? "🎣 Gear & Bait" : "🎣 Ekipman & Yem";
            _tabLabels[2].text = en ? "📖 Encyclopedia" : "📖 Ansiklopedi";

            if (_activeTab == FishTab.Market) RefreshMarket(d, en);
            else if (_activeTab == FishTab.Gear) RefreshGear(en);
            else RefreshEncyclopedia(d, en);
        }

        private void RefreshMarket(SaveData d, bool en)
        {
            int count = FishingSimulationEconomy.GetCoolerFishCount();
            int val = FishingSimulationEconomy.GetCoolerTotalValue();
            string next = FarmEconomyManager.FormatDuration(FishingSimulationEconomy.GetMarketSecondsRemaining(), en);

            _tickerText.text = en
                ? $"Live Fish Exchange · Paid weight max 3 kg/fish · Refresh: {next} · Ice Cooler: {count}/{FishingSimulationEconomy.CoolerCapacity} fish ({val} ₺)"
                : $"Canlı Balık Borsası · Balık başına en çok 3 kg ödenir · Yeni Fiyat: {next} · Buzlu Kasa: {count}/{FishingSimulationEconomy.CoolerCapacity} balık ({val} ₺)";
            _sellAllTxt.text = en ? $"💰 Sell All (+{val} ₺)" : $"💰 Tüm Kasayı Sat (+{val} ₺)";

            // Update Coastal Restaurant Special Contract (+25% Bonus)
            if (_orderText != null && _orderBtn != null && _orderBtnTxt != null)
            {
                FishingSimulationEconomy.GetActiveRestaurantOrder(out int spIdx, out int req, out int reward);
                var sp = FishingSimulationEconomy.Catalog[spIdx];
                string spNm = en ? sp.NameEn : sp.NameTr;
                int have = d != null && d.fishSpeciesCounts != null && spIdx < d.fishSpeciesCounts.Length ? d.fishSpeciesCounts[spIdx] : 0;
                _orderText.text = en
                    ? $"🍽️ MARINA RESTAURANT ORDER (+25%): {req}x {spNm} ({have}/{req}) → +{reward} ₺ +45 XP"
                    : $"🍽️ SAHİL RESTORANI SİPARİŞİ (+%25): {req}x {spNm} ({have}/{req}) → +{reward} ₺ +45 XP";
                _orderBtn.interactable = have >= req;
                _orderBtnTxt.text = have >= req
                    ? (en ? $"✅ Deliver (+{reward} ₺)" : $"✅ Teslim Et (+{reward} ₺)")
                    : (en ? $"Catch {req - have} More" : $"{req - have} Balık Daha Tut");
            }

            var indices = new List<int>(FishingSimulationEconomy.SpeciesCount);
            for (int i = 0; i < FishingSimulationEconomy.SpeciesCount; i++) indices.Add(i);
            indices.Sort((a, b) =>
            {
                int ca = d != null && d.fishSpeciesCounts != null && a < d.fishSpeciesCounts.Length ? d.fishSpeciesCounts[a] : 0;
                int cb = d != null && d.fishSpeciesCounts != null && b < d.fishSpeciesCounts.Length ? d.fishSpeciesCounts[b] : 0;
                if ((ca > 0) != (cb > 0)) return cb > 0 ? 1 : -1;
                return FishingSimulationEconomy.GetMarketTrendPercent(b).CompareTo(FishingSimulationEconomy.GetMarketTrendPercent(a));
            });

            while (_marketRows.Count < indices.Count)
            {
                int slot = _marketRows.Count;
                GameObject row = new GameObject($"FishRow_{slot}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                row.transform.SetParent(_marketContent, false);
                LayoutElement le = row.GetComponent<LayoutElement>();
                le.preferredHeight = 58f; le.minHeight = 58f;
                Image bg = row.GetComponent<Image>();
                bg.sprite = OurWorldUiKit.PillSprite; bg.type = Image.Type.Sliced; bg.color = CardBg;

                Text nTxt = CreateText("Name", row.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(22f, 0f), new Vector2(460f, 0f), 18, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
                nTxt.rectTransform.pivot = new Vector2(0f, 0.5f);

                Text pTxt = CreateText("Price", row.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(490f, 0f), new Vector2(390f, 0f), 18, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
                pTxt.rectTransform.pivot = new Vector2(0f, 0.5f);

                int captured = slot;
                Button s1 = CreateButton("Sell1", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-280f, 0f), new Vector2(138f, 42f), new Color(0.12f, 0.50f, 0.54f, 0.96f),
                    "1 Sat", 16, TextLight, out Text s1t);
                s1.onClick.AddListener(() =>
                {
                    Vector3 pos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
                    FishingSimulationEconomy.SellSingleSpecies(_marketRows[captured].SpeciesIdx, 1, pos);
                    RefreshAll();
                });

                Button sAll = CreateButton("SellAll", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-110f, 0f), new Vector2(178f, 42f), AccentGold,
                    "Hepsini Sat", 16, new Color(0.06f, 0.08f, 0.10f, 1f), out Text sAllt);
                sAll.onClick.AddListener(() =>
                {
                    Vector3 pos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
                    int idx = _marketRows[captured].SpeciesIdx;
                    int have = FishingSimulationEconomy.Data != null ? FishingSimulationEconomy.Data.fishSpeciesCounts[idx] : 0;
                    if (have > 0) FishingSimulationEconomy.SellSingleSpecies(idx, have, pos);
                    RefreshAll();
                });

                _marketRows.Add(new FishMarketRow { NameTxt = nTxt, PriceTxt = pTxt, Sell1Btn = s1, SellAllBtn = sAll, Sell1Txt = s1t, SellAllTxt = sAllt });
            }

            int hotIdx = FishingSimulationEconomy.GetHotFishIndex();
            for (int i = 0; i < indices.Count; i++)
            {
                int spIdx = indices[i];
                FishSpeciesSpec sp = FishingSimulationEconomy.Catalog[spIdx];
                FishMarketRow r = _marketRows[i];
                r.SpeciesIdx = spIdx;
                _marketRows[i] = r;

                int have = d != null && d.fishSpeciesCounts != null && spIdx < d.fishSpeciesCounts.Length ? d.fishSpeciesCounts[spIdx] : 0;
                int unit = FishingSimulationEconomy.GetLiveUnitPrice(spIdx);
                int trend = FishingSimulationEconomy.GetMarketTrendPercent(spIdx);
                bool isHot = spIdx == hotIdx;

                string rTag = FishingSimulationEconomy.RarityLabel(sp.Rarity, en);
                r.NameTxt.text = $"[{rTag}] {(en ? sp.NameEn : sp.NameTr)}  (x{have})";
                r.NameTxt.color = FishingSimulationEconomy.RarityColor(sp.Rarity);

                string trStr = isHot ? (en ? "★ HOT +65%" : "★ FIRSAT +%65") : (trend >= 0 ? $"▲ +%{trend}" : $"▼ -%{Mathf.Abs(trend)}");
                r.PriceTxt.text = $"{unit} ₺/kg   [{trStr}]";
                r.PriceTxt.color = isHot ? AccentGold : (trend >= 5 ? AccentGreen : (trend <= -5 ? AccentRed : TextLight));

                r.Sell1Btn.interactable = have > 0;
                r.SellAllBtn.interactable = have > 0;
                r.Sell1Txt.text = en ? "Sell 1" : "1 Sat";
                r.SellAllTxt.text = have > 0 ? (en ? $"Sell {have} (+{FishingSimulationEconomy.QuoteSpecies(spIdx, have)}₺)" : $"{have} Sat (+{FishingSimulationEconomy.QuoteSpecies(spIdx, have)}₺)") : (en ? "Empty" : "Stok Yok");
            }
        }

        private void RefreshGear(bool en)
        {
            int rLv = FishingSimulationEconomy.RodLevel;
            _rodBtnTxt.text = rLv >= 5
                ? (en ? $"🎣 Fishing Rod MAX (Lv.5)\n{FishingSimulationEconomy.RodNamesEn[4]}" : $"🎣 Olta MAX (Sv.5)\n{FishingSimulationEconomy.RodNamesTr[4]}")
                : (en ? $"🎣 Rod: {FishingSimulationEconomy.RodNamesEn[rLv - 1]} (Lv.{rLv})\nUpgrade → {FishingSimulationEconomy.RodNamesEn[rLv]} ({FishingSimulationEconomy.RodUpgradeCosts[rLv]} ₺)"
                      : $"🎣 Olta: {FishingSimulationEconomy.RodNamesTr[rLv - 1]} (Sv.{rLv})\nYükselt → {FishingSimulationEconomy.RodNamesTr[rLv]} ({FishingSimulationEconomy.RodUpgradeCosts[rLv]} ₺)");

            int hLv = FishingSimulationEconomy.HarpoonLevel;
            _harpoonBtnTxt.text = hLv >= 4
                ? (en ? $"🔱 Harpoon MAX (Lv.4)\n{FishingSimulationEconomy.HarpoonNamesEn[3]} · {FishingSimulationEconomy.HarpoonRanges[3]:0}m" : $"🔱 Zıpkın MAX (Sv.4)\n{FishingSimulationEconomy.HarpoonNamesTr[3]} · {FishingSimulationEconomy.HarpoonRanges[3]:0}m")
                : (en ? $"🔱 Harpoon: {FishingSimulationEconomy.HarpoonNamesEn[hLv - 1]} ({FishingSimulationEconomy.HarpoonRanges[hLv - 1]:0}m)\nUpgrade → {FishingSimulationEconomy.HarpoonNamesEn[hLv]} ({FishingSimulationEconomy.HarpoonUpgradeCosts[hLv]} ₺)"
                      : $"🔱 Zıpkın: {FishingSimulationEconomy.HarpoonNamesTr[hLv - 1]} ({FishingSimulationEconomy.HarpoonRanges[hLv - 1]:0}m)\nYükselt → {FishingSimulationEconomy.HarpoonNamesTr[hLv]} ({FishingSimulationEconomy.HarpoonUpgradeCosts[hLv]} ₺)");

            int sLv = FishingSimulationEconomy.ScubaLevel;
            _scubaBtnTxt.text = sLv >= 4
                ? (en ? $"🤿 Scuba MAX (Lv.4)\n{FishingSimulationEconomy.ScubaNamesEn[3]} · {FishingSimulationEconomy.ScubaOxygenSecs[3]:0}s O₂" : $"🤿 Dalgıçlık MAX (Sv.4)\n{FishingSimulationEconomy.ScubaNamesTr[3]} · {FishingSimulationEconomy.ScubaOxygenSecs[3]:0} sn O₂")
                : (en ? $"🤿 Scuba: {FishingSimulationEconomy.ScubaNamesEn[sLv - 1]} ({FishingSimulationEconomy.ScubaOxygenSecs[sLv - 1]:0}s O₂)\nUpgrade → {FishingSimulationEconomy.ScubaNamesEn[sLv]} ({FishingSimulationEconomy.ScubaUpgradeCosts[sLv]} ₺)"
                      : $"🤿 Dalgıç: {FishingSimulationEconomy.ScubaNamesTr[sLv - 1]} ({FishingSimulationEconomy.ScubaOxygenSecs[sLv - 1]:0} sn O₂)\nYükselt → {FishingSimulationEconomy.ScubaNamesTr[sLv]} ({FishingSimulationEconomy.ScubaUpgradeCosts[sLv]} ₺)");

            int selBait = FishingSimulationEconomy.SelectedBait;
            for (int i = 0; i < 4; i++)
            {
                bool active = i == selBait;
                _baitBgs[i].color = active ? CardActive : CardBg;
                int have = FishingSimulationEconomy.GetBaitCount(i);
                string nm = en ? FishingSimulationEconomy.BaitNamesEn[i] : FishingSimulationEconomy.BaitNamesTr[i];
                string stockStr = i == 0 ? (en ? "Unlimited" : "Sınırsız") : $"x{have}";
                _baitLabels[i].text = $"{(active ? "✓ " : "")}{nm}\n{(en ? "Stock" : "Stok")}: {stockStr}";
            }

            var iap = OurWorldIapManager.Instance;
            string pRod = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.FishingCaptainRodId) : "₺14,99";
            string pBait = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.FishingLegendaryBaitId) : "₺9,99";
            bool ownsRod = OurWorldIapManager.IsOwned(OurWorldIapCatalog.FishingCaptainRodId);
            if (_iapFishRodTxt != null)
                _iapFishRodTxt.text = ownsRod
                    ? (en ? "👑 Golden Captain Rod & Neon Harpoon\n✓ OWNED & EQUIPPED" : "👑 Altın Kaptan Oltası & Neon Zıpkın\n✓ SAHİPSİN & KUŞANILDI")
                    : (en ? $"👑 Golden Captain Rod & Neon Harpoon (Cosmetic)\nStore Pack · {pRod}" : $"👑 Altın Kaptan Oltası & Neon Zıpkın (Kozmetik)\nMağaza Paketi · {pRod}");
            if (_iapFishBaitTxt != null)
                _iapFishBaitTxt.text = en
                    ? $"🎁 Legendary Bait Chest (+10 Shrimp, +10 Live Garfish)\nBuy Now · {pBait}"
                    : $"🎁 Efsanevi Yem Sandığı (+10 Karides, +10 Canlı Zargana)\nHemen Al · {pBait}";
        }

        private void RefreshEncyclopedia(SaveData d, bool en)
        {
            for (int i = 0; i < _encLabels.Count && i < FishingSimulationEconomy.SpeciesCount; i++)
            {
                FishSpeciesSpec sp = FishingSimulationEconomy.Catalog[i];
                float bestKg = d != null && d.fishBestWeights != null && i < d.fishBestWeights.Length ? d.fishBestWeights[i] : 0f;
                bool found = bestKg > 0.01f;
                string hab = sp.Habitat switch
                {
                    FishHabitat.Lake => en ? "Emerald Lake" : "Zümrüt Göleti",
                    FishHabitat.StraitAndCoast => en ? "Göksu Strait" : "Göksu Boğazı",
                    _ => en ? "Open Ocean / Dive" : "Açık Okyanus / Dalış"
                };
                string rTag = FishingSimulationEconomy.RarityLabel(sp.Rarity, en);
                _encLabels[i].color = found ? FishingSimulationEconomy.RarityColor(sp.Rarity) : new Color(0.50f, 0.56f, 0.62f);
                _encLabels[i].text = found
                    ? $"✓ [{rTag}] {(en ? sp.NameEn : sp.NameTr)}  ·  {hab}  ·  Rekor: {bestKg:0.0} kg  ·  Min {FishingSimulationEconomy.MinimumSizes[i]} cm · {sp.BasePrice} ₺/kg"
                    : $"❓ [{rTag}] ???  ·  {hab}  ·  ({sp.MinWeightKg:0.0}–{sp.MaxWeightKg:0.0} kg)";
            }
        }

        private void ShowFooter(string msg)
        {
            if (_footerText != null) _footerText.text = msg;
        }

        private Transform CreateScrollVertical(Transform parent, string name, Vector2 pos, Vector2 size, float spacing)
        {
            GameObject scrollGo = CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size,
                new Color(0.05f, 0.09f, 0.14f, 0.72f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.scrollSensitivity = 28f;

            GameObject viewport = CreateRect("Viewport", scrollGo.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f),
                new Color(1f, 1f, 1f, 0.01f), null);
            viewport.AddComponent<RectMask2D>();
            sr.viewport = (RectTransform)viewport.transform;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform cRt = (RectTransform)content.transform;
            cRt.anchorMin = new Vector2(0f, 1f); cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f); cRt.anchoredPosition = Vector2.zero; cRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing; vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = cRt;
            return content.transform;
        }

        private GameObject CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            Color color, Sprite sprite, bool pivotTopLeft = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            if (pivotTopLeft) rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.color = color;
            if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
            return go;
        }

        private Text CreateText(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            if (aMin == new Vector2(0f, 1f) && aMax == new Vector2(0f, 1f)) rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = _font; t.fontSize = fontSize; t.fontStyle = style; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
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
