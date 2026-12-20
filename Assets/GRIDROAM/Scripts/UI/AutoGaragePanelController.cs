using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Detailed No:73 Auto Repair, Visual Car Modification &amp; Live Dyno Tuning Simulation:
    /// - Tab 0 (Customer Repair): Interactive 3-step touch mini-game controlling the real 3D hydraulic car lift.
    /// - Tab 1 (Visual Mod): 8 paints + 4 finishes (Gloss/Matte/Metallic/Chrome), 4 alloy rims, 6 underglow neons,
    ///   4 window tints, 3 coilover stance heights, custom Istanbul 34 plates, headlights, GT Spoiler, Carbon Aero Kit,
    ///   Dual Sport Exhaust &amp; Roof Rack — all applied live in 3D on the player's car.
    /// - Tab 2 (Performance &amp; Dyno): 5 multi-stage mechanical subsystems (Engine/ECU, Turbo, Brakes, Suspension, NOS
    ///   from Stock → Stage 3) + live Dyno Spec Sheet (HP, Top Speed, 0-100, Handling, Class C→S+) &amp; Live Dyno Rev Test!
    /// </summary>
    public sealed class AutoGaragePanelController : MonoBehaviour
    {
        public static AutoGaragePanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;
        private int _activeTab;

        private Text _titleText;
        private Text _moneyText;
        private Text _footerText;
        private readonly Image[] _tabBgs = new Image[4];
        private readonly Text[] _tabLabels = new Text[4];
        private readonly GameObject[] _tabRoots = new GameObject[4];

        // Tab 0: Repair Widgets
        private Text _customerHeaderText;
        private Text _complaintText;
        private Text _stepProgressText;
        private Image _progressFillImg;
        private Button _repairActionBtn;
        private Text _repairActionLabel;

        // Live 3D Hands-On Repair HUD (transparent world view + tactile timing gauge)
        private GameObject _liveRepairRoot;
        private Text _liveStepTitleText;
        private Text _liveStepSubText;
        private Text _liveFeedbackText;
        private Text _liveActionBtnText;
        private RectTransform _liveGaugeTrack;
        private RectTransform _liveNeedleRt;
        private Image _liveNeedleImg;
        private bool _liveRepairMode;
        private float _needlePhase;
        private float _needlePos01;
        private float _liveAutoCloseAt = -1f;
        private const float SweetMin = 0.50f;
        private const float SweetMax = 0.82f;

        // Tab 1: Visual Mod Widgets
        // Tab 1: Visual Mod Widgets
        private Text _lblPaintHeader;
        private Text _lblFinishHeader;
        private Text _lblRimsHeader;
        private Text _lblNeonHeader;
        private Text _lblStanceHeader;
        private Text _lblBodyKitHeader;
        private readonly Image[] _paintBtns = new Image[8];
        private readonly Text[] _paintLabels = new Text[8];
        private readonly Image[] _finishBtns = new Image[4];
        private readonly Text[] _finishLabels = new Text[4];
        private readonly Image[] _rimBtns = new Image[4];
        private readonly Text[] _rimLabels = new Text[4];
        private readonly Image[] _neonBtns = new Image[6];
        private readonly Text[] _neonLabels = new Text[6];
        private Text _tintBtnText;
        private Text _stanceBtnText;
        private Text _plateBtnText;
        private Text _headlightBtnText;
        private Text _spoilerBtnText;
        private Text _aeroBtnText;
        private Text _exhaustBtnText;
        private Text _roofRackBtnText;

        // Tab 2: Performance & Dyno Widgets
        private Text _dynoSummaryText;
        private Text _dynoClassBadgeText;
        private readonly Text[] _stageCardLabels = new Text[5];
        private readonly Image[] _stageCardBgs = new Image[5];
        private Text _dynoTestBtnText;

        private static readonly Color CardBg = new Color(0.105f, 0.145f, 0.222f, 0.96f);
        private static readonly Color CardActive = new Color(0.095f, 0.36f, 0.34f, 0.98f);
        private static readonly Color AccentAmber = new Color(0.96f, 0.68f, 0.18f, 1f);
        private static readonly Color AccentTeal = new Color(0.14f, 0.74f, 0.66f, 1f);
        private static readonly Color AccentRed = new Color(0.88f, 0.26f, 0.22f, 1f);
        private static readonly Color TextLight = new Color(0.96f, 0.98f, 1f, 1f);

        private static readonly string[] PaintNamesTr = { "Turkuaz", "Ateş", "Siyah", "İnci", "Çamtepe", "Altın", "Mor", "Boğaz" };
        private static readonly string[] PaintNamesEn = { "Teal", "Red", "Black", "Pearl", "Green", "Gold", "Violet", "Blue" };
        private static readonly string[] FinishNamesTr = { "Parlak", "Mat", "Metalik", "Krom" };
        private static readonly string[] FinishNamesEn = { "Gloss", "Matte", "Metallic", "Chrome" };
        private static readonly string[] RimNamesTr = { "Gümüş", "Siyah", "Altın", "Turkuaz" };
        private static readonly string[] RimNamesEn = { "Silver", "Black", "Gold", "Teal" };
        private static readonly string[] NeonNamesTr = { "Kapalı", "Turkuaz", "Kırmızı", "Mavi", "Mor", "Altın" };
        private static readonly string[] NeonNamesEn = { "Off", "Cyan", "Red", "Blue", "Purple", "Gold" };

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        public static AutoGaragePanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_AutoGaragePanel");
            return go.AddComponent<AutoGaragePanelController>();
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

        public void Open(int initialTab = 0)
        {
            if (_panelRoot == null) BuildUi();
            _activeTab = Mathf.Clamp(initialTab, 0, 3);
            IsOpen = true;
            if (_footerText != null) _footerText.text = string.Empty;
            PlayerModeController.Instance?.SetModalLock(this, true);

            // When interacting directly with the Repair Lift and a customer car is waiting,
            // jump straight into Live 3D Hands-On Repair Mode instead of a dark text box!
            if (_activeTab == 0 && AutoGarageWorkshopManager.Instance != null && AutoGarageWorkshopManager.Instance.HasActiveCustomer)
            {
                EnterLiveRepairMode();
                GameFeelAudio.PlayUiClick();
                return;
            }

            ExitLiveRepairMode(keepOpen: true);
            _panelRoot.SetActive(true);
            SelectTab(_activeTab);
            GameFeelAudio.PlayUiClick();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ExitLiveRepairMode(keepOpen: false);
            if (_panelRoot != null) _panelRoot.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void EnterLiveRepairMode()
        {
            _liveRepairMode = true;
            _liveAutoCloseAt = -1f;
            _needlePhase = 0f;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            if (_liveRepairRoot != null) _liveRepairRoot.SetActive(true);
            AutoGarageWorkshopManager.Instance?.SetHandsOnMode(true);
            RefreshLiveRepairHud();
        }

        private void ExitLiveRepairMode(bool keepOpen)
        {
            _liveRepairMode = false;
            _liveAutoCloseAt = -1f;
            if (_liveRepairRoot != null) _liveRepairRoot.SetActive(false);
            AutoGarageWorkshopManager.Instance?.SetHandsOnMode(false);
            if (keepOpen && _panelRoot != null) _panelRoot.SetActive(true);
        }

        private void Update()
        {
            if (!_liveRepairMode) return;

            if (_liveAutoCloseAt > 0f)
            {
                if (Time.unscaledTime >= _liveAutoCloseAt)
                {
                    Close();
                }
                return;
            }

            float speed = 1.65f;
            AutoGarageWorkshopManager mgr = AutoGarageWorkshopManager.Instance;
            if (mgr != null) speed += mgr.CurrentStepIndex * 0.28f;
            _needlePhase += Time.unscaledDeltaTime * speed;
            _needlePos01 = Mathf.PingPong(_needlePhase, 1f);

            if (_liveGaugeTrack != null && _liveNeedleRt != null)
            {
                float w = _liveGaugeTrack.rect.width > 10f ? _liveGaugeTrack.rect.width : 640f;
                _liveNeedleRt.anchoredPosition = new Vector2((_needlePos01 - 0.5f) * w, 0f);
                if (_liveNeedleImg != null)
                {
                    bool inGreen = _needlePos01 >= SweetMin && _needlePos01 <= SweetMax;
                    bool inAmber = _needlePos01 >= 0.32f && _needlePos01 <= 0.92f;
                    _liveNeedleImg.color = inGreen ? new Color(0.24f, 1.0f, 0.56f) : (inAmber ? AccentAmber : AccentRed);
                }
            }
        }

        private void SelectTab(int tab)
        {
            _activeTab = Mathf.Clamp(tab, 0, 3);
            Color[] activeCols = { AccentAmber, AccentTeal, AccentRed, AccentTeal };
            for (int i = 0; i < 4; i++)
            {
                if (_tabRoots[i] != null) _tabRoots[i].SetActive(i == _activeTab);
                if (_tabBgs[i] != null) _tabBgs[i].color = i == _activeTab ? activeCols[i] : OurWorldUiKit.SurfaceBg;
                if (_tabLabels[i] != null) _tabLabels[i].color = i == _activeTab && i < 2 ? OurWorldUiKit.InkDark : TextLight;
            }
            RefreshAll();
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);

            _canvasObj = new GameObject("Canvas_OurWorld_AutoGarage");
            _canvasObj.layer = LayerMask.NameToLayer("UI");
            _canvasObj.transform.SetParent(transform, false);
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 192;

            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            _canvasObj.AddComponent<GraphicRaycaster>();

            OurWorldUiKit.EnsureInitialized();
            _panelRoot = new GameObject("GarageModalRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(_panelRoot.transform);
            GameObject card = CreateRect("Card", safeHost, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1320f, 840f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            ResponsiveTabletLayout.FitModalToSafeArea((RectTransform)card.transform);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.60f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentAmber, heightPx: 140f, alpha: 0.14f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentAmber.r, AccentAmber.g, AccentAmber.b, 0.34f));

            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -20f), new Vector2(780f, 48f), 29, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);

            GameObject moneyPill = CreateRect("MoneyPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-98f, -24f), new Vector2(190f, 44f), new Color(AccentAmber.r, AccentAmber.g, AccentAmber.b, 0.14f), OurWorldUiKit.PillSprite);
            OurWorldUiKit.AddHairlineBorder(moneyPill.transform, OurWorldUiKit.PillOutlineSprite, new Color(AccentAmber.r, AccentAmber.g, AccentAmber.b, 0.36f));
            _moneyText = OurWorldUiKit.CreateStretchText("Money", moneyPill.transform, "₺ 0", 24, FontStyle.Bold, AccentAmber, TextAnchor.MiddleCenter);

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

            // 3 Top Tabs
            for (int t = 0; t < 4; t++)
            {
                int idx = t;
                float tx = 36f + t * 315f;
                Button tb = CreateButton($"Tab_{t}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(tx, -88f), new Vector2(300f, 54f), CardBg, "", 20, out _tabLabels[t]);
                _tabBgs[t] = tb.GetComponent<Image>();
                tb.onClick.AddListener(() => { GameFeelAudio.PlayUiClick(); SelectTab(idx); });
            }

            BuildRepairTab(card.transform);
            BuildVisualModTab(card.transform);
            BuildDynoPerfTab(card.transform);
            BuildCareTab(card.transform);

            _footerText = CreateText("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 18f), new Vector2(-72f, 40f), 19, FontStyle.Bold, AccentAmber, TextAnchor.MiddleCenter);
            _footerText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footerText.rectTransform.anchoredPosition = new Vector2(0f, 18f);

            _panelRoot.SetActive(false);
            BuildLiveRepairHud();
        }

        private void BuildLiveRepairHud()
        {
            _liveRepairRoot = new GameObject("LiveRepairHudRoot", typeof(RectTransform));
            _liveRepairRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rt = (RectTransform)_liveRepairRoot.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(_liveRepairRoot.transform);
            // Compact bottom dock leaving upper 75% completely open to watch the 3D car, lift, sparks & customer!
            GameObject dock = CreateRect("LiveRepairDock", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(1140f, 224f), new Color(0.07f, 0.10f, 0.16f, 0.90f), OurWorldUiKit.CardSprite);
            ((RectTransform)dock.transform).pivot = new Vector2(0.5f, 0f);
            OurWorldUiKit.AddHairlineBorder(dock.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentAmber.r, AccentAmber.g, AccentAmber.b, 0.45f));

            _liveStepTitleText = CreateText("LiveTitle", dock.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -14f), new Vector2(780f, 36f), 22, FontStyle.Bold, AccentAmber, TextAnchor.MiddleLeft);
            _liveStepSubText = CreateText("LiveSub", dock.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -48f), new Vector2(780f, 32f), 19, FontStyle.Normal, TextLight, TextAnchor.MiddleLeft);

            // Quick switch to Modifiye modal or Exit
            Button modBtn = CreateButton("BtnOpenModFromLive", dock.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-280f, -18f), new Vector2(146f, 44f), CardBg, IsEn ? "My car" : "Aracım", 17, out _);
            modBtn.onClick.AddListener(() =>
            {
                GameFeelAudio.PlayUiClick();
                ExitLiveRepairMode(keepOpen: true);
                SelectTab(3);
            });
            Button closeBtn = CreateButton("BtnCloseLive", dock.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-124f, -18f), new Vector2(102f, 44f), new Color(0.24f, 0.28f, 0.36f), IsEn ? "Exit" : "Çık", 17, out _);
            closeBtn.onClick.AddListener(Close);

            // Precision Torque / Paint / Oil Skill Gauge
            GameObject track = CreateRect("GaugeTrack", dock.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(28f, 52f), new Vector2(700f, 46f), new Color(0.14f, 0.17f, 0.24f, 1f), OurWorldUiKit.SubCardSprite);
            ((RectTransform)track.transform).pivot = new Vector2(0f, 0f);
            _liveGaugeTrack = (RectTransform)track.transform;

            // Amber acceptable zone (0.32..0.92)
            GameObject amberZone = CreateRect("AmberZone", track.transform, new Vector2(0.32f, 0f), new Vector2(0.92f, 1f),
                Vector2.zero, Vector2.zero, new Color(AccentAmber.r, AccentAmber.g, AccentAmber.b, 0.26f), null);
            ((RectTransform)amberZone.transform).offsetMin = Vector2.zero;
            ((RectTransform)amberZone.transform).offsetMax = Vector2.zero;

            // Glowing Emerald Green Sweet Spot (0.50..0.82)
            GameObject greenZone = CreateRect("GreenSweetSpot", track.transform, new Vector2(SweetMin, 0f), new Vector2(SweetMax, 1f),
                Vector2.zero, Vector2.zero, new Color(0.14f, 0.86f, 0.50f, 0.62f), null);
            ((RectTransform)greenZone.transform).offsetMin = Vector2.zero;
            ((RectTransform)greenZone.transform).offsetMax = Vector2.zero;

            // Moving Needle
            GameObject needle = CreateRect("GaugeNeedle", track.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(14f, 56f), TextLight, null);
            _liveNeedleRt = (RectTransform)needle.transform;
            _liveNeedleImg = needle.GetComponent<Image>();

            _liveFeedbackText = CreateText("LiveFeedback", dock.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(28f, 12f), new Vector2(700f, 32f), 17, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);
            ((RectTransform)_liveFeedbackText.transform).pivot = new Vector2(0f, 0f);

            // Big Tactile Action Button on right
            Button actBtn = CreateButton("BtnLiveTorque", dock.transform, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-366f, 18f), new Vector2(342f, 118f), AccentAmber, "", 22, out _liveActionBtnText);
            ((RectTransform)actBtn.transform).pivot = new Vector2(0f, 0f);
            _liveActionBtnText.color = OurWorldUiKit.InkDark;
            actBtn.onClick.AddListener(HandleLiveRepairTrigger);

            _liveRepairRoot.SetActive(false);
        }

        private void RefreshLiveRepairHud()
        {
            AutoGarageWorkshopManager mgr = AutoGarageWorkshopManager.Instance;
            if (mgr == null || !mgr.HasActiveCustomer) return;
            bool en = IsEn;
            CustomerRepairOrder o = mgr.ActiveOrder;
            int step = mgr.CurrentStepIndex;
            int total = o.StepLabelsTr.Length;
            _liveStepTitleText.text = $"{o.CustomerName} · {(en ? o.CarNameEn : o.CarNameTr)}  ({step}/{total})";
            _liveStepSubText.text = step < total ? (en ? o.StepLabelsEn[step] : o.StepLabelsTr[step]) : string.Empty;
            if (_liveFeedbackText.text == string.Empty)
            {
                _liveFeedbackText.text = en
                    ? "Tap in the GREEN zone for Perfect Craftsmanship (+10% tip)!"
                    : "YEŞİL bölgede bas → Mükemmel İşçilik (+%10 bahşiş)!";
                _liveFeedbackText.color = AccentTeal;
            }
            if (o.RepairType == GarageRepairType.TireChange)
                _liveActionBtnText.text = en ? "TORQUE WRENCH!" : "ANAHTARLA SIK!";
            else if (o.RepairType == GarageRepairType.EngineOilService)
                _liveActionBtnText.text = en ? "SERVICE ENGINE!" : "MOTOR BAKIMI!";
            else
                _liveActionBtnText.text = en ? "SPRAY / BUFF!" : "BOYA / DÜZELT!";
        }

        private void HandleLiveRepairTrigger()
        {
            if (!_liveRepairMode || _liveAutoCloseAt > 0f) return;
            AutoGarageWorkshopManager mgr = AutoGarageWorkshopManager.Instance;
            if (mgr == null || !mgr.HasActiveCustomer) return;

            bool en = IsEn;
            bool inGreen = _needlePos01 >= SweetMin && _needlePos01 <= SweetMax;
            bool inAmber = _needlePos01 >= 0.32f && _needlePos01 <= 0.92f;

            if (!inAmber)
            {
                mgr.PlayWrenchSlipFeedback();
                _liveFeedbackText.text = en
                    ? "Wrench slipped! Hit inside the green/amber zone!"
                    : "Anahtar kaydı! Yeşil bölgede tekrar bas!";
                _liveFeedbackText.color = AccentRed;
                return;
            }

            if (mgr.AdvanceRepairStep(out bool completed, out string msg, perfectCraft: inGreen))
            {
                _liveFeedbackText.text = inGreen
                    ? (en ? $"PERFECT! {msg}" : $"MÜKEMMEL! {msg}")
                    : msg;
                _liveFeedbackText.color = inGreen ? new Color(0.28f, 0.98f, 0.62f) : AccentAmber;
                if (completed)
                {
                    _liveStepSubText.text = en ? "Repair Complete! Lowering hydraulic lift..." : "Tamir Tamamlandı! Hidrolik lift indiriliyor...";
                    _liveActionBtnText.text = en ? "DONE!" : "TAMAMLANDI!";
                    _liveAutoCloseAt = Time.unscaledTime + 1.65f;
                }
                else
                {
                    RefreshLiveRepairHud();
                }
            }
        }

        private GameObject CreateTabRoot(Transform card, string name, int idx)
        {
            GameObject root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(card, false);
            RectTransform rt = (RectTransform)root.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(36f, 70f);
            rt.offsetMax = new Vector2(-36f, -156f);
            _tabRoots[idx] = root;
            return root;
        }

        private Text _careSummary;
        private readonly Text[] _careLabels = new Text[5];
        private readonly Button[] _careButtons = new Button[5];

        private void BuildCareTab(Transform card)
        {
            GameObject root = CreateTabRoot(card, "VehicleCareTab", 3);
            _careSummary = CreateText("CareSummary", root.transform, Vector2.up, Vector2.up,
                new Vector2(12f, -8f), new Vector2(1200f, 125f), 24, FontStyle.Bold, TextLight, TextAnchor.UpperLeft);
            for (int i = 0; i < _careButtons.Length; i++)
            {
                VehicleCareService service = (VehicleCareService)i;
                _careButtons[i] = CreateButton("CareService" + i, root.transform, Vector2.up, Vector2.up,
                    new Vector2(12f, -142f - i * 83f), new Vector2(1200f, 72f), CardBg, "", 23, out _careLabels[i]);
                _careButtons[i].onClick.AddListener(() =>
                {
                    bool ok = VehicleCare.TryService(service);
                    _footerText.text = ok ? (IsEn ? "Service completed." : "Bakım tamamlandı.") :
                        (IsEn ? "Service unavailable or insufficient funds." : "Bakım yapılamadı veya bakiye yetersiz.");
                    RefreshAll();
                });
            }
        }

        private void RefreshCareTab(SaveData d, bool en)
        {
            if (d == null || _careSummary == null) return;
            var car = PlayerModeController.Instance?.PlayerSedan;
            _careSummary.text = en
                ? $"Odometer {d.vehicleCareOdometerKm:F1} km • Fuel {(car != null ? car.Fuel * VehicleCare.TankLitres : 0f):F1} L / 40 L\nOil interval {VehicleCare.OilIntervalKm:F0} km • Fuel {VehicleCare.FuelPricePerLitre:F0} ₺/L"
                : $"Kilometre {d.vehicleCareOdometerKm:F1} km • Yakıt {(car != null ? car.Fuel * VehicleCare.TankLitres : 0f):F1} L / 40 L\nYağ aralığı {VehicleCare.OilIntervalKm:F0} km • Yakıt {VehicleCare.FuelPricePerLitre:F0} ₺/L";
            float[] wear = { 1f - VehicleCare.OilRemaining(d), d.vehicleCareTyreWear, d.vehicleCareBrakeWear, d.vehicleCareBatteryWear,
                Mathf.Max(d.vehicleCareBodyDamage, d.vehicleCareEngineDamage) };
            string[] names = en ? new[] { "Oil", "Tyres", "Brakes", "Battery", "Body & engine" } :
                new[] { "Yağ", "Lastikler", "Frenler", "Akü", "Kaporta ve motor" };
            bool nearby = car != null && car.SpeedKmh < 3.5f &&
                (car.transform.position - RepairServiceLocator.GaragePosition).sqrMagnitude < 25f * 25f;
            for (int i = 0; i < _careButtons.Length; i++)
            {
                int quote = VehicleCare.Quote(d, (VehicleCareService)i);
                _careLabels[i].text = $"{names[i]}   {(1f - wear[i]):P0}   •   {quote} ₺";
                _careButtons[i].interactable = nearby && quote > 0 && d.money >= quote;
            }
            if (!nearby) _careSummary.text += en ? "\nPark your own car near No:73." : "\nKendi aracını No:73 yanında durdur.";
        }

        private void BuildRepairTab(Transform card)
        {
            GameObject root = CreateTabRoot(card, "RepairTabRoot", 0);
            GameObject infoBox = CreateRect("CustomerInfoBox", root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 198f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(infoBox.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            ((RectTransform)infoBox.transform).pivot = new Vector2(0.5f, 1f);
            _customerHeaderText = CreateText("CustHeader", infoBox.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -16f), new Vector2(-44f, 48f), 26, FontStyle.Bold, AccentAmber, TextAnchor.MiddleLeft);
            ((RectTransform)_customerHeaderText.transform).pivot = new Vector2(0.5f, 1f);
            _complaintText = CreateText("CustComplaint", infoBox.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -72f), new Vector2(-44f, 108f), 22, FontStyle.Normal, TextLight, TextAnchor.UpperLeft);
            ((RectTransform)_complaintText.transform).pivot = new Vector2(0.5f, 1f);
            _complaintText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _complaintText.lineSpacing = 1.25f;

            _stepProgressText = CreateText("StepProgress", root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -222f), new Vector2(0f, 44f), 23, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);
            ((RectTransform)_stepProgressText.transform).pivot = new Vector2(0.5f, 1f);

            GameObject barBg = CreateRect("BarBg", root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -278f), new Vector2(0f, 34f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.PillSprite);
            OurWorldUiKit.AddHairlineBorder(barBg.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.BorderSubtle);
            ((RectTransform)barBg.transform).pivot = new Vector2(0.5f, 1f);
            GameObject barFill = CreateRect("BarFill", barBg.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                Vector2.zero, Vector2.zero, AccentTeal, OurWorldUiKit.PillSprite);
            _progressFillImg = barFill.GetComponent<Image>();

            _repairActionBtn = CreateButton("BtnRepairStep", root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 44f), new Vector2(780f, 138f), AccentAmber, "", 25, out _repairActionLabel);
            _repairActionLabel.color = OurWorldUiKit.InkDark;
            AttachButtonLeftIcon(_repairActionBtn, _repairActionLabel, OurWorldIconId.GarageWrench, 72f, new Color(0f, 0f, 0f, 0.25f));
            ((RectTransform)_repairActionBtn.transform).pivot = new Vector2(0.5f, 0f);
            _repairActionBtn.onClick.AddListener(HandleRepairStepClicked);
        }

        private void BuildVisualModTab(Transform card)
        {
            GameObject root = CreateTabRoot(card, "VisualModTabRoot", 1);

            // Row 1: 8 Paint Swatches (left) + 4 Paint Finishes (right)
            _lblPaintHeader = CreateText("LblPaint", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -2f), new Vector2(760f, 28f), 17, FontStyle.Bold, AccentAmber, TextAnchor.MiddleLeft);
            for (int i = 0; i < 8; i++)
            {
                int idx = i;
                Button b = CreateButton($"Paint_{i}", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * 96f, -34f), new Vector2(88f, 84f), SedanVehicleController.TuningPaintColors[i], "", 13, out _paintLabels[i]);
                _paintBtns[i] = b.GetComponent<Image>();
                b.onClick.AddListener(() => ApplyPaint(idx));
            }

            _lblFinishHeader = CreateText("LblFinish", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(786f, -2f), new Vector2(460f, 28f), 17, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button b = CreateButton($"Finish_{i}", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(786f + i * 116f, -34f), new Vector2(108f, 84f), CardBg, "", 14, out _finishLabels[i]);
                _finishBtns[i] = b.GetComponent<Image>();
                b.onClick.AddListener(() => ApplyPaintFinish(idx));
            }

            // Row 2: 4 Alloy Rims (left) + 6 Underglow Neons (right)
            _lblRimsHeader = CreateText("LblRims", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -134f), new Vector2(460f, 28f), 17, FontStyle.Bold, AccentAmber, TextAnchor.MiddleLeft);
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button b = CreateButton($"Rim_{i}", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * 116f, -166f), new Vector2(108f, 84f), CardBg, "", 14, out _rimLabels[i]);
                _rimBtns[i] = b.GetComponent<Image>();
                b.onClick.AddListener(() => ApplyRim(idx));
            }

            _lblNeonHeader = CreateText("LblNeon", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(484f, -134f), new Vector2(760f, 28f), 17, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                Button b = CreateButton($"Neon_{i}", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(484f + i * 128f, -166f), new Vector2(120f, 84f), CardBg, "", 14, out _neonLabels[i]);
                _neonBtns[i] = b.GetComponent<Image>();
                b.onClick.AddListener(() => ApplyNeon(idx));
            }

            // Row 3: Window Tint, Coilover Stance, Custom Plate, Headlights
            _lblStanceHeader = CreateText("LblStance", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -268f), new Vector2(1248f, 28f), 17, FontStyle.Bold, AccentAmber, TextAnchor.MiddleLeft);

            CreateButton("BtnTint", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -300f), new Vector2(302f, 114f), CardBg, "", 16, out _tintBtnText)
                .onClick.AddListener(CycleWindowTint);

            CreateButton("BtnStance", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(315f, -300f), new Vector2(302f, 114f), CardBg, "", 16, out _stanceBtnText)
                .onClick.AddListener(CycleStanceDrop);

            CreateButton("BtnPlate", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(630f, -300f), new Vector2(302f, 114f), CardBg, "", 16, out _plateBtnText)
                .onClick.AddListener(CycleCustomPlate);

            CreateButton("BtnHeadlight", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(945f, -300f), new Vector2(302f, 114f), CardBg, "", 16, out _headlightBtnText)
                .onClick.AddListener(CycleHeadlights);

            // Row 4: 3D Body Kit Attachments (Spoiler, Aero Carbon Kit, Dual Exhaust, Roof Rack)
            _lblBodyKitHeader = CreateText("LblBodyKit", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -432f), new Vector2(1248f, 28f), 17, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);

            CreateButton("BtnSpoiler", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -464f), new Vector2(302f, 128f), CardBg, "", 16, out _spoilerBtnText)
                .onClick.AddListener(() => ToggleBodyMod("spoiler", 180));

            CreateButton("BtnAero", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(315f, -464f), new Vector2(302f, 128f), CardBg, "", 16, out _aeroBtnText)
                .onClick.AddListener(() => ToggleBodyMod("aero", 260));

            CreateButton("BtnExhaust", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(630f, -464f), new Vector2(302f, 128f), CardBg, "", 16, out _exhaustBtnText)
                .onClick.AddListener(() => ToggleBodyMod("exhaust", 210));

            CreateButton("BtnRoofRack", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(945f, -464f), new Vector2(302f, 128f), CardBg, "", 16, out _roofRackBtnText)
                .onClick.AddListener(() => ToggleBodyMod("roofrack", 140));
        }

        private void BuildDynoPerfTab(Transform card)
        {
            GameObject root = CreateTabRoot(card, "DynoPerfTabRoot", 2);

            // Live Dyno Spec Banner
            GameObject dynoBox = CreateRect("DynoBanner", root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 124f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.SubCardSprite);
            ((RectTransform)dynoBox.transform).pivot = new Vector2(0.5f, 1f);
            OurWorldUiKit.AddHairlineBorder(dynoBox.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(AccentRed.r, AccentRed.g, AccentRed.b, 0.45f));

            GameObject classBadge = CreateRect("ClassBadge", dynoBox.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(98f, 92f), AccentRed, OurWorldUiKit.SubCardSprite);
            ((RectTransform)classBadge.transform).pivot = new Vector2(0f, 0.5f);
            _dynoClassBadgeText = OurWorldUiKit.CreateStretchText("ClassTxt", classBadge.transform, "C", 40, FontStyle.Bold, TextLight, TextAnchor.MiddleCenter);

            _dynoSummaryText = CreateText("DynoSummary", dynoBox.transform, new Vector2(0f, 0f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, 20, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _dynoSummaryText.supportRichText = true;
            _dynoSummaryText.lineSpacing = 1.25f;
            _dynoSummaryText.rectTransform.offsetMin = new Vector2(136f, 10f);
            _dynoSummaryText.rectTransform.offsetMax = new Vector2(-18f, -10f);

            // 5 Multi-Stage Mechanical Upgrade Cards (Stage 0 -> Stage 3)
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                float cw = 238f;
                float gap = 14f;
                Button b = CreateButton($"StageCard_{i}", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * (cw + gap), -148f), new Vector2(cw, 286f), CardBg, "", 16, out _stageCardLabels[i]);
                _stageCardBgs[i] = b.GetComponent<Image>();
                b.onClick.AddListener(() => UpgradePerfStage(idx));
            }

            // Big Live Dyno Rev Test Button
            Button dynoBtn = CreateButton("BtnRunDynoTest", root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(720f, 118f), AccentRed, "", 22, out _dynoTestBtnText);
            ((RectTransform)dynoBtn.transform).pivot = new Vector2(0.5f, 0f);
            dynoBtn.onClick.AddListener(RunLiveDynoTest);
        }

        // ------------------------------------------------------------------ Actions

        private void HandleRepairStepClicked()
        {
            if (AutoGarageWorkshopManager.Instance == null || !AutoGarageWorkshopManager.Instance.HasActiveCustomer) return;
            GameFeelAudio.PlayUiClick();
            EnterLiveRepairMode();
        }

        private void ApplyPaint(int idx)
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            if (d.carPaintIndex == idx) { SetFooter(IsEn ? "This paint is already applied." : "Bu boya zaten uygulanmış."); return; }
            if (!SaveManager.Instance.TrySpend(85)) { SetFooter(IsEn ? "Need 85 ₺ for paint." : "Boya için 85 ₺ gerekiyor."); return; }
            d.carPaintIndex = idx;
            SaveManager.Instance.Save();
            ApplyAndFx(SedanVehicleController.TuningPaintColors[idx], spray: true);
            SetFooter(IsEn ? $"Painted {PaintNamesEn[idx]} (-85 ₺)!" : $"{PaintNamesTr[idx]} boya atıldı (-85 ₺)!");
            RefreshAll();
        }

        private void ApplyPaintFinish(int idx)
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            if (d.carPaintFinish == idx) { SetFooter(IsEn ? "Finish already active." : "Bu finisaj zaten aktif."); return; }
            if (idx > 0 && !SaveManager.Instance.TrySpend(120)) { SetFooter(IsEn ? "Need 120 ₺ for paint finish." : "Boya finisajı için 120 ₺ gerekiyor."); return; }
            d.carPaintFinish = idx;
            SaveManager.Instance.Save();
            ApplyAndFx(AccentAmber, spray: true);
            SetFooter(IsEn ? $"Applied {FinishNamesEn[idx]} finish!" : $"{FinishNamesTr[idx]} boya kaplaması uygulandı!");
            RefreshAll();
        }

        private void ApplyRim(int idx)
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            if (d.carRimIndex == idx) { SetFooter(IsEn ? "Rims already equipped." : "Bu jant zaten takılı."); return; }
            if (!SaveManager.Instance.TrySpend(110)) { SetFooter(IsEn ? "Need 110 ₺ for alloy rims." : "Jant takımı için 110 ₺ gerekiyor."); return; }
            d.carRimIndex = idx;
            SaveManager.Instance.Save();
            ApplyAndFx(AccentAmber, spray: false);
            SetFooter(IsEn ? $"Mounted {RimNamesEn[idx]} rims (-110 ₺)!" : $"{RimNamesTr[idx]} jant takıldı (-110 ₺)!");
            RefreshAll();
        }

        private void ApplyNeon(int idx)
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            if (d.carNeonColorIndex == idx) return;
            if (idx > 0 && !SaveManager.Instance.TrySpend(160)) { SetFooter(IsEn ? "Need 160 ₺ for underglow neon." : "Alt neon için 160 ₺ gerekiyor."); return; }
            d.carNeonColorIndex = idx;
            SaveManager.Instance.Save();
            ApplyAndFx(idx > 0 ? SedanVehicleController.TuningNeonColors[idx] : AccentTeal, spray: false);
            SetFooter(IsEn ? $"Underglow Neon: {NeonNamesEn[idx]}!" : $"Alt Neon Aydınlatma: {NeonNamesTr[idx]}!");
            RefreshAll();
        }

        private void CycleWindowTint()
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            int next = (d.carWindowTintLevel + 1) % 4;
            if (next > 0 && !SaveManager.Instance.TrySpend(95)) { SetFooter(IsEn ? "Need 95 ₺ for window tint." : "Cam filmi için 95 ₺ gerekiyor."); return; }
            d.carWindowTintLevel = next;
            SaveManager.Instance.Save();
            ApplyAndFx(new Color(0.2f, 0.25f, 0.35f), spray: true);
            SetFooter(IsEn ? $"Window Tint updated (Level {next})!" : $"Cam Filmi güncellendi (Seviye {next})!");
            RefreshAll();
        }

        private void CycleStanceDrop()
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            int next = (d.carSuspensionDrop + 1) % 3;
            if (next > 0 && !SaveManager.Instance.TrySpend(140)) { SetFooter(IsEn ? "Need 140 ₺ for coilover drop." : "Coilover basıklık ayarı için 140 ₺ gerekiyor."); return; }
            d.carSuspensionDrop = next;
            SaveManager.Instance.Save();
            ApplyAndFx(AccentTeal, spray: false);
            SetFooter(IsEn ? "Coilover stance adjusted!" : "Coilover basıklık ayarı uygulandı!");
            RefreshAll();
        }

        private void CycleCustomPlate()
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            if (!SaveManager.Instance.TrySpend(80)) { SetFooter(IsEn ? "Need 80 ₺ for custom plate." : "Özel plaka için 80 ₺ gerekiyor."); return; }
            d.carPlateIndex = (d.carPlateIndex + 1) % SedanVehicleController.CustomLicensePlates.Length;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            SetFooter(IsEn
                ? $"Plate registered: {SedanVehicleController.CustomLicensePlates[d.carPlateIndex]} (-80 ₺)!"
                : $"Özel plaka tescillendi: {SedanVehicleController.CustomLicensePlates[d.carPlateIndex]} (-80 ₺)!");
            RefreshAll();
        }

        private void CycleHeadlights()
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            int next = (d.carHeadlightMode + 1) % 3;
            if (next > 0 && !SaveManager.Instance.TrySpend(110)) { SetFooter(IsEn ? "Need 110 ₺ for headlights." : "Far kiti için 110 ₺ gerekiyor."); return; }
            d.carHeadlightMode = next;
            SaveManager.Instance.Save();
            ApplyAndFx(AccentAmber, spray: false);
            SetFooter(IsEn ? "Headlight kit upgraded!" : "Far kiti değiştirildi!");
            RefreshAll();
        }

        private void ToggleBodyMod(string id, int cost)
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            bool owned = id switch
            {
                "spoiler" => d.carHasSpoiler,
                "aero" => d.carHasAeroKit,
                "exhaust" => d.carHasSportExhaust,
                _ => d.carHasRoofRack
            };
            if (!owned && !SaveManager.Instance.TrySpend(cost))
            {
                SetFooter(IsEn ? $"Need {cost} ₺ for this part." : $"Bu parça için {cost} ₺ gerekiyor.");
                return;
            }
            switch (id)
            {
                case "spoiler": d.carHasSpoiler = !d.carHasSpoiler; break;
                case "aero": d.carHasAeroKit = !d.carHasAeroKit; break;
                case "exhaust": d.carHasSportExhaust = !d.carHasSportExhaust; break;
                default: d.carHasRoofRack = !d.carHasRoofRack; break;
            }
            SaveManager.Instance.Save();
            ApplyAndFx(AccentTeal, spray: false);
            SetFooter(IsEn ? "Body kit updated on your car!" : "3D gövde kiti aracına takıldı!");
            RefreshAll();
        }

        private static readonly int[] PerfBaseCosts = { 240, 260, 190, 210, 220 };

        private int GetPerfStage(SaveData d, int idx)
        {
            if (d == null) return 0;
            return idx switch
            {
                0 => Mathf.Clamp(d.carEngineStage, 0, 3),
                1 => Mathf.Clamp(Mathf.Max(d.carTurboStage, d.carHasTurboUpgrade ? 1 : 0), 0, 3),
                2 => Mathf.Clamp(d.carBrakeStage, 0, 3),
                3 => Mathf.Clamp(Mathf.Max(d.carSuspensionStage, d.carHasSportSuspension ? 1 : 0), 0, 3),
                _ => Mathf.Clamp(Mathf.Max(d.carNitroStage, d.carHasNitroUpgrade ? 1 : 0), 0, 3)
            };
        }

        private void UpgradePerfStage(int idx)
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return;
            int cur = GetPerfStage(d, idx);
            if (cur >= 3) { SetFooter(IsEn ? "Already Stage 3 (MAX)!" : "Bu parça zaten Stage 3 (MAKSİMUM)!"); return; }
            int cost = PerfBaseCosts[idx] * (cur + 1);
            if (!SaveManager.Instance.TrySpend(cost)) { SetFooter(IsEn ? $"Need {cost} ₺ for Stage {cur + 1}." : $"Stage {cur + 1} için {cost} ₺ gerekiyor."); return; }

            int next = cur + 1;
            switch (idx)
            {
                case 0: d.carEngineStage = next; break;
                case 1: d.carTurboStage = next; d.carHasTurboUpgrade = true; break;
                case 2: d.carBrakeStage = next; break;
                case 3: d.carSuspensionStage = next; d.carHasSportSuspension = true; break;
                default: d.carNitroStage = next; d.carHasNitroUpgrade = true; break;
            }
            SaveManager.Instance.Save();
            ApplyAndFx(AccentRed, spray: false);
            GameFeelAudio.PlayMilestoneFanfare();
            var dyno = SedanVehicleController.ComputeDynoStats(d);
            SetFooter(IsEn
                ? $"★ Stage {next} installed! Dyno: {dyno.Horsepower} HP · Class {dyno.ClassTier}!"
                : $"★ Stage {next} takıldı! Dyno: {dyno.Horsepower} HP · Sınıf {dyno.ClassTier}!");
            RefreshAll();
        }

        private void RunLiveDynoTest()
        {
            SaveData d = SaveManager.Instance?.Data;
            var dyno = SedanVehicleController.ComputeDynoStats(d);
            GameFeelAudio.PlayImpactWrenchBurst();
            GameFeelAudio.PlayMilestoneFanfare();
            SedanVehicleController car = PlayerModeController.Instance?.PlayerSedan;
            if (car != null)
            {
                GameFeelAudio.SpawnBurst(car.transform.position - car.transform.forward * 2.1f + Vector3.up * 0.4f, new Color(1f, 0.52f, 0.12f), count: 22, spread: 0.7f);
            }
            SetFooter(IsEn
                ? $"🔥 DYNO RUN COMPLETE: {dyno.Horsepower} HP · {dyno.TopSpeedKmh} km/h · 0-100 in {dyno.ZeroToHundredSec:0.0}s · Class {dyno.ClassTier}!"
                : $"🔥 DYNO TESTİ TAMAM: {dyno.Horsepower} HP · {dyno.TopSpeedKmh} km/s · 0-100: {dyno.ZeroToHundredSec:0.0} sn · Sınıf {dyno.ClassTier}!");
        }

        private void ApplyAndFx(Color fxCol, bool spray)
        {
            SedanVehicleController car = PlayerModeController.Instance?.PlayerSedan;
            if (car != null && SaveManager.Instance?.Data != null)
            {
                car.ApplyTuningFromSave(SaveManager.Instance.Data);
                GameFeelAudio.SpawnBurst(car.transform.position + Vector3.up * 1.1f, fxCol, count: 16, spread: 0.85f);
            }
            if (spray) GameFeelAudio.PlaySprayPaintHiss();
            else GameFeelAudio.PlayImpactWrenchBurst();
        }

        // ------------------------------------------------------------------ Refresh

        private void RefreshAll()
        {
            if (_panelRoot == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance?.Data;
            _titleText.text = en ? "NO:73 AUTO GARAGE & DYNO TUNING" : "NO:73 OTO GARAJ & MODİFİYE DYNO";
            _moneyText.text = $"₺ {(d != null ? d.money : 0)}";

            _tabLabels[0].text = en ? "1. CUSTOMER REPAIR" : "1. MÜŞTERİ TAMİRİ";
            _tabLabels[1].text = en ? "2. VISUAL MODIFIYE" : "2. GÖRSEL MODİFİYE";
            _tabLabels[2].text = en ? "3. PERFORMANCE & DYNO" : "3. PERFORMANS & DYNO";

            _tabLabels[3].text = en ? "4. MY CAR" : "4. ARACIM";
            RefreshCareTab(d, en);
            RefreshRepairTab(en);
            RefreshVisualModTab(d, en);
            RefreshDynoPerfTab(d, en);
        }

        private void RefreshRepairTab(bool en)
        {
            AutoGarageWorkshopManager mgr = AutoGarageWorkshopManager.Instance;
            if (mgr == null || !mgr.HasActiveCustomer)
            {
                _customerHeaderText.text = en ? "Bay Clear — Waiting for Next Customer..." : "Lift Boş — Yeni Müşteri Aracı Bekleniyor...";
                _complaintText.text = en ? "Switch to Visual Mod or Performance & Dyno to upgrade your own car!" : "Bu sırada Görsel Modifiye veya Performans & Dyno sekmesinden kendi aracını modifiye edebilirsin!";
                _stepProgressText.text = "";
                _progressFillImg.rectTransform.anchorMax = new Vector2(0f, 1f);
                _repairActionBtn.interactable = false;
                _repairActionLabel.text = en ? "WAITING..." : "BEKLENİYOR...";
                return;
            }
            CustomerRepairOrder o = mgr.ActiveOrder;
            int step = mgr.CurrentStepIndex;
            int total = o.StepLabelsTr.Length;
            _customerHeaderText.text = $"{o.CustomerName} — {(en ? o.CarNameEn : o.CarNameTr)} (+{o.RewardTl} ₺)";
            _complaintText.text = en ? o.ComplaintEn : o.ComplaintTr;
            _stepProgressText.text = en ? $"Progress: {step}/{total} steps" : $"İlerleme: {step}/{total} adım";
            _progressFillImg.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)step / total), 1f);
            _repairActionBtn.interactable = true;
            _repairActionLabel.text = step < total ? (en ? o.StepLabelsEn[step] : o.StepLabelsTr[step]) : (en ? "FINISH" : "TAMAMLA");
        }

        private void RefreshVisualModTab(SaveData d, bool en)
        {
            if (d == null) return;
            _lblPaintHeader.text = en ? "PAINT COLOR (85 ₺)" : "BOYA RENGİ (85 ₺)";
            _lblFinishHeader.text = en ? "PAINT FINISH (120 ₺)" : "BOYA FİNİSAJI (120 ₺)";
            _lblRimsHeader.text = en ? "ALLOY RIMS (110 ₺)" : "ALAŞIM JANTLAR (110 ₺)";
            _lblNeonHeader.text = en ? "UNDERGLOW NEON (160 ₺)" : "ALT NEON AYDINLATMA (160 ₺)";
            _lblStanceHeader.text = en ? "WINDOW TINT · COILOVER STANCE · CUSTOM PLATE · HEADLIGHTS" : "CAM FİLMİ · COİLOVER BASIKLIK · ÖZEL PLAKA · FAR KİTİ";
            _lblBodyKitHeader.text = en ? "3D BODY KIT & ACCESSORIES" : "3D GÖVDE KİTİ & AKSESUARLAR";

            for (int i = 0; i < 8; i++)
            {
                bool sel = d.carPaintIndex == i;
                _paintLabels[i].text = (en ? PaintNamesEn[i] : PaintNamesTr[i]) + (sel ? "\n✓" : "");
            }
            for (int i = 0; i < 4; i++)
            {
                bool sel = d.carPaintFinish == i;
                _finishBtns[i].color = sel ? CardActive : CardBg;
                _finishLabels[i].text = (en ? FinishNamesEn[i] : FinishNamesTr[i]) + (sel ? "\n✓" : "");
            }
            for (int i = 0; i < 4; i++)
            {
                bool sel = d.carRimIndex == i;
                _rimBtns[i].color = sel ? CardActive : CardBg;
                _rimLabels[i].text = (en ? RimNamesEn[i] : RimNamesTr[i]) + (sel ? "\n✓" : "");
            }
            for (int i = 0; i < 6; i++)
            {
                bool sel = d.carNeonColorIndex == i;
                _neonBtns[i].color = sel ? CardActive : CardBg;
                _neonLabels[i].text = (en ? NeonNamesEn[i] : NeonNamesTr[i]) + (sel ? "\n✓" : "");
            }

            string[] tintTr = { "Stok", "Açık %30", "Koyu %65", "Zifiri %90" };
            string[] tintEn = { "Stock", "Light 30%", "Dark 65%", "Limo 90%" };
            int ti = Mathf.Clamp(d.carWindowTintLevel, 0, 3);
            _tintBtnText.text = en ? $"WINDOW TINT\n{tintEn[ti]}\n(95 ₺)" : $"CAM FİLMİ\n{tintTr[ti]}\n(95 ₺)";

            string[] stTr = { "Stok", "Spor (-4cm)", "Basık (-8cm)" };
            string[] stEn = { "Stock", "Sport (-4cm)", "Stance (-8cm)" };
            int si = Mathf.Clamp(d.carSuspensionDrop, 0, 2);
            _stanceBtnText.text = en ? $"COILOVER STANCE\n{stEn[si]}\n(140 ₺)" : $"BASIKLIK AYARI\n{stTr[si]}\n(140 ₺)";

            int pi = Mathf.Clamp(d.carPlateIndex, 0, SedanVehicleController.CustomLicensePlates.Length - 1);
            _plateBtnText.text = en
                ? $"LICENSE PLATE\n{SedanVehicleController.CustomLicensePlates[pi]}\n(80 ₺)"
                : $"ÖZEL PLAKA\n{SedanVehicleController.CustomLicensePlates[pi]}\n(80 ₺)";

            string[] hlTr = { "Sıcak Halojen", "Buz Xenon", "Altın Ralli" };
            string[] hlEn = { "Warm Halogen", "Ice Xenon", "Golden Rally" };
            int hi = Mathf.Clamp(d.carHeadlightMode, 0, 2);
            _headlightBtnText.text = en ? $"HEADLIGHTS\n{hlEn[hi]}\n(110 ₺)" : $"FAR KİTİ\n{hlTr[hi]}\n(110 ₺)";

            _spoilerBtnText.text = d.carHasSpoiler ? (en ? "GT SPOILER\nINSTALLED ✓" : "GT SPOILER\nTAKILI ✓") : (en ? "GT SPOILER\n180 ₺" : "GT SPOILER\n180 ₺");
            _aeroBtnText.text = d.carHasAeroKit ? (en ? "CARBON AERO KIT\nINSTALLED ✓" : "KARBON AERO KİT\nTAKILI ✓") : (en ? "CARBON AERO KIT\n260 ₺ · +Grip" : "KARBON AERO KİT\n260 ₺ · +Tutuş");
            _exhaustBtnText.text = d.carHasSportExhaust ? (en ? "DUAL EXHAUST\nINSTALLED ✓" : "ÇİFT SPOR EGZOZ\nTAKILI ✓") : (en ? "DUAL EXHAUST\n210 ₺ · +12 HP" : "ÇİFT SPOR EGZOZ\n210 ₺ · +12 HP");
            _roofRackBtnText.text = d.carHasRoofRack ? (en ? "ROOF RACK\nINSTALLED ✓" : "TAVAN SEPETİ\nTAKILI ✓") : (en ? "ROOF RACK\n140 ₺" : "TAVAN SEPETİ\n140 ₺");
        }

        private void RefreshDynoPerfTab(SaveData d, bool en)
        {
            var dyno = SedanVehicleController.ComputeDynoStats(d);
            int pi = d != null ? Mathf.Clamp(d.carPlateIndex, 0, SedanVehicleController.CustomLicensePlates.Length - 1) : 0;
            string plate = SedanVehicleController.CustomLicensePlates[pi];
            _dynoClassBadgeText.text = dyno.ClassTier;
            _dynoSummaryText.text = en
                ? $"LIVE DYNO SHEET  •  Plate: <color=#FAC747>{plate}</color>  •  Class <color=#FF6B6B>{dyno.ClassTier}</color>\n" +
                  $"Power: <color=#4CE8B8>{dyno.Horsepower} HP</color>   •   Top Speed: {dyno.TopSpeedKmh} km/h   •   0-100: {dyno.ZeroToHundredSec:0.0}s   •   Handling: {dyno.HandlingScore}/100"
                : $"CANLI DYNO KARNESİ  •  Plaka: <color=#FAC747>{plate}</color>  •  Sınıf <color=#FF6B6B>{dyno.ClassTier}</color>\n" +
                  $"Güç: <color=#4CE8B8>{dyno.Horsepower} HP</color>   •   Azami Hız: {dyno.TopSpeedKmh} km/s   •   0-100: {dyno.ZeroToHundredSec:0.0} sn   •   Tutuş: {dyno.HandlingScore}/100";

            string[] namesTr = { "MOTOR & ECU", "TURBO & EGZOZ", "FREN & DİSK", "SÜSPANSİYON", "NİTRO (NOS)" };
            string[] namesEn = { "ENGINE & ECU", "TURBO & EXHAUST", "BRAKES & DISCS", "SUSPENSION", "NITRO (NOS)" };
            string[] descTr = { "+42 HP / sv\n+16 km/s", "+34 HP / sv\n+Tork", "+%18 Fren\nKısa mesafe", "+10 Tutuş\nViraj hakimiyeti", "+14 HP\nHızlı dolum" };
            string[] descEn = { "+42 HP / lv\n+16 km/h", "+34 HP / lv\n+Torque", "+18% Brake\nShorter stop", "+10 Grip\nCornering", "+14 HP\nFast recharge" };

            for (int i = 0; i < 5; i++)
            {
                int st = GetPerfStage(d, i);
                _stageCardBgs[i].color = st >= 3 ? CardActive : CardBg;
                string stars = new string('★', st) + new string('☆', 3 - st);
                string nextLine = st >= 3
                    ? (en ? "MAX STAGE ✓" : "MAKSİMUM ✓")
                    : (en ? $"STAGE {st + 1}\n{PerfBaseCosts[i] * (st + 1)} ₺" : $"STAGE {st + 1}\n{PerfBaseCosts[i] * (st + 1)} ₺");
                _stageCardLabels[i].text =
                    $"{(en ? namesEn[i] : namesTr[i])}\n{stars}\n\n{(en ? descEn[i] : descTr[i])}\n\n{nextLine}";
            }

            _dynoTestBtnText.text = en
                ? $"🔥 RUN LIVE DYNO TEST ({dyno.Horsepower} HP · Class {dyno.ClassTier})"
                : $"🔥 CANLI DYNO TESTİ YAP ({dyno.Horsepower} HP · Sınıf {dyno.ClassTier})";
        }

        private void SetFooter(string msg)
        {
            if (_footerText != null) _footerText.text = msg ?? string.Empty;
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
            lrt.offsetMin = new Vector2(8f, 6f);
            lrt.offsetMax = new Vector2(-8f, -6f);
            Text txt = lblObj.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = TextLight;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.lineSpacing = 1.12f;
            txt.text = labelText;
            txt.raycastTarget = false;
            outText = txt;
            return btn;
        }

        private static void AttachButtonLeftIcon(Button btn, Text lbl, OurWorldIconId iconId, float iconSize, Color borderColor)
        {
            OurWorldItemIcons.AttachLeftIconBadge(btn.transform, OurWorldItemIcons.Get(iconId), iconSize, 12f, borderColor);
            if (lbl != null)
            {
                lbl.alignment = TextAnchor.MiddleLeft;
                lbl.rectTransform.offsetMin = new Vector2(iconSize + 22f, 8f);
                lbl.rectTransform.offsetMax = new Vector2(-10f, -8f);
            }
        }
    }
}
