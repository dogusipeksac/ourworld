using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Realistic Sultanbeyli Bank &amp; ATM Overlay:
    /// - Savings Account (Deposit / Withdraw, +3% daily interest at 08:00, safe from fines)
    /// - Esnaf Micro-Loans &amp; Credit Score (300–900 Findeks)
    /// - Overdue Rent / Utility Bill Payment
    /// - Quick Neighborhood Services (Stipend, Car Repair+Fuel Voucher, Street Cat Donation)
    /// </summary>
    public sealed class BankAtmPanelController : MonoBehaviour
    {
        public static BankAtmPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;

        private Text _titleText;
        private Text _summaryBanner;
        private Text _savingsHeader;
        private Text _loanHeader;
        private Text _servicesHeader;
        private Text _footerText;

        private Text _dep250Lbl;
        private Text _dep1000Lbl;
        private Text _depAllLbl;
        private Text _wdr250Lbl;
        private Text _wdr1000Lbl;
        private Text _wdrAllLbl;
        private Text _loanTakeSmallLbl;
        private Text _loanTakeMaxLbl;
        private Text _loanPayLbl;
        private Text _billPayLbl;
        private Text _stipendLbl;
        private Text _carVoucherLbl;
        private Text _catFoodLbl;

        private string _bankName = "Sultanbeyli Mahalle ATM";
        private AtmTerminalInteractable _activeAtm;
        private PlayerModeController _activeMode;

        private static readonly Color CardBg = new Color(0.102f, 0.148f, 0.228f, 0.95f);
        private static readonly Color AccentTeal = new Color(0.14f, 0.74f, 0.66f, 1f);
        private static readonly Color AccentGold = new Color(0.98f, 0.78f, 0.28f, 1f);
        private static readonly Color AccentBlue = new Color(0.20f, 0.50f, 0.88f, 1f);
        private static readonly Color TextLight = new Color(0.96f, 0.98f, 1f, 1f);

        private static bool IsEn => LocalizationService.IsEnglish;

        public static BankAtmPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_BankAtmPanelController");
            return go.AddComponent<BankAtmPanelController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        private void OnEnable() => BankEconomyService.OnBankDataChanged += RefreshAll;

        private void OnDisable()
        {
            BankEconomyService.OnBankDataChanged -= RefreshAll;
            if (IsOpen && PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open(string bankName, AtmTerminalInteractable atm, PlayerModeController mode)
        {
            if (_panelRoot == null) BuildUi();
            _bankName = string.IsNullOrEmpty(bankName) ? "Sultanbeyli Mahalle ATM" : bankName;
            _activeAtm = atm;
            _activeMode = mode ?? PlayerModeController.Instance;
            IsOpen = true;
            _panelRoot.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            SetFooter(IsEn
                ? "Bank savings earn +3% every morning at 08:00 and stay safe from fines."
                : "Bankadaki paran her sabah 08:00'de +%3 faiz kazanır ve cezalardan korunur.");
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void SetFooter(string msg)
        {
            if (_footerText != null) _footerText.text = msg ?? string.Empty;
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);

            _canvasObj = new GameObject("Canvas_OurWorld_BankAtmPanel");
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

            OurWorldUiKit.EnsureInitialized();
            _panelRoot = new GameObject("BankAtmModalRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject card = CreateRect("Card", _panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1220f, 780f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            ((RectTransform)card.transform).pivot = new Vector2(0.5f, 0.5f);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.60f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentBlue, heightPx: 140f, alpha: 0.16f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentBlue.r, AccentBlue.g, AccentBlue.b, 0.40f));

            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -18f), new Vector2(960f, 44f), 28, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);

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
            closeRt.anchoredPosition = new Vector2(-32f, -20f);

            // Live Account Summary Banner
            GameObject banner = CreateRect("SummaryBanner", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -76f), new Vector2(1148f, 92f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(banner.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.35f));
            _summaryBanner = CreateText("SummaryTxt", banner.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 20, FontStyle.Bold, TextLight, TextAnchor.MiddleCenter);
            _summaryBanner.supportRichText = true;
            _summaryBanner.lineSpacing = 1.25f;

            // --- LEFT COLUMN: SAVINGS ACCOUNT (DEPOSIT / WITHDRAW) ---
            _savingsHeader = CreateText("SavingsHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -186f), new Vector2(560f, 32f), 20, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);

            CreateButton("BtnDep250", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -226f), new Vector2(178f, 94f), AccentTeal, "", 18, out _dep250Lbl)
                .onClick.AddListener(() => { BankEconomyService.TryDeposit(250, out string m); SetFooter(m); });

            CreateButton("BtnDep1000", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(226f, -226f), new Vector2(178f, 94f), AccentTeal, "", 18, out _dep1000Lbl)
                .onClick.AddListener(() => { BankEconomyService.TryDeposit(1000, out string m); SetFooter(m); });

            CreateButton("BtnDepAll", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(416f, -226f), new Vector2(178f, 94f), new Color(0.10f, 0.54f, 0.48f, 1f), "", 18, out _depAllLbl)
                .onClick.AddListener(() => { BankEconomyService.TryDeposit(int.MaxValue, out string m); SetFooter(m); });

            CreateButton("BtnWdr250", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -334f), new Vector2(178f, 94f), AccentBlue, "", 18, out _wdr250Lbl)
                .onClick.AddListener(() => { BankEconomyService.TryWithdraw(250, out string m); SetFooter(m); });

            CreateButton("BtnWdr1000", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(226f, -334f), new Vector2(178f, 94f), AccentBlue, "", 18, out _wdr1000Lbl)
                .onClick.AddListener(() => { BankEconomyService.TryWithdraw(1000, out string m); SetFooter(m); });

            CreateButton("BtnWdrAll", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(416f, -334f), new Vector2(178f, 94f), CardBg, "", 18, out _wdrAllLbl)
                .onClick.AddListener(() => { BankEconomyService.TryWithdraw(int.MaxValue, out string m); SetFooter(m); });

            // --- RIGHT COLUMN: ESNAF LOANS & BILLS ---
            _loanHeader = CreateText("LoanHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(624f, -186f), new Vector2(560f, 32f), 20, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            CreateButton("BtnLoanSmall", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(624f, -226f), new Vector2(274f, 94f), new Color(0.68f, 0.48f, 0.12f, 1f), "", 17, out _loanTakeSmallLbl)
                .onClick.AddListener(() => { BankEconomyService.TryTakeLoan(1000, out string m); SetFooter(m); });

            CreateButton("BtnLoanMax", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(910f, -226f), new Vector2(274f, 94f), new Color(0.76f, 0.54f, 0.14f, 1f), "", 17, out _loanTakeMaxLbl)
                .onClick.AddListener(() => { BankEconomyService.TryTakeLoan(BankEconomyService.MaxLoanLimit(), out string m); SetFooter(m); });

            CreateButton("BtnRepayLoan", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(624f, -334f), new Vector2(274f, 94f), CardBg, "", 17, out _loanPayLbl)
                .onClick.AddListener(() => { BankEconomyService.TryRepayLoan(500, out string m); SetFooter(m); });

            CreateButton("BtnPayBills", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(910f, -334f), new Vector2(274f, 94f), CardBg, "", 17, out _billPayLbl)
                .onClick.AddListener(() => { BankEconomyService.TryPayLivingDebt(out string m); SetFooter(m); });

            // --- BOTTOM STRIP: QUICK NEIGHBORHOOD ATM SERVICES ---
            _servicesHeader = CreateText("ServicesHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -456f), new Vector2(1148f, 32f), 20, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);

            CreateButton("BtnAtmStipend", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -496f), new Vector2(372f, 132f), new Color(0.12f, 0.42f, 0.34f, 1f), "", 18, out _stipendLbl)
                .onClick.AddListener(() =>
                {
                    if (_activeAtm != null)
                    {
                        _activeAtm.ClaimStipendFromUi(_activeMode, out string msg);
                        SetFooter(msg);
                        RefreshAll();
                    }
                });

            CreateButton("BtnAtmCarVoucher", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(424f, -496f), new Vector2(372f, 132f), CardBg, "", 18, out _carVoucherLbl)
                .onClick.AddListener(() =>
                {
                    if (_activeAtm != null)
                    {
                        _activeAtm.ExecuteServiceFromUi(_activeMode, serviceIdx: 1, out string msg);
                        SetFooter(msg);
                        RefreshAll();
                    }
                });

            CreateButton("BtnAtmCatFood", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(812f, -496f), new Vector2(372f, 132f), CardBg, "", 18, out _catFoodLbl)
                .onClick.AddListener(() =>
                {
                    if (_activeAtm != null)
                    {
                        _activeAtm.ExecuteServiceFromUi(_activeMode, serviceIdx: 0, out string msg);
                        SetFooter(msg);
                        RefreshAll();
                    }
                });

            _footerText = CreateText("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 22f), new Vector2(-72f, 44f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            _footerText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footerText.rectTransform.anchoredPosition = new Vector2(0f, 22f);

            _panelRoot.SetActive(false);
        }

        private void RefreshAll()
        {
            if (_panelRoot == null || !_panelRoot.activeSelf) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int wallet = d != null ? d.money : 0;
            int bank = BankEconomyService.BankBalance;
            int loan = BankEconomyService.LoanDebt;
            int bills = d != null ? d.livingCostDebt : 0;
            int score = BankEconomyService.CreditScore;
            int limit = BankEconomyService.MaxLoanLimit();

            _titleText.text = $"{_bankName.ToUpperInvariant()}";
            _summaryBanner.text = en
                ? $"Wallet: <color=#FAC747>{wallet} ₺</color>   •   Bank Savings: <color=#4CE8B8>{bank} ₺</color> (+3%/day)\n" +
                  $"Credit Score: <color=#66C2FF>{score} ({BankEconomyService.CreditTierLabel(true)})</color>   •   Loan Debt: {loan} ₺   •   Bills Due: {bills} ₺"
                : $"Cüzdan: <color=#FAC747>{wallet} ₺</color>   •   Vadeli Banka: <color=#4CE8B8>{bank} ₺</color> (günlük +%3)\n" +
                  $"Kredi Notu: <color=#66C2FF>{score} ({BankEconomyService.CreditTierLabel(false)})</color>   •   Kredi Borcu: {loan} ₺   •   Fatura Borcu: {bills} ₺";

            _savingsHeader.text = en ? "1. SAVINGS ACCOUNT (+3% DAILY INTEREST)" : "1. VADELİ BANKA HESABI (GÜNLÜK +%3 FAİZ)";
            _loanHeader.text = en ? $"2. ESNAF MICRO-LOANS (MAX {limit} ₺)" : $"2. ESNAF KREDİSİ & FATURALAR (LİMİT {limit} ₺)";
            _servicesHeader.text = en ? "3. QUICK NEIGHBORHOOD SERVICES" : "3. HIZLI MAHALLE HİZMETLERİ";

            _dep250Lbl.text = en ? "+250 ₺\nDeposit" : "+250 ₺\nYatır";
            _dep1000Lbl.text = en ? "+1,000 ₺\nDeposit" : "+1.000 ₺\nYatır";
            _depAllLbl.text = en ? "DEPOSIT\nALL" : "TÜMÜNÜ\nYATIR";
            _wdr250Lbl.text = en ? "250 ₺\nWithdraw" : "250 ₺\nÇek";
            _wdr1000Lbl.text = en ? "1,000 ₺\nWithdraw" : "1.000 ₺\nÇek";
            _wdrAllLbl.text = en ? "WITHDRAW\nALL" : "TÜMÜNÜ\nÇEK";
            _carVoucherLbl.text = en ? "CAR REPAIR + FUEL VOUCHER\n45 ₺ · 100% Repair & Tank" : "ARAÇ TAMİR + YAKIT ÇEKİ\n45 ₺ · %100 Bakım & Depo";
            _catFoodLbl.text = en ? "FEED STREET CATS\n25 ₺ · +35 Energy & Rep" : "SOKAK KEDİLERİNE MAMA\n25 ₺ · +35 Enerji & Saygınlık";

            _loanTakeSmallLbl.text = en ? "TAKE LOAN\n1.000 ₺ (+12%)" : "KREDİ ÇEK\n1.000 ₺ (%12 faiz)";
            _loanTakeMaxLbl.text = en ? $"MAX LOAN\n{limit} ₺ (+12%)" : $"ÜST LİMİT KREDİ\n{limit} ₺ (%12 faiz)";
            _loanPayLbl.text = loan > 0
                ? (en ? $"PAY LOAN\n500 ₺ ({loan} left)" : $"KREDİ ÖDE\n500 ₺ ({loan} ₺ borç)")
                : (en ? "NO LOAN DEBT\n✓ Clear" : "KREDİ BORCU YOK\n✓ Temiz");
            _billPayLbl.text = bills > 0
                ? (en ? $"PAY BILLS\n{bills} ₺ (+Score)" : $"FATURA ÖDE\n{bills} ₺ (+Not)")
                : (en ? "BILLS PAID\n✓ Clear" : "FATURA BORCU YOK\n✓ Temiz");

            int remain = _activeAtm != null ? _activeAtm.GetStipendRemainingSeconds() : 0;
            _stipendLbl.text = remain <= 0
                ? (en ? "NEIGHBORHOOD STIPEND\n+75 ₺ READY!" : "GÜNLÜK MAHALLE GELİRİ\n+75 ₺ HAZIR!")
                : (en ? $"STIPEND COOLDOWN\n{remain}s remaining" : $"MAHALLE GELİRİ\n{remain} sn kaldı");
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
            txt.lineSpacing = 1.15f;
            txt.text = labelText;
            txt.raycastTarget = false;
            outText = txt;
            return btn;
        }
    }
}
