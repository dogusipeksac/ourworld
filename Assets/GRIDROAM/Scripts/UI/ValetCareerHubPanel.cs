using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// VIP Valet Career, Upgrades &amp; Cosmetic Flair Hub (Kuzey Plaza AVM Valet):
    /// - Shows Valet Mastery Level (Lv.1–10), Delivered Cars, 5-Star Perfect Parks, Total Valet Earnings &amp; 1-tap GPS to Valet Kiosk
    /// - 3 In-Game Money Upgrades: Digital Park Sensor (380 ₺), VIP Valet Radio (650 ₺), Red Carpet Welcome (1,200 ₺)
    /// - 1 Purely Cosmetic Micro-IAP: VIP Gold Valet Tuxedo &amp; Keychain (₺9,99 — zero pay-to-win!)
    /// </summary>
    public sealed class ValetCareerHubPanel : MonoBehaviour
    {
        public static ValetCareerHubPanel Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;

        private Text _titleText;
        private Text _subText;
        private Text _moneyText;
        private Text _statsCardText;
        private Text _sensorBtnTxt;
        private Text _radioBtnTxt;
        private Text _carpetBtnTxt;
        private Text _iapTuxedoTxt;
        private Text _footerText;

        private static readonly Color CardBg       = new Color(0.085f, 0.223f, 0.336f, 0.96f);
        private static readonly Color AccentPurple = new Color(0.58f,  0.42f,  0.96f,  1f);
        private static readonly Color AccentGold   = new Color(0.98f,  0.78f,  0.28f,  1f);
        private static readonly Color TextLight    = new Color(0.96f,  0.98f,  1f,     1f);

        private static bool IsEn => LocalizationService.IsEnglish;

        public static ValetCareerHubPanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_ValetCareerHub");
            return go.AddComponent<ValetCareerHubPanel>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        private void OnDisable()
        {
            if (IsOpen && PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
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
            if (_footerText != null) _footerText.text = string.Empty;
            PlayerModeController.Instance?.SetModalLock(this, true);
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

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);
            OurWorldUiKit.EnsureInitialized();

            _canvasObj = new GameObject("Canvas_ValetCareerHub");
            _canvasObj.layer = LayerMask.NameToLayer("UI");
            _canvasObj.transform.SetParent(transform, false);
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 196;
            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("ValetCareerRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero; rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject card = CreateRect("Card", _panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1380f, 820f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.62f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentPurple, heightPx: 140f, alpha: 0.16f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentPurple.r, AccentPurple.g, AccentPurple.b, 0.40f));

            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -14f), new Vector2(880f, 38f), 28, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _subText = CreateText("Sub", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -52f), new Vector2(960f, 26f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject walletPill = CreateRect("WalletPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-108f, -44f), new Vector2(190f, 44f), new Color(0.14f, 0.12f, 0.28f, 0.96f), OurWorldUiKit.PillSprite);
            _moneyText = CreateText("Money", walletPill.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 22, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            Button closeBtn = CreateButton("CloseBtn", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-42f, -44f), new Vector2(54f, 44f), new Color(0.55f, 0.18f, 0.20f, 0.95f),
                "✕", 22, TextLight, out _);
            closeBtn.onClick.AddListener(Close);

            // Live Valet Stats + GPS Hero Banner
            GameObject statsBanner = CreateRect("StatsBanner", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -104f), new Vector2(1312f, 140f), CardBg, OurWorldUiKit.CardSprite, pivotTopLeft: true);

            _statsCardText = CreateText("StatsTxt", statsBanner.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(900f, 110f), 19, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _statsCardText.rectTransform.pivot = new Vector2(0f, 0.5f);

            Button gpsBtn = CreateButton("GpsValetBtn", statsBanner.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-180f, 0f), new Vector2(300f, 62f), AccentPurple,
                "📍 Vale Kulübesine Git", 19, TextLight, out _);
            gpsBtn.onClick.AddListener(() =>
            {
                PhonePanelController.Instance?.SetCustomWaypoint(ValetParkingJob.StandPosition);
                Close();
            });

            // 3 In-Game Money Valet Equipment Upgrades
            float cardW = 424f; float cardH = 195f;
            Button b1 = CreateButton("UpgSensor", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -270f), new Vector2(cardW, cardH), new Color(0.122f, 0.306f, 0.451f, 0.96f),
                string.Empty, 18, TextLight, out _sensorBtnTxt, pivotTopLeft: true);
            b1.onClick.AddListener(() => TryBuyUpgrade(0));

            Button b2 = CreateButton("UpgRadio", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f + cardW + 20f, -270f), new Vector2(cardW, cardH), new Color(0.122f, 0.306f, 0.451f, 0.96f),
                string.Empty, 18, TextLight, out _radioBtnTxt, pivotTopLeft: true);
            b2.onClick.AddListener(() => TryBuyUpgrade(1));

            Button b3 = CreateButton("UpgCarpet", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f + (cardW + 20f) * 2f, -270f), new Vector2(cardW, cardH), new Color(0.32f, 0.14f, 0.22f, 0.96f),
                string.Empty, 18, TextLight, out _carpetBtnTxt, pivotTopLeft: true);
            b3.onClick.AddListener(() => TryBuyUpgrade(2));

            // Purely Cosmetic Real-Money Micro-IAP (₺9,99 VIP Gold Valet Tuxedo)
            Button iapBtn = CreateButton("IapValetTuxedo", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -496f), new Vector2(1312f, 130f), new Color(0.42f, 0.30f, 0.08f, 0.96f),
                string.Empty, 20, AccentGold, out _iapTuxedoTxt, pivotTopLeft: true);
            iapBtn.onClick.AddListener(() => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.ValetVipTuxedoId));

            _footerText = CreateText("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 16f), new Vector2(-68f, 36f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            _footerText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footerText.rectTransform.anchoredPosition = new Vector2(0f, 16f);

            _panelRoot.SetActive(false);
        }

        private void TryBuyUpgrade(int which)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            if (which == 0)
            {
                if (d.hasValetParkSensor) { ShowFooter("Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(380)) { ShowFooter("380 ₺ gerekiyor!"); return; }
                d.hasValetParkSensor = true;
                ShowFooter("📱 Dijital Park Sensörü kuruldu! Kusursuz park hassasiyeti +%18 arttı!");
            }
            else if (which == 1)
            {
                if (d.hasValetVipRadio) { ShowFooter("Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(650)) { ShowFooter("650 ₺ gerekiyor!"); return; }
                d.hasValetVipRadio = true;
                ShowFooter("🦺 VIP Vale Telsizi kuruldu! Lüks araç müşterileri daha sık gelecek!");
            }
            else
            {
                if (d.hasValetRedCarpet) { ShowFooter("Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(1200)) { ShowFooter("1.200 ₺ gerekiyor!"); return; }
                d.hasValetRedCarpet = true;
                ShowFooter("☂️ Kırmızı Halı VIP Karşılama kuruldu! Tüm vale bahşişleri +%25 arttı!");
            }
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            RefreshAll();
        }

        private void RefreshAll()
        {
            if (_panelRoot == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int money = d != null ? d.money : 0;
            ValetParkingJob.GetValetCareerLevel(out int lv, out int cxp, out int nxp);

            _titleText.text = en ? "🅿️ Kuzey Plaza VIP Valet Career & Upgrades" : "🅿️ Kuzey Plaza VIP Vale Kariyeri & Ekipmanlar";
            _subText.text = en
                ? $"Valet Mastery Lv.{lv} ({cxp}/{nxp} XP) · Tip Bonus: +{(lv - 1) * 6}% · Shift: {(ValetParkingJob.Instance != null && ValetParkingJob.Instance.IsShiftActive ? "ACTIVE" : "Ready")}"
                : $"Vale Ustalık Sv.{lv} ({cxp}/{nxp} XP) · Bahşiş Primi: +%{(lv - 1) * 6} · Vardiya: {(ValetParkingJob.Instance != null && ValetParkingJob.Instance.IsShiftActive ? "AKTİF" : "Hazır")}";
            _moneyText.text = $"{money} ₺";

            _statsCardText.text = en
                ? $"🚗 Rating ★{(d != null ? d.transportValetRating : 4f):0.0} · Cars Delivered: {(d != null ? d.valetTotalDelivered : 0)}   ·   ⭐ 5-Star Perfect Parks: {(d != null ? d.valetPerfectParks : 0)}\n💰 Total Valet Earnings: {(d != null ? d.valetTotalEarnings : 0)} ₺\nPark customer cars cleanly at Kuzey Plaza AVM without scratches for huge VIP tips!"
                : $"🚗 Puan ★{(d != null ? d.transportValetRating : 4f):0.0} · Teslim Edilen Araç: {(d != null ? d.valetTotalDelivered : 0)}   ·   ⭐ 5 Yıldızlı Kusursuz Park: {(d != null ? d.valetPerfectParks : 0)}\n💰 Toplam Vale Kazancı: {(d != null ? d.valetTotalEarnings : 0)} ₺\nKuzey Plaza AVM girişinden müşteri araçlarını çiziksiz ve nizami park ederek yüksek VIP bahşişleri topla!";

            bool s0 = d != null && d.hasValetParkSensor;
            bool s1 = d != null && d.hasValetVipRadio;
            bool s2 = d != null && d.hasValetRedCarpet;

            _sensorBtnTxt.text = s0
                ? "📱 Dijital Park Sensörü\n✓ KURULU (+%18 Park Hassasiyeti)"
                : "📱 Dijital Park Sensörü (380 ₺)\nNizami park puanını artırır, 5 yıldızlı teslimatları kolaylaştırır!";
            _radioBtnTxt.text = s1
                ? "🦺 VIP Vale Telsizi\n✓ KURULU (VIP Müşteri Ağı Aktif)"
                : "🦺 VIP Vale Telsizi (650 ₺)\nLüks ve yüksek ücretli VIP müşteri araçlarını AVM'ye yönlendirir!";
            _carpetBtnTxt.text = s2
                ? "☂️ Kırmızı Halı VIP Karşılama\n✓ KURULU (+%25 Kalıcı Bahşiş)"
                : "☂️ Kırmızı Halı VIP Karşılama (1.200 ₺)\nTeslim ettiğin her araçtan +%25 daha fazla VIP bahşiş kazan!";

            var iap = OurWorldIapManager.Instance;
            string pTux = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.ValetVipTuxedoId) : "₺9,99";
            bool ownsTux = OurWorldIapManager.IsOwned(OurWorldIapCatalog.ValetVipTuxedoId);
            _iapTuxedoTxt.text = ownsTux
                ? (en ? "👑 VIP Gold Valet Tuxedo & Keychain (Cosmetic)\n✓ OWNED & SHINING AT KUZEY PLAZA" : "👑 VIP Altın Vale Smokin & Altın Anahtarlık (Kozmetik)\n✓ SAHİPSİN & KUZEY PLAZA'DA PARLIYOR")
                : (en ? $"👑 VIP Gold Valet Tuxedo & Keychain (Purely Cosmetic · Zero Stat Boost!) · {pTux}\nLook like a 5-star hotel head valet while parking luxury supercars!"
                      : $"👑 VIP Altın Vale Smokin & Altın Anahtarlık (Sadece Görünüş · Ek Güç Vermez!) · {pTux}\n5 yıldızlı VIP baş vale görünümüyle Kuzey Plaza otoparkında fark yarat!");
        }

        private void ShowFooter(string msg)
        {
            if (_footerText != null) _footerText.text = msg;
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
            GameObject go = CreateRect(name, parent, aMin, aMax, pos, size, bgColor, OurWorldUiKit.PillSprite, pivotTopLeft);
            Image bg = go.GetComponent<Image>();
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            labelText = CreateText("Label", go.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-14f, -8f),
                fontSize, FontStyle.Bold, textColor, TextAnchor.MiddleCenter);
            labelText.text = label;
            return btn;
        }
    }
}
