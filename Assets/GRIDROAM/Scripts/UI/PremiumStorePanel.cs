using System;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Flagship Illustrated VIP Cosmetic &amp; Luxury Store ("VIP Mağaza / Premium Store"):
    /// Displays Our World's 3 Non-Consumable IAP packs with live localized App Store / Google Play pricing,
    /// illustrated icons, live equip/style controls once owned, pending/deferred/failed feedback states,
    /// and the mandatory iOS "Restore Purchases" button.
    /// </summary>
    public sealed class PremiumStorePanel : MonoBehaviour
    {
        public static PremiumStorePanel Instance { get; private set; }

        private GameObject _root;
        private Text _titleText;
        private Text _subtitleText;
        private Text _statusText;
        private Button _restoreBtn;
        private Text _restoreBtnLabel;

        private readonly Text[] _cardTitleTexts = new Text[3];
        private readonly Text[] _cardDescTexts = new Text[3];
        private readonly Button[] _buyBtns = new Button[3];
        private readonly Image[] _buyBtnBgs = new Image[3];
        private readonly Text[] _buyBtnLabels = new Text[3];
        private readonly Button[] _styleBtns = new Button[3];
        private readonly Text[] _styleBtnLabels = new Text[3];

        private Text _supportTitleText;
        private readonly Button[] _supportBtns = new Button[5];
        private readonly Image[] _supportBtnBgs = new Image[5];
        private readonly Text[] _supportBtnLabels = new Text[5];

        private bool _isOpen;
        private bool _subscribed;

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
            UnsubscribeIap();
            if (_isOpen) PlayerModeController.Instance?.SetModalLock(this, false);
            if (Instance == this) Instance = null;
        }

        public void Show()
        {
            if (_root == null) BuildUi();
            EnsureIapManagerSubscribed();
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
            if (!_isOpen) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        private void EnsureIapManagerSubscribed()
        {
            if (_subscribed) return;
            if (OurWorldIapManager.Instance == null)
            {
                GameObject go = new GameObject("OurWorld_IAPManager");
                DontDestroyOnLoad(go);
                go.AddComponent<OurWorldIapManager>();
            }
            OurWorldIapManager iap = OurWorldIapManager.Instance;
            if (iap == null) return;
            iap.OnInitialized += RefreshView;
            iap.OnProductsLoaded += RefreshView;
            iap.OnEntitlementsChanged += RefreshView;
            iap.OnPurchaseSuccess += HandlePurchaseSuccess;
            iap.OnPurchaseFailed += HandlePurchaseFailed;
            iap.OnPurchaseDeferred += HandlePurchaseDeferred;
            _subscribed = true;
        }

        private void UnsubscribeIap()
        {
            if (!_subscribed || OurWorldIapManager.Instance == null) return;
            OurWorldIapManager iap = OurWorldIapManager.Instance;
            iap.OnInitialized -= RefreshView;
            iap.OnProductsLoaded -= RefreshView;
            iap.OnEntitlementsChanged -= RefreshView;
            iap.OnPurchaseSuccess -= HandlePurchaseSuccess;
            iap.OnPurchaseFailed -= HandlePurchaseFailed;
            iap.OnPurchaseDeferred -= HandlePurchaseDeferred;
            _subscribed = false;
        }

        private void HandlePurchaseSuccess(string productId)
        {
            OurWorldIapProductSpec spec = OurWorldIapCatalog.Find(productId);
            string nm = spec != null ? (IsEn ? spec.TitleEn : spec.TitleTr) : productId;
            if (OurWorldIapCatalog.IsDeveloperSupport(productId))
            {
                SetStatus(L($"❤ Desteğin için çok teşekkürler! ({nm})", $"❤ Thank you so much for your support! ({nm})"),
                    OurWorldUiKit.AccentGold);
            }
            else
            {
                SetStatus(L($"★ Satın alma tamamlandı! {nm} kalıcı olarak açıldı.", $"★ Purchase complete! {nm} permanently unlocked."),
                    OurWorldUiKit.AccentTeal);
            }
            RefreshView();
        }

        private void HandlePurchaseFailed(string productId, string reason)
        {
            string msg = OurWorldIapManager.Instance != null && !string.IsNullOrEmpty(OurWorldIapManager.Instance.LastStatusMessage)
                ? OurWorldIapManager.Instance.LastStatusMessage
                : L($"Satın alma tamamlanamadı ({reason}).", $"Purchase did not complete ({reason}).");
            SetStatus(msg, new Color(1.0f, 0.56f, 0.44f));
            RefreshView();
        }

        private void HandlePurchaseDeferred(string productId)
        {
            SetStatus(L("Satın alma ebeveyn / mağaza onayı bekliyor.", "Purchase is pending approval (Ask-to-Buy)."),
                OurWorldUiKit.AccentGold);
            RefreshView();
        }

        private void SetStatus(string text, Color color)
        {
            if (_statusText == null) return;
            _statusText.text = text;
            _statusText.color = color;
        }

        // What each pack holds, one item per line. The full store texts stay in the catalogue.
        private static readonly string[] ShortTr = { "Bütün silahlara 4 kaplama\nAltın, Neon, Karbon, Kırmızı", "3 ayna parlak araba boyası\nNeon alt aydınlatma\nGölette Altın Yat, %15 hızlı", "Altın taç, tasma ve papyon\nBahçede kraliyet kulübesi\nParlayan oyun topu" };
        private static readonly string[] ShortEn = { "4 finishes for every weapon\nGold, Neon, Carbon, Crimson", "3 mirror gloss car paints\nNeon underglow\nGolden Yacht on the lake, 15% faster", "Gold crown, collar and bow tie\nRoyal pet house at home\nGlowing fetch ball" };
        private static readonly string[] PackPhotos = { null, "gallery", null };

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_PremiumStore", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            Canvas c = cGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 215;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);

            _root = new GameObject("PremiumStoreScrim", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(cGo.transform, false);
            RectTransform srt = (RectTransform)_root.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            _root.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(_root.transform);

            GameObject card = new GameObject("PremiumStoreCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(1380f, 840f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform, 28f, -12f, 0.65f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentGold, 160f, 0.20f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(1.0f, 0.80f, 0.24f, 0.52f));

            _titleText = OurWorldUiKit.CreateText("Title", card.transform, "", 32, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            RectTransform trt = _titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(36f, -22f); trt.sizeDelta = new Vector2(-140f, 44f);

            _subtitleText = OurWorldUiKit.CreateText("Subtitle", card.transform, "", 17, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            RectTransform subRt = _subtitleText.rectTransform;
            subRt.anchorMin = new Vector2(0f, 1f); subRt.anchorMax = new Vector2(1f, 1f); subRt.pivot = new Vector2(0f, 1f);
            subRt.anchoredPosition = new Vector2(36f, -66f); subRt.sizeDelta = new Vector2(-140f, 28f);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton("BtnClose", card.transform, OurWorldUiKit.IconClose, 48f, 18f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, Close);
            RectTransform clrt = (RectTransform)closeBtn.transform;
            clrt.anchorMin = clrt.anchorMax = clrt.pivot = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-26f, -22f);

            // 3 Side-by-Side Flagship Pack Cards
            OurWorldIconId[] icons =
            {
                OurWorldIconId.WeaponAwp,
                OurWorldIconId.Speedboat,
                OurWorldIconId.PetDog
            };

            GameObject row = new GameObject("PackRow", typeof(RectTransform));
            row.transform.SetParent(card.transform, false);
            RectTransform rrt = (RectTransform)row.transform;
            rrt.anchorMin = new Vector2(0f, 0f); rrt.anchorMax = new Vector2(1f, 1f);
            rrt.offsetMin = new Vector2(32f, 224f); rrt.offsetMax = new Vector2(-32f, -106f);
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 22f; hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                OurWorldIapProductSpec spec = OurWorldIapCatalog.All[i];
                GameObject pCard = new GameObject($"PackCard_{i}", typeof(RectTransform), typeof(Image));
                pCard.transform.SetParent(row.transform, false);
                OurWorldUiKit.ApplyRounded(pCard.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.069f, 0.187f, 0.287f, 0.96f));
                OurWorldUiKit.AddHairlineBorder(pCard.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(spec.AccentColor.r, spec.AccentColor.g, spec.AccentColor.b, 0.60f));
                OurWorldUiKit.AddSoftTopGlow(pCard.transform, spec.AccentColor, 110f, 0.18f);

                Color cardBg = pCard.GetComponent<Image>().color; cardBg.a = 1f; pCard.GetComponent<Image>().color = cardBg;
                UiArt.Stage3D(pCard.transform, PackPhotos[i], icons[i], spec.AccentColor, cardBg, 196f);
                if (PackPhotos[i] != null) UiArt.IconAt(pCard.transform, icons[i], 104f, new Vector2(0f, 1f), new Vector2(14f, -100f));

                _cardTitleTexts[i] = OurWorldUiKit.CreateText("PackTitle", pCard.transform, "", 24, FontStyle.Bold, spec.AccentColor, TextAnchor.UpperCenter);
                RectTransform ptRt = _cardTitleTexts[i].rectTransform;
                ptRt.anchorMin = new Vector2(0f, 1f); ptRt.anchorMax = new Vector2(1f, 1f); ptRt.pivot = new Vector2(0.5f, 1f);
                ptRt.anchoredPosition = new Vector2(0f, -212f); ptRt.sizeDelta = new Vector2(-30f, 40f);

                _cardDescTexts[i] = OurWorldUiKit.CreateText("PackDesc", pCard.transform, "", 18, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.UpperCenter);
                RectTransform pdRt = _cardDescTexts[i].rectTransform;
                pdRt.anchorMin = new Vector2(0f, 0f); pdRt.anchorMax = new Vector2(1f, 1f);
                pdRt.offsetMin = new Vector2(22f, 168f); pdRt.offsetMax = new Vector2(-22f, -254f);
                _cardDescTexts[i].lineSpacing = 1.1f; _cardDescTexts[i].resizeTextForBestFit = true; _cardDescTexts[i].resizeTextMinSize = 13; _cardDescTexts[i].resizeTextMaxSize = 21;

                // Style / Equip Button (visible once owned)
                _styleBtns[i] = OurWorldUiKit.CreatePillButton($"BtnStyle_{i}", pCard.transform, "", 18,
                    OurWorldUiKit.SurfaceActive, OurWorldUiKit.AccentGold, OurWorldUiKit.AccentGold, out _styleBtnLabels[i],
                    () => HandleStyleCycle(idx));
                RectTransform stRt = (RectTransform)_styleBtns[i].transform;
                stRt.anchorMin = new Vector2(0f, 0f); stRt.anchorMax = new Vector2(1f, 0f); stRt.pivot = new Vector2(0.5f, 0f);
                stRt.anchoredPosition = new Vector2(0f, 92f); stRt.sizeDelta = new Vector2(-40f, 54f);

                // Primary Buy / Owned Button
                _buyBtns[i] = OurWorldUiKit.CreatePillButton($"BtnBuy_{i}", pCard.transform, "", 22,
                    spec.AccentColor, OurWorldUiKit.InkDark, Color.clear, out _buyBtnLabels[i],
                    () => HandleBuyClicked(idx));
                _buyBtnBgs[i] = _buyBtns[i].GetComponent<Image>();
                RectTransform bbRt = (RectTransform)_buyBtns[i].transform;
                bbRt.anchorMin = new Vector2(0f, 0f); bbRt.anchorMax = new Vector2(1f, 0f); bbRt.pivot = new Vector2(0.5f, 0f);
                bbRt.anchoredPosition = new Vector2(0f, 22f); bbRt.sizeDelta = new Vector2(-40f, 60f);
            }

            // Optional Developer Support / Tip Jar Strip (10 ₺ · 50 ₺ · 100 ₺ · 200 ₺ · 500 ₺)
            GameObject supCard = new GameObject("DeveloperSupportStrip", typeof(RectTransform), typeof(Image));
            supCard.transform.SetParent(card.transform, false);
            RectTransform supRt = (RectTransform)supCard.transform;
            supRt.anchorMin = new Vector2(0f, 0f); supRt.anchorMax = new Vector2(1f, 0f); supRt.pivot = new Vector2(0.5f, 0f);
            supRt.anchoredPosition = new Vector2(0f, 94f);
            supRt.sizeDelta = new Vector2(-64f, 114f);
            OurWorldUiKit.ApplyRounded(supCard.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.072f, 0.195f, 0.298f, 0.96f));
            OurWorldUiKit.AddHairlineBorder(supCard.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(0.96f, 0.42f, 0.56f, 0.48f));

            _supportTitleText = OurWorldUiKit.CreateText("SupportTitle", supCard.transform, "", 18, FontStyle.Bold, new Color(1.0f, 0.78f, 0.84f), TextAnchor.MiddleLeft);
            RectTransform stitleRt = _supportTitleText.rectTransform;
            stitleRt.anchorMin = new Vector2(0f, 1f); stitleRt.anchorMax = new Vector2(1f, 1f); stitleRt.pivot = new Vector2(0.5f, 1f);
            stitleRt.anchoredPosition = new Vector2(0f, -8f); stitleRt.sizeDelta = new Vector2(-32f, 30f);

            GameObject supRow = new GameObject("SupportBtnRow", typeof(RectTransform));
            supRow.transform.SetParent(supCard.transform, false);
            RectTransform srRt = (RectTransform)supRow.transform;
            srRt.anchorMin = new Vector2(0f, 0f); srRt.anchorMax = new Vector2(1f, 0f); srRt.pivot = new Vector2(0.5f, 0f);
            srRt.anchoredPosition = new Vector2(0f, 14f); srRt.sizeDelta = new Vector2(-32f, 54f);
            HorizontalLayoutGroup shlg = supRow.AddComponent<HorizontalLayoutGroup>();
            shlg.spacing = 14f; shlg.childControlWidth = true; shlg.childControlHeight = true;
            shlg.childForceExpandWidth = true; shlg.childForceExpandHeight = true;

            for (int s = 0; s < OurWorldIapCatalog.DeveloperSupportTiers.Length && s < _supportBtns.Length; s++)
            {
                int tierIdx = s;
                OurWorldIapProductSpec tSpec = OurWorldIapCatalog.DeveloperSupportTiers[s];
                _supportBtns[s] = OurWorldUiKit.CreatePillButton($"BtnSupportDev_{s}", supRow.transform, "", 19,
                    tSpec.AccentColor, OurWorldUiKit.InkDark, Color.clear, out _supportBtnLabels[s],
                    () => HandleSupportBuyClicked(tierIdx));
                _supportBtnBgs[s] = _supportBtns[s].GetComponent<Image>();
            }

            // Bottom Footer: Live Store Status + Mandatory iOS Restore Purchases Button
            _statusText = OurWorldUiKit.CreateText("Status", card.transform, "", 17, FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            RectTransform footRt = _statusText.rectTransform;
            footRt.anchorMin = new Vector2(0f, 0f); footRt.anchorMax = new Vector2(1f, 0f); footRt.pivot = new Vector2(0f, 0f);
            footRt.anchoredPosition = new Vector2(36f, 26f); footRt.sizeDelta = new Vector2(-380f, 52f);

            _restoreBtn = OurWorldUiKit.CreatePillButton("BtnRestorePurchases", card.transform, "", 18,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentSky, out _restoreBtnLabel, HandleRestoreClicked);
            RectTransform resRt = (RectTransform)_restoreBtn.transform;
            resRt.anchorMin = new Vector2(1f, 0f); resRt.anchorMax = new Vector2(1f, 0f); resRt.pivot = new Vector2(1f, 0f);
            resRt.anchoredPosition = new Vector2(-32f, 26f); resRt.sizeDelta = new Vector2(310f, 52f);

            _root.SetActive(false);
        }

        private void HandleBuyClicked(int idx)
        {
            if (idx < 0 || idx >= OurWorldIapCatalog.All.Length) return;
            string productId = OurWorldIapCatalog.All[idx].ProductId;
            if (OurWorldIapManager.IsOwned(productId))
            {
                HandleStyleCycle(idx);
                return;
            }
            EnsureIapManagerSubscribed();
            SetStatus(L("Mağaza ödeme penceresi açılıyor...", "Opening store checkout..."), OurWorldUiKit.AccentGold);
            OurWorldIapManager.Instance?.Buy(productId);
            RefreshView();
        }

        private void HandleSupportBuyClicked(int tierIdx)
        {
            if (tierIdx < 0 || tierIdx >= OurWorldIapCatalog.DeveloperSupportTiers.Length) return;
            string productId = OurWorldIapCatalog.DeveloperSupportTiers[tierIdx].ProductId;
            EnsureIapManagerSubscribed();
            SetStatus(L("Destek ödeme penceresi açılıyor...", "Opening support checkout..."), OurWorldUiKit.AccentGold);
            OurWorldIapManager.Instance?.Buy(productId);
            RefreshView();
        }

        private void HandleRestoreClicked()
        {
            EnsureIapManagerSubscribed();
            SetStatus(L("Satın alımlar kontrol ediliyor...", "Checking previous purchases..."), OurWorldUiKit.AccentSky);
            OurWorldIapManager.Instance?.RestorePurchases((ok, msg) =>
            {
                SetStatus(msg, ok ? OurWorldUiKit.AccentTeal : new Color(1.0f, 0.56f, 0.44f));
                RefreshView();
            });
            RefreshView();
        }

        private void HandleStyleCycle(int idx)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;

            if (idx == 0 && d.ownsIapTacticalWeaponSkins)
            {
                d.equippedTacticalWeaponSkin = (d.equippedTacticalWeaponSkin + 1) % TacticalWeaponCatalog.SkinNamesTr.Length;
                SaveManager.Instance.TrySave();
                OurWorldIapManager.ApplyAllCosmeticsLive();
                string nm = IsEn ? TacticalWeaponCatalog.SkinNamesEn[d.equippedTacticalWeaponSkin] : TacticalWeaponCatalog.SkinNamesTr[d.equippedTacticalWeaponSkin];
                SetStatus(L($"4v4 Silah Skini: {nm}", $"4v4 Weapon Skin: {nm}"), OurWorldUiKit.AccentGold);
            }
            else if (idx == 1 && d.ownsIapLuxuryGarageBoat)
            {
                d.equippedVipCarFinish = (d.equippedVipCarFinish + 1) % 4;
                d.equipVipYachtTrim = true;
                SaveManager.Instance.TrySave();
                OurWorldIapManager.ApplyAllCosmeticsLive();
                SetStatus(L($"VIP Araç Kaplaması: {GetVipCarFinishName(d.equippedVipCarFinish)}", $"VIP Car Finish: {GetVipCarFinishName(d.equippedVipCarFinish)}"), OurWorldUiKit.AccentTeal);
            }
            else if (idx == 2 && d.ownsIapVipPetAccessories)
            {
                // Cycle: Crown+Bowtie -> Crown Only -> Bowtie Only -> Off
                if (d.equipVipPetCrown && d.equipVipPetCollarBowtie) { d.equipVipPetCrown = true; d.equipVipPetCollarBowtie = false; }
                else if (d.equipVipPetCrown) { d.equipVipPetCrown = false; d.equipVipPetCollarBowtie = true; }
                else if (d.equipVipPetCollarBowtie) { d.equipVipPetCrown = false; d.equipVipPetCollarBowtie = false; }
                else { d.equipVipPetCrown = true; d.equipVipPetCollarBowtie = true; }
                SaveManager.Instance.TrySave();
                OurWorldIapManager.ApplyAllCosmeticsLive();
                SetStatus(L($"VIP Evcil Hayvan Stili: {GetVipPetStyleName(d)}", $"VIP Pet Style: {GetVipPetStyleName(d)}"), OurWorldUiKit.AccentTeal);
            }

            GameFeelAudio.PlayUiClick();
            RefreshView();
        }

        private static string GetVipCarFinishName(int finish)
        {
            return finish switch
            {
                1 => L("Altın Krom + Neon", "Gold Chrome + Neon"),
                2 => L("Gece Moru + Neon", "Midnight Pearl + Neon"),
                3 => L("Zümrüt Metalik + Neon", "Emerald Gloss + Neon"),
                _ => L("Standart Boya", "Standard Paint")
            };
        }

        private static string GetVipPetStyleName(SaveData d)
        {
            if (d.equipVipPetCrown && d.equipVipPetCollarBowtie) return L("Altın Taç + Papyon", "Gold Crown + Bowtie");
            if (d.equipVipPetCrown) return L("Sadece Altın Taç", "Gold Crown Only");
            if (d.equipVipPetCollarBowtie) return L("Sadece Altın Papyon", "Gold Bowtie Only");
            return L("Kapalı", "Off");
        }

        public void RefreshView()
        {
            if (_root == null) return;
            OurWorldIapManager iap = OurWorldIapManager.Instance;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool busy = iap != null && iap.IsBusy;
            bool storeReady = iap != null && iap.IsInitialized;

            _titleText.text = L("VIP Mağaza", "VIP Store");
            _subtitleText.text = L(
                "Bir kez al, hep senin",
                "Buy once, keep forever");
            _restoreBtnLabel.text = L("Satın Alımları Geri Yükle", "Restore Purchases");
            _restoreBtn.interactable = !busy;

            if (string.IsNullOrEmpty(_statusText.text))
            {
                _statusText.text = storeReady
                    ? L("App Store / Google Play bağlantısı hazır.", "Store connection ready.")
                    : L("Mağaza fiyatları yükleniyor...", "Loading store prices...");
            }

            for (int i = 0; i < 3; i++)
            {
                OurWorldIapProductSpec spec = OurWorldIapCatalog.All[i];
                bool owned = OurWorldIapManager.IsOwned(spec.ProductId);
                bool available = iap != null && iap.IsProductAvailable(spec.ProductId);
                string price = iap != null
                    ? iap.GetLocalizedPrice(spec.ProductId)
                    : (IsEn ? spec.FallbackPriceEn : spec.FallbackPriceTr);

                _cardTitleTexts[i].text = IsEn ? spec.TitleEn : spec.TitleTr;
                _cardDescTexts[i].text = IsEn ? ShortEn[i] : ShortTr[i];

                if (owned)
                {
                    _buyBtnLabels[i].text = L("SAHİPSİN ✓", "OWNED ✓");
                    _buyBtnBgs[i].color = OurWorldUiKit.AccentTeal;
                    _buyBtns[i].interactable = false;
                    _styleBtns[i].gameObject.SetActive(true);
                    if (i == 0 && d != null)
                    {
                        int sk = Mathf.Clamp(d.equippedTacticalWeaponSkin, 0, TacticalWeaponCatalog.SkinNamesTr.Length - 1);
                        string nm = IsEn ? TacticalWeaponCatalog.SkinNamesEn[sk] : TacticalWeaponCatalog.SkinNamesTr[sk];
                        _styleBtnLabels[i].text = L($"Skin: {nm} ▸", $"Skin: {nm} ▸");
                    }
                    else if (i == 1 && d != null)
                    {
                        _styleBtnLabels[i].text = L($"Araç: {GetVipCarFinishName(d.equippedVipCarFinish)} ▸", $"Car: {GetVipCarFinishName(d.equippedVipCarFinish)} ▸");
                    }
                    else if (i == 2 && d != null)
                    {
                        _styleBtnLabels[i].text = L($"Stil: {GetVipPetStyleName(d)} ▸", $"Style: {GetVipPetStyleName(d)} ▸");
                    }
                }
                else
                {
                    _styleBtns[i].gameObject.SetActive(false);
                    if (busy)
                    {
                        _buyBtnLabels[i].text = L("İŞLENİYOR...", "PROCESSING...");
                        _buyBtns[i].interactable = false;
                        _buyBtnBgs[i].color = OurWorldUiKit.SurfaceBg;
                    }
                    else if (storeReady && iap.IsProductsLoaded && !available)
                    {
                        _buyBtnLabels[i].text = L("YAKINDA", "UNAVAILABLE");
                        _buyBtns[i].interactable = false;
                        _buyBtnBgs[i].color = OurWorldUiKit.SurfaceBg;
                    }
                    else
                    {
                        _buyBtnLabels[i].text = L($"SATIN AL · {price}", $"BUY · {price}");
                        _buyBtns[i].interactable = true;
                        _buyBtnBgs[i].color = spec.AccentColor;
                    }
                }
            }

            // Refresh Developer Support Tip Jar Strip (10 / 50 / 100 / 200 / 500 TL)
            if (_supportTitleText != null)
            {
                int supCount = d != null ? d.devSupportCount : 0;
                _supportTitleText.text = supCount > 0
                    ? L($"❤ Geliştiriciye Destek Ol (Gönüllü Bağış) · Desteklerin: {supCount} ❤",
                        $"❤ Support the Developer (Optional Tip Jar) · Your Tips: {supCount} ❤")
                    : L("❤ Geliştiriciye Destek Ol — İstersen yeni güncellemeler için gönüllü bağış yapabilirsin:",
                        "❤ Support the Developer — Optional tip jar to help fund new updates:");
            }
            for (int s = 0; s < OurWorldIapCatalog.DeveloperSupportTiers.Length && s < _supportBtns.Length; s++)
            {
                OurWorldIapProductSpec tSpec = OurWorldIapCatalog.DeveloperSupportTiers[s];
                bool avail = iap != null && iap.IsProductAvailable(tSpec.ProductId);
                string price = iap != null
                    ? iap.GetLocalizedPrice(tSpec.ProductId)
                    : (IsEn ? tSpec.FallbackPriceEn : tSpec.FallbackPriceTr);
                if (busy)
                {
                    _supportBtnLabels[s].text = "...";
                    _supportBtns[s].interactable = false;
                    _supportBtnBgs[s].color = OurWorldUiKit.SurfaceBg;
                }
                else if (storeReady && iap.IsProductsLoaded && !avail)
                {
                    _supportBtnLabels[s].text = $"{price}";
                    _supportBtns[s].interactable = false;
                    _supportBtnBgs[s].color = OurWorldUiKit.SurfaceBg;
                }
                else
                {
                    _supportBtnLabels[s].text = $"❤ {price}";
                    _supportBtns[s].interactable = true;
                    _supportBtnBgs[s].color = tSpec.AccentColor;
                }
            }
        }
    }
}
