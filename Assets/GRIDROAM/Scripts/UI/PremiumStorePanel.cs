using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// The real-money store window with four clean tabs:
    /// 0) Simulation Special Permanent Pro Packs (10 Non-Consumable packs, one per simulation)
    /// 1) Premium 3D Luxury Outfits (8 Non-Consumable 20–30 TL designer outfits with live Wear/Unequip)
    /// 2) Game Money Packs (3 Consumable packs)
    /// 3) Developer Support (5 Consumable thank-you tiers)
    /// Older legacy packs are never sold; a player who already owns one gets a small row to change its look.
    /// </summary>
    public sealed class PremiumStorePanel : MonoBehaviour
    {
        public const int CanvasSortingOrder = 320;
        public static PremiumStorePanel Instance { get; private set; }

        public const int TabSimSpecials = 0;
        public const int TabOutfits = 1;
        public const int TabMoney = 2;
        public const int TabSupport = 3;
        private const int TabCount = 4;

        private static readonly OurWorldIconId[] SimSpecialIcons =
        {
            OurWorldIconId.DiveSpecialTank, // sim_diving_scuba
            OurWorldIconId.UiTractor,       // sim_agro_master
            OurWorldIconId.TackleRod,       // sim_fishing_sonar
            OurWorldIconId.GarageWrench,    // sim_auto_prokit
            OurWorldIconId.UiBroom,         // sim_wash_turbo
            OurWorldIconId.UiParking,       // sim_valet_vip
            OurWorldIconId.UiGps,           // sim_parking_pilot
            OurWorldIconId.SportFootball,   // sim_sports_pro
            OurWorldIconId.RaceFlag,        // sim_carrace_nitro
            OurWorldIconId.GarageNitro,     // sim_motorace_gp
        };

        private static readonly OurWorldIconId[] OutfitIcons =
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

        private static readonly OurWorldIconId[] MoneyIcons = { OurWorldIconId.UiCoins, OurWorldIconId.UiBank, OurWorldIconId.UiGift };
        private static readonly OurWorldIconId[] SupportIcons = { OurWorldIconId.FoodTea, OurWorldIconId.FoodCoffee, OurWorldIconId.FriendsHeart, OurWorldIconId.TrophyStar, OurWorldIconId.UiCrown };
        private static readonly Color Pink = new Color(0.98f, 0.52f, 0.64f), Warn = new Color(1.0f, 0.56f, 0.44f);

        private sealed class Offer
        {
            public OurWorldIapProductSpec Spec;
            public Text Title, Detail, Tag, Label;
            public Button Button;
            public Image Back;
        }

        private readonly List<Offer> _offers = new List<Offer>();
        private readonly Button[] _tabBtns = new Button[TabCount];
        private readonly Image[] _tabBgs = new Image[TabCount];
        private readonly Text[] _tabLabels = new Text[TabCount];
        private readonly GameObject[] _tabViews = new GameObject[TabCount];
        private readonly Button[] _styleBtns = new Button[3];
        private readonly Text[] _styleBtnLabels = new Text[3];

        private GameObject _root, _ownedRow;
        private Text _titleText, _subtitleText, _wallet, _specialsTitle, _outfitsTitle, _moneyTitle, _supportTitle, _statusText, _restoreBtnLabel, _retryBtnLabel;
        private Button _restoreBtn, _retryBtn;
        private string _notice;
        private Color _noticeColor;
        private int _activeTab;
        private bool _isOpen;
        private OurWorldIapManager _iap;

        public bool IsOpen => _isOpen;
        public int ActiveTab => _activeTab;

        private static bool IsEn => LocalizationService.IsEnglish;
        private static string L(string tr, string en) => IsEn ? en : tr;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static void OpenStore() => OpenStore(TabSimSpecials);

        public static void OpenStore(int initialTab)
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("OurWorld_PremiumStorePanel");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<PremiumStorePanel>();
            }
            Instance.Show(initialTab);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (_isOpen) PlayerModeController.Instance?.SetModalLock(this, false);
            if (Instance == this) Instance = null;
        }

        public void Show(int initialTab = TabSimSpecials)
        {
            if (_root == null) BuildUi();
            Subscribe();
            _iap.RetryStore();
            _notice = null;
            _isOpen = true;
            _root.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
            SelectTab(Mathf.Clamp(initialTab, 0, TabCount - 1));
        }

        public void SelectTab(int tab)
        {
            _activeTab = Mathf.Clamp(tab, 0, TabCount - 1);
            if (_root == null) return;
            for (int i = 0; i < TabCount; i++)
            {
                bool on = i == _activeTab;
                if (_tabViews[i] != null) _tabViews[i].SetActive(on);
                if (_tabBgs[i] != null) _tabBgs[i].color = on ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceBg;
                if (_tabLabels[i] != null) _tabLabels[i].color = on ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary;
            }
            RefreshView();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_root != null) _root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void Update()
        {
            if (MainMenuController.Instance == null && _isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }

        private void Subscribe()
        {
            OurWorldIapManager iap = OurWorldIapManager.EnsureInstance();
            if (_iap == iap) return;
            Unsubscribe();
            _iap = iap;
            iap.OnInitialized += RefreshView;
            iap.OnProductsLoaded += RefreshView;
            iap.OnEntitlementsChanged += RefreshView;
            iap.OnPurchaseSuccess += HandlePurchaseSuccess;
            iap.OnPurchaseFailed += HandlePurchaseFailed;
            iap.OnPurchaseDeferred += HandlePurchaseDeferred;
        }

        private void Unsubscribe()
        {
            if (_iap == null) return;
            _iap.OnInitialized -= RefreshView;
            _iap.OnProductsLoaded -= RefreshView;
            _iap.OnEntitlementsChanged -= RefreshView;
            _iap.OnPurchaseSuccess -= HandlePurchaseSuccess;
            _iap.OnPurchaseFailed -= HandlePurchaseFailed;
            _iap.OnPurchaseDeferred -= HandlePurchaseDeferred;
            _iap = null;
        }

        private void HandlePurchaseSuccess(string productId) => Notice(OurWorldIapManager.SuccessMessage(productId, IsEn), OurWorldIapCatalog.IsDeveloperSupport(productId) ? Pink : OurWorldUiKit.AccentGreen);
        private void HandlePurchaseFailed(string productId, string reason) => Notice(_iap.LastStatusMessage, reason == "UserCancelled" ? OurWorldUiKit.TextSecondary : Warn);
        private void HandlePurchaseDeferred(string productId) => Notice(_iap.LastStatusMessage, OurWorldUiKit.AccentGold);

        private void Notice(string text, Color color)
        {
            _notice = text; _noticeColor = color;
            RefreshView();
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_PremiumStore", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            Canvas c = cGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = CanvasSortingOrder; // Above MainMenu (300), below FastTravelChoiceModal (340) & WhatsNew (900)
            OurWorldUiKit.ApplyResponsiveScaler(cGo.GetComponent<CanvasScaler>());

            _root = UiArt.Box("PremiumStoreScrim", cGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            _root.AddComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject cardGo = new GameObject("PremiumStoreCard", typeof(RectTransform), typeof(Image));
            RectTransform card = (RectTransform)cardGo.transform;
            card.SetParent(OurWorldUiKit.EnsureSafeAreaContainer(_root.transform), false);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(1380f, 840f);
            ResponsiveTabletLayout.FitModalToSafeArea(card);
            OurWorldUiKit.ApplyRounded(cardGo.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card, 28f, -12f, 0.65f);
            OurWorldUiKit.AddSoftTopGlow(card, OurWorldUiKit.AccentGold, 160f, 0.20f);
            OurWorldUiKit.AddHairlineBorder(card, OurWorldUiKit.CardOutlineSprite, new Color(1.0f, 0.80f, 0.24f, 0.52f));

            Vector2 topLeft = new Vector2(0f, 1f);
            _titleText = UiArt.Label("Title", card, "", 34, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, topLeft, Vector2.one, new Vector2(36f, -62f), new Vector2(-360f, -16f));
            OurWorldUiKit.UseDisplayFont(_titleText);
            _subtitleText = UiArt.Label("Subtitle", card, "", 18, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, topLeft, Vector2.one, new Vector2(36f, -92f), new Vector2(-360f, -62f));
            _wallet = UiArt.AddWallet(card, new Vector2(-98f, -24f), 230f);
            Button close = OurWorldUiKit.CreateCircularIconButton("BtnClose", card, OurWorldUiKit.IconClose, 54f, 20f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, Close);
            RectTransform closeRt = (RectTransform)close.transform;
            closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = Vector2.one;
            closeRt.anchoredPosition = new Vector2(-26f, -21f);

            // Top category tab strip (4 crisp non-overlapping tabs)
            RectTransform tabRow = UiArt.Box("TabRow", card, topLeft, Vector2.one, new Vector2(32f, -152f), new Vector2(-32f, -102f));
            Columns(tabRow, 12f);
            OurWorldIconId[] tabIcons = { OurWorldIconId.UiCrown, OurWorldIconId.StyleJacket, OurWorldIconId.UiCoins, OurWorldIconId.FriendsHeart };
            string[] tabNames = { "TabSpecials", "TabOutfits", "TabMoney", "TabSupport" };
            for (int i = 0; i < TabCount; i++)
            {
                int tabIdx = i;
                Button tb = OurWorldUiKit.CreatePillButton(tabNames[i], tabRow, "", 19, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, Color.clear, out Text tl, () => { GameFeelAudio.PlayUiClick(); SelectTab(tabIdx); });
                UiArt.AddTabIcon(tb, tl, tabIcons[i], 32f);
                _tabBtns[i] = tb;
                _tabBgs[i] = (Image)tb.targetGraphic;
                _tabLabels[i] = tl;
            }

            // Main content area shared by the 3 tab views + optional legacy past-owner row
            RectTransform body = UiArt.Box("Body", card, Vector2.zero, Vector2.one, new Vector2(32f, 94f), new Vector2(-32f, -164f));
            VerticalLayoutGroup column = body.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 12f; column.childControlWidth = column.childControlHeight = column.childForceExpandWidth = true; column.childForceExpandHeight = false;

            // --- TAB 0: 10 Simulation Special Permanent Pro Packs (clean 5x2 grid: all 10 visible at once, zero scroll/overlap!) ---
            RectTransform specialsBox = UiArt.Box("SimSpecialsSection", body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            LayoutElement specialsSize = specialsBox.gameObject.AddComponent<LayoutElement>();
            specialsSize.preferredHeight = 0f; specialsSize.flexibleHeight = 1f;
            _tabViews[TabSimSpecials] = specialsBox.gameObject;
            _specialsTitle = UiArt.Label("Heading", specialsBox, "", 22, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft, topLeft, Vector2.one, new Vector2(4f, -32f), new Vector2(-4f, 0f));

            RectTransform specialsGrid = UiArt.Box("SpecialsGrid", specialsBox, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -38f));
            VerticalLayoutGroup specialsRows = specialsGrid.gameObject.AddComponent<VerticalLayoutGroup>();
            specialsRows.spacing = 12f;
            specialsRows.childControlWidth = specialsRows.childControlHeight = specialsRows.childForceExpandWidth = specialsRows.childForceExpandHeight = true;

            int specialCount = OurWorldIapCatalog.SimulationSpecialItems.Length;
            int cols = 5;
            for (int r = 0; r < specialCount; r += cols)
            {
                RectTransform rowBox = UiArt.Box("SpecialRow_" + (r / cols), specialsGrid, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                LayoutElement rle = rowBox.gameObject.AddComponent<LayoutElement>();
                rle.preferredHeight = 0f; rle.flexibleHeight = 1f;
                Columns(rowBox, 12f);
                for (int cIdx = 0; cIdx < cols && (r + cIdx) < specialCount; cIdx++)
                {
                    int idx = r + cIdx;
                    AddSimSpecialOffer(rowBox, OurWorldIapCatalog.SimulationSpecialItems[idx], SimSpecialIcons[idx % SimSpecialIcons.Length]);
                }
            }

            // --- TAB 1: 8 Premium 3D Luxury Outfits (clean 4x2 grid: studio portraits + Buy / Wear / Wearing) ---
            RectTransform outfitsBox = UiArt.Box("PremiumOutfitsSection", body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            LayoutElement outfitsSize = outfitsBox.gameObject.AddComponent<LayoutElement>();
            outfitsSize.preferredHeight = 0f; outfitsSize.flexibleHeight = 1f;
            _tabViews[TabOutfits] = outfitsBox.gameObject;
            _outfitsTitle = UiArt.Label("Heading", outfitsBox, "", 22, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft, topLeft, Vector2.one, new Vector2(4f, -32f), new Vector2(-4f, 0f));

            RectTransform outfitsGrid = UiArt.Box("OutfitsGrid", outfitsBox, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -38f));
            VerticalLayoutGroup outfitRows = outfitsGrid.gameObject.AddComponent<VerticalLayoutGroup>();
            outfitRows.spacing = 12f;
            outfitRows.childControlWidth = outfitRows.childControlHeight = outfitRows.childForceExpandWidth = outfitRows.childForceExpandHeight = true;

            int outfitCount = OurWorldIapCatalog.PremiumOutfits.Length;
            int oCols = 4;
            for (int r = 0; r < outfitCount; r += oCols)
            {
                RectTransform rowBox = UiArt.Box("OutfitRow_" + (r / oCols), outfitsGrid, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                LayoutElement rle = rowBox.gameObject.AddComponent<LayoutElement>();
                rle.preferredHeight = 0f; rle.flexibleHeight = 1f;
                Columns(rowBox, 12f);
                for (int cIdx = 0; cIdx < oCols && (r + cIdx) < outfitCount; cIdx++)
                {
                    int idx = r + cIdx;
                    AddSimSpecialOffer(rowBox, OurWorldIapCatalog.PremiumOutfits[idx], OutfitIcons[idx % OutfitIcons.Length], isOutfit: true);
                }
            }

            // --- TAB 2: Money Packs (3 cards) ---
            RectTransform money = Section(body, "MoneySection", 1f, OurWorldUiKit.AccentGold, out _moneyTitle, out GameObject moneyBox);
            _tabViews[TabMoney] = moneyBox;
            for (int i = 0; i < OurWorldIapCatalog.MoneyPacks.Length; i++) AddOffer(money, OurWorldIapCatalog.MoneyPacks[i], MoneyIcons[i], 28, 24);

            // --- TAB 3: Developer Support (5 cards) ---
            RectTransform support = Section(body, "SupportSection", 1f, Pink, out _supportTitle, out GameObject supportBox);
            _tabViews[TabSupport] = supportBox;
            for (int i = 0; i < OurWorldIapCatalog.DeveloperSupportTiers.Length; i++) AddOffer(support, OurWorldIapCatalog.DeveloperSupportTiers[i], SupportIcons[i], 21, 21);

            RectTransform owned = UiArt.Box("OwnedPacksRow", body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _ownedRow = owned.gameObject;
            LayoutElement ownedSize = _ownedRow.AddComponent<LayoutElement>(); ownedSize.preferredHeight = ownedSize.minHeight = 52f; ownedSize.flexibleHeight = 0f;
            Columns(owned, 14f);
            for (int i = 0; i < 3; i++)
            {
                int pack = i;
                _styleBtns[i] = OurWorldUiKit.CreatePillButton($"BtnStyle_{i}", owned, "", 18, OurWorldUiKit.SurfaceActive, OurWorldUiKit.AccentGold, OurWorldUiKit.AccentGold, out _styleBtnLabels[i], () => HandleStyleCycle(pack));
            }

            _statusText = UiArt.Label("Status", card, "", 19, FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(1f, 0f), new Vector2(36f, 20f), new Vector2(-590f, 80f));
            _retryBtn = OurWorldUiKit.CreatePillButton("BtnRetryStore", card, "", 19, OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _retryBtnLabel, () => { _notice = null; _iap?.RetryStore(); RefreshView(); });
            Foot(_retryBtn, -356f, 210f);
            _restoreBtn = OurWorldUiKit.CreatePillButton("BtnRestorePurchases", card, "", 19, OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentSky, out _restoreBtnLabel, HandleRestoreClicked);
            Foot(_restoreBtn, -32f, 310f);

            _root.SetActive(false);
        }

        private static void Foot(Button b, float x, float width)
        {
            RectTransform r = (RectTransform)b.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
            r.anchoredPosition = new Vector2(x, 23f); r.sizeDelta = new Vector2(width, 54f);
        }

        private static void Columns(RectTransform row, float spacing)
        {
            HorizontalLayoutGroup g = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing; g.childControlWidth = g.childControlHeight = g.childForceExpandWidth = g.childForceExpandHeight = true;
        }

        private static RectTransform Section(RectTransform body, string name, float share, Color accent, out Text title, out GameObject boxGo)
        {
            RectTransform box = UiArt.Box(name, body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            boxGo = box.gameObject;
            LayoutElement size = box.gameObject.AddComponent<LayoutElement>(); size.preferredHeight = 0f; size.flexibleHeight = share;
            title = UiArt.Label("Heading", box, "", 23, FontStyle.Bold, accent, TextAnchor.MiddleLeft, new Vector2(0f, 1f), Vector2.one, new Vector2(4f, -34f), new Vector2(-4f, 0f));
            RectTransform row = UiArt.Box("Row", box, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -42f));
            Columns(row, 16f);
            return row;
        }

        private void AddSimSpecialOffer(RectTransform row, OurWorldIapProductSpec spec, OurWorldIconId icon, bool isOutfit = false)
        {
            RectTransform card = UiArt.Box("Offer_" + spec.ProductId.Substring(spec.ProductId.LastIndexOf('.') + 1), row, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Color bg = OurWorldUiKit.SurfaceBg; bg.a = 1f;
            OurWorldUiKit.ApplyRounded(card.gameObject.AddComponent<Image>(), OurWorldUiKit.SubCardSprite, bg);
            LayoutElement size = card.gameObject.AddComponent<LayoutElement>(); size.preferredWidth = 0f; size.flexibleWidth = 1f;
            OurWorldUiKit.AddSoftTopGlow(card, spec.AccentColor, 84f, 0.22f);
            OurWorldUiKit.AddHairlineBorder(card, OurWorldUiKit.SubCardOutlineSprite, new Color(spec.AccentColor.r, spec.AccentColor.g, spec.AccentColor.b, 0.55f));

            var offer = new Offer { Spec = spec };
            offer.Tag = UiArt.Label("SimTag", card, "", 12, FontStyle.Bold, spec.AccentColor, TextAnchor.MiddleCenter, new Vector2(0f, 1f), Vector2.one, new Vector2(8f, -26f), new Vector2(-8f, -6f), 10);
            float picBot = isOutfit ? 132f : 152f;
            float titleBot = isOutfit ? 100f : 118f;
            float titleTop = isOutfit ? 130f : 150f;
            float detailTop = isOutfit ? 98f : 116f;
            Image picture = UiArt.Picture("Icon", card, OurWorldItemIcons.Get(icon), Color.white, Vector2.zero, Vector2.one, new Vector2(isOutfit ? 10f : 18f, picBot), new Vector2(isOutfit ? -10f : -18f, -26f));
            picture.preserveAspect = true;
            offer.Title = UiArt.Label("Title", card, "", isOutfit ? 19 : 18, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1f, 0f), new Vector2(8f, titleBot), new Vector2(-8f, titleTop), 12);
            offer.Detail = UiArt.Label("Detail", card, "", 13, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.UpperCenter, Vector2.zero, new Vector2(1f, 0f), new Vector2(10f, 60f), new Vector2(-10f, detailTop), 10);
            offer.Detail.horizontalOverflow = HorizontalWrapMode.Wrap;
            offer.Detail.verticalOverflow = VerticalWrapMode.Truncate;
            offer.Button = UiArt.AddButton(card, "BtnBuy", "", spec.AccentColor, () => HandleOfferAction(spec.ProductId), Vector2.zero, new Vector2(1f, 0f), new Vector2(12f, 10f), new Vector2(-12f, 54f), true, 18);
            offer.Back = (Image)offer.Button.targetGraphic;
            offer.Label = offer.Button.GetComponentInChildren<Text>();
            _offers.Add(offer);
        }

        private void AddOffer(RectTransform row, OurWorldIapProductSpec spec, OurWorldIconId icon, int titleSize, int priceSize)
        {
            RectTransform card = UiArt.Box("Offer_" + spec.ProductId.Substring(spec.ProductId.LastIndexOf('.') + 1), row, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Color bg = OurWorldUiKit.SurfaceBg; bg.a = 1f;
            OurWorldUiKit.ApplyRounded(card.gameObject.AddComponent<Image>(), OurWorldUiKit.SubCardSprite, bg);
            // Equal columns whatever the length of the texts.
            LayoutElement size = card.gameObject.AddComponent<LayoutElement>(); size.preferredWidth = 0f; size.flexibleWidth = 1f;
            OurWorldUiKit.AddSoftTopGlow(card, spec.AccentColor, 110f, 0.22f);
            OurWorldUiKit.AddHairlineBorder(card, OurWorldUiKit.SubCardOutlineSprite, new Color(spec.AccentColor.r, spec.AccentColor.g, spec.AccentColor.b, 0.5f));
            Image picture = UiArt.Picture("Icon", card, OurWorldItemIcons.Get(icon), Color.white, Vector2.zero, Vector2.one, new Vector2(12f, 114f), new Vector2(-12f, -10f));
            picture.preserveAspect = true;

            var offer = new Offer { Spec = spec };
            offer.Title = UiArt.Label("Title", card, "", titleSize, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1f, 0f), new Vector2(10f, 74f), new Vector2(-10f, 112f), 14);
            offer.Button = UiArt.AddButton(card, "BtnBuy", "", spec.AccentColor, () => HandleBuyClicked(spec.ProductId), Vector2.zero, new Vector2(1f, 0f), new Vector2(14f, 14f), new Vector2(-14f, 70f), true, priceSize);
            offer.Back = (Image)offer.Button.targetGraphic;
            offer.Label = offer.Button.GetComponentInChildren<Text>();
            _offers.Add(offer);
        }

        private void HandleOfferAction(string productId)
        {
            if (OurWorldIapCatalog.IsPremiumOutfit(productId) && OurWorldIapManager.IsOwned(productId))
            {
                bool wearing = PlayerPremiumOutfitSystem.GetEquippedProductId() == productId;
                PlayerPremiumOutfitSystem.Equip(wearing ? string.Empty : productId, playFeedback: true);
                OurWorldIapProductSpec spec = OurWorldIapCatalog.Find(productId);
                string title = spec != null ? (IsEn ? spec.TitleEn : spec.TitleTr) : productId;
                Notice(wearing
                    ? L("Klasik kıyafete dönüldü.", "Switched back to classic wardrobe.")
                    : L($"Giyildi: {title}", $"Equipped: {title}"), OurWorldUiKit.AccentTeal);
                return;
            }
            HandleBuyClicked(productId);
        }

        private void HandleBuyClicked(string productId)
        {
            Subscribe();
            _notice = null;
            _iap.Buy(productId);
            RefreshView();
        }

        private void HandleRestoreClicked()
        {
            Subscribe();
            _notice = null;
            _iap.RestorePurchases((ok, msg) => Notice(msg, ok ? OurWorldUiKit.AccentTeal : Warn));
            RefreshView();
        }

        private void HandleStyleCycle(int idx)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            if (idx == 0 && d.ownsIapTacticalWeaponSkins)
            {
                d.equippedTacticalWeaponSkin = (d.equippedTacticalWeaponSkin + 1) % TacticalWeaponCatalog.SkinNamesTr.Length;
            }
            else if (idx == 1 && d.ownsIapLuxuryGarageBoat)
            {
                d.equippedVipCarFinish = (d.equippedVipCarFinish + 1) % 4;
                d.equipVipYachtTrim = true;
            }
            else if (idx == 2 && d.ownsIapVipPetAccessories)
            {
                // Crown and bow tie, crown, bow tie, nothing
                int look = (d.equipVipPetCrown ? 0 : 2) + (d.equipVipPetCollarBowtie ? 0 : 1);
                look = (look + 1) % 4;
                d.equipVipPetCrown = look < 2; d.equipVipPetCollarBowtie = look % 2 == 0;
            }
            else return;
            SaveManager.Instance.TrySave();
            OurWorldIapManager.ApplyAllCosmeticsLive();
            GameFeelAudio.PlayUiClick();
            RefreshView();
        }

        private static string GetVipCarFinishName(int finish)
        {
            return finish switch
            {
                1 => L("Altın Krom", "Gold Chrome"),
                2 => L("Gece Moru", "Midnight Pearl"),
                3 => L("Zümrüt", "Emerald Gloss"),
                _ => L("Standart", "Standard")
            };
        }

        private static string GetVipPetStyleName(SaveData d)
        {
            if (d.equipVipPetCrown && d.equipVipPetCollarBowtie) return L("Taç ve papyon", "Crown and bow tie");
            if (d.equipVipPetCrown) return L("Taç", "Crown");
            return d.equipVipPetCollarBowtie ? L("Papyon", "Bow tie") : L("Kapalı", "Off");
        }

        public void RefreshView()
        {
            if (_root == null || !_isOpen) return;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool busy = _iap != null && _iap.IsBusy;
            bool ready = _iap != null && _iap.IsProductsLoaded;
            bool down = !ready && _iap != null && _iap.IsStoreUnavailable;

            _titleText.text = L("Mağaza", "Store");
            _subtitleText.text = L("Fiyatlar gerçek paradır, ödeme mağaza hesabından alınır", "Prices are real money, paid through your store account");
            _wallet.text = $"{(d != null ? d.money : 0):N0} ₺";
            _tabLabels[TabSimSpecials].text = L("Simülasyon Özel (10)", "Sim Specials (10)");
            _tabLabels[TabOutfits].text = L("Kıyafetler (8)", "Outfits (8)");
            _tabLabels[TabMoney].text = L("Oyun Parası", "Game Money");
            _tabLabels[TabSupport].text = L("Destek", "Support");
            _specialsTitle.text = L("Her simülasyona özel kalıcı ekipmanlar — bir kez al, hep kullan", "Permanent special upgrades for every simulation — buy once, keep forever");
            _outfitsTitle.text = L("3D özel tasarım kıyafetler (20–30 ₺) — bir kez al, yaya ve araçta dilediğin zaman giy", "Designer 3D luxury outfits — buy once, wear on foot and inside every vehicle forever");
            _moneyTitle.text = L("Oyun parası yükle", "Add game money");
            _supportTitle.text = L("Geliştiriciye destek ol: teşekkür içindir, oyunda bir şey vermez", "Support the developer: a thank-you that gives nothing in the game");
            _restoreBtnLabel.text = L("Satın Alımları Geri Yükle", "Restore Purchases");
            _restoreBtn.interactable = !busy;
            _retryBtnLabel.text = L("Tekrar Dene", "Try Again");
            _retryBtn.gameObject.SetActive(down);

            if (busy) SetStatus(L("Satın alma sürüyor...", "Purchase in progress..."), OurWorldUiKit.AccentGold);
            else if (!string.IsNullOrEmpty(_notice)) SetStatus(_notice, _noticeColor);
            else if (down) SetStatus(L("Mağazaya ulaşılamadı. İnternetini kontrol edip tekrar dene.", "Could not reach the store. Check your internet and try again."), Warn);
            else if (!ready) SetStatus(L("Fiyatlar mağazadan alınıyor...", "Getting prices from the store..."), OurWorldUiKit.TextSecondary);
            else SetStatus(string.Empty, OurWorldUiKit.TextSecondary);

            foreach (Offer o in _offers)
            {
                o.Title.text = IsEn ? o.Spec.TitleEn : o.Spec.TitleTr;
                if (o.Tag != null)
                {
                    string simTag = IsEn ? o.Spec.SimTagEn : o.Spec.SimTagTr;
                    o.Tag.text = (simTag ?? "").ToUpperInvariant() + "  ·  " + L("KALICI", "PERMANENT");
                }
                if (o.Detail != null)
                {
                    o.Detail.text = IsEn ? o.Spec.DescEn : o.Spec.DescTr;
                }

                bool nonConsumable = o.Spec.Type == UnityEngine.Purchasing.ProductType.NonConsumable;
                bool owned = nonConsumable && OurWorldIapManager.IsOwned(o.Spec.ProductId);
                if (owned)
                {
                    if (OurWorldIapCatalog.IsPremiumOutfit(o.Spec.ProductId))
                    {
                        bool wearing = PlayerPremiumOutfitSystem.GetEquippedProductId() == o.Spec.ProductId;
                        o.Button.transition = Selectable.Transition.ColorTint;
                        o.Button.interactable = !busy;
                        o.Label.text = wearing ? L("✓ Üzerinde", "✓ Wearing") : L("Giy", "Wear");
                        o.Back.color = wearing ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentTeal;
                        o.Label.color = OurWorldUiKit.InkDark;
                        continue;
                    }
                    o.Label.text = L("✓ Aktif", "✓ Active");
                    o.Button.transition = Selectable.Transition.None;
                    o.Button.interactable = false;
                    o.Back.color = OurWorldUiKit.AccentTeal;
                    o.Label.color = OurWorldUiKit.InkDark;
                    continue;
                }

                o.Button.transition = Selectable.Transition.ColorTint;

                string price = _iap != null && _iap.IsProductAvailable(o.Spec.ProductId) ? _iap.GetStorePrice(o.Spec.ProductId) : null;
                bool on = price != null && !busy;
                o.Label.text = price ?? (ready ? L("Şu an yok", "Not available") : down ? L("Fiyat yok", "No price") : "...");
                o.Button.interactable = on;
                o.Back.color = on ? o.Spec.AccentColor : OurWorldUiKit.SurfaceSoft;
                o.Label.color = on ? UiArt.InkOn(o.Spec.AccentColor) : OurWorldUiKit.TextMuted;
            }

            bool any = false;
            for (int i = 0; i < 3; i++)
            {
                bool owned = d != null && OurWorldIapManager.IsOwned(OurWorldIapCatalog.All[i].ProductId);
                _styleBtns[i].gameObject.SetActive(owned);
                any |= owned;
                if (!owned) continue;
                int skin = Mathf.Clamp(d.equippedTacticalWeaponSkin, 0, TacticalWeaponCatalog.SkinNamesTr.Length - 1);
                _styleBtnLabels[i].text = i == 0 ? L("Silah: ", "Weapon: ") + (IsEn ? TacticalWeaponCatalog.SkinNamesEn : TacticalWeaponCatalog.SkinNamesTr)[skin]
                    : i == 1 ? L("Araba: ", "Car: ") + GetVipCarFinishName(d.equippedVipCarFinish)
                    : L("Evcil hayvan: ", "Pet: ") + GetVipPetStyleName(d);
            }
            _ownedRow.SetActive(any);
        }

        private void SetStatus(string text, Color color)
        {
            _statusText.text = text;
            _statusText.color = color;
        }
    }
}
