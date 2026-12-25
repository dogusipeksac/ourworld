using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// The store window: game money packs on top, developer support below, with the store's own local prices.
    /// Older packs are not sold; a player who owns one gets a small row to change its look.
    /// </summary>
    public sealed class PremiumStorePanel : MonoBehaviour
    {
        public static PremiumStorePanel Instance { get; private set; }

        private static readonly OurWorldIconId[] MoneyIcons = { OurWorldIconId.UiCoins, OurWorldIconId.UiBank, OurWorldIconId.UiGift };
        private static readonly OurWorldIconId[] SupportIcons = { OurWorldIconId.FoodTea, OurWorldIconId.FoodCoffee, OurWorldIconId.FriendsHeart, OurWorldIconId.TrophyStar, OurWorldIconId.UiCrown };
        private static readonly Color Pink = new Color(0.98f, 0.52f, 0.64f), Warn = new Color(1.0f, 0.56f, 0.44f);

        private sealed class Offer
        {
            public OurWorldIapProductSpec Spec;
            public Text Title, Label;
            public Button Button;
            public Image Back;
        }

        private readonly System.Collections.Generic.List<Offer> _offers = new System.Collections.Generic.List<Offer>();
        private readonly Button[] _styleBtns = new Button[3];
        private readonly Text[] _styleBtnLabels = new Text[3];

        private GameObject _root, _ownedRow;
        private Text _titleText, _subtitleText, _wallet, _moneyTitle, _supportTitle, _statusText, _restoreBtnLabel, _retryBtnLabel;
        private Button _restoreBtn, _retryBtn;
        private string _notice;
        private Color _noticeColor;
        private bool _isOpen;
        private OurWorldIapManager _iap;

        public bool IsOpen => _isOpen;

        private static bool IsEn => LocalizationService.IsEnglish;
        private static string L(string tr, string en) => IsEn ? en : tr;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static void OpenStore()
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("OurWorld_PremiumStorePanel");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<PremiumStorePanel>();
            }
            Instance.Show();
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

        public void Show()
        {
            if (_root == null) BuildUi();
            Subscribe();
            _iap.RetryStore();
            _notice = null;
            _isOpen = true;
            _root.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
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
            if (_isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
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
            c.sortingOrder = 215;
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
            _titleText = UiArt.Label("Title", card, "", 34, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, topLeft, Vector2.one, new Vector2(36f, -66f), new Vector2(-360f, -20f));
            OurWorldUiKit.UseDisplayFont(_titleText);
            _subtitleText = UiArt.Label("Subtitle", card, "", 19, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, topLeft, Vector2.one, new Vector2(36f, -96f), new Vector2(-360f, -66f));
            _wallet = UiArt.AddWallet(card, new Vector2(-98f, -26f), 230f);
            Button close = OurWorldUiKit.CreateCircularIconButton("BtnClose", card, OurWorldUiKit.IconClose, 54f, 20f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, Close);
            RectTransform closeRt = (RectTransform)close.transform;
            closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = Vector2.one;
            closeRt.anchoredPosition = new Vector2(-26f, -23f);

            // The sections share the height, so the row for past owners can come and go without overlaps.
            RectTransform body = UiArt.Box("Body", card, Vector2.zero, Vector2.one, new Vector2(32f, 96f), new Vector2(-32f, -110f));
            VerticalLayoutGroup column = body.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 14f; column.childControlWidth = column.childControlHeight = column.childForceExpandWidth = true; column.childForceExpandHeight = false;

            RectTransform money = Section(body, "MoneySection", 1.18f, OurWorldUiKit.AccentGold, out _moneyTitle);
            for (int i = 0; i < OurWorldIapCatalog.MoneyPacks.Length; i++) AddOffer(money, OurWorldIapCatalog.MoneyPacks[i], MoneyIcons[i], 28, 24);
            RectTransform support = Section(body, "SupportSection", 1f, Pink, out _supportTitle);
            for (int i = 0; i < OurWorldIapCatalog.DeveloperSupportTiers.Length; i++) AddOffer(support, OurWorldIapCatalog.DeveloperSupportTiers[i], SupportIcons[i], 21, 21);

            RectTransform owned = UiArt.Box("OwnedPacksRow", body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _ownedRow = owned.gameObject;
            LayoutElement ownedSize = _ownedRow.AddComponent<LayoutElement>(); ownedSize.preferredHeight = ownedSize.minHeight = 54f; ownedSize.flexibleHeight = 0f;
            Columns(owned, 14f);
            for (int i = 0; i < 3; i++)
            {
                int pack = i;
                _styleBtns[i] = OurWorldUiKit.CreatePillButton($"BtnStyle_{i}", owned, "", 18, OurWorldUiKit.SurfaceActive, OurWorldUiKit.AccentGold, OurWorldUiKit.AccentGold, out _styleBtnLabels[i], () => HandleStyleCycle(pack));
            }

            _statusText = UiArt.Label("Status", card, "", 19, FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(1f, 0f), new Vector2(36f, 22f), new Vector2(-590f, 82f));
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
            r.anchoredPosition = new Vector2(x, 25f); r.sizeDelta = new Vector2(width, 54f);
        }

        private static void Columns(RectTransform row, float spacing)
        {
            HorizontalLayoutGroup g = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing; g.childControlWidth = g.childControlHeight = g.childForceExpandWidth = g.childForceExpandHeight = true;
        }

        /// <summary>A titled block of the window; returns the row its cards go into.</summary>
        private static RectTransform Section(RectTransform body, string name, float share, Color accent, out Text title)
        {
            RectTransform box = UiArt.Box(name, body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            LayoutElement size = box.gameObject.AddComponent<LayoutElement>(); size.preferredHeight = 0f; size.flexibleHeight = share;
            title = UiArt.Label("Heading", box, "", 23, FontStyle.Bold, accent, TextAnchor.MiddleLeft, new Vector2(0f, 1f), Vector2.one, new Vector2(4f, -34f), new Vector2(-4f, 0f));
            RectTransform row = UiArt.Box("Row", box, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -40f));
            Columns(row, 16f);
            return row;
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
