using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Interactive 3-Tab Auto Mechanic, Custom Tuning &amp; Hand Car Wash Simulation Panel:
    /// 1. Tamir &amp; Modifiye (Bay 1): OBD-II scan, part-by-part repair &amp; live 3D tuning mods, then deliver car!
    /// 2. Oto Yıkama (Bay 2): Switchable Foam Cannon / Pressure Washer / Ceramic Wax across 8 dirty car panels!
    /// 3. Servis Ekipmanları: Upgrade OBD-II Scanner, Pro Pressure Cannon &amp; Dyno ECU Bench!
    /// </summary>
    public sealed class AutoServiceSimPanel : MonoBehaviour
    {
        public static AutoServiceSimPanel Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private int _activeTab; // 0 = Mechanic Bay 1, 1 = Car Wash Bay 2, 2 = Upgrades, 3 = My Car
        private int _selectedWashTool = 2; // 0 = Foam, 1 = Mitt, 2 = Rinse, 3 = Dry, 4 = Ceramic Wax

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;

        private Text _titleText;
        private Text _subText;
        private Text _moneyText;
        private Text _footerText;

        private readonly Image[] _tabBgs = new Image[4];
        private readonly Text[] _tabLabels = new Text[4];
        private readonly GameObject[] _tabBodies = new GameObject[4];

        // Tab 0: Mechanic & Tuning
        private Text _mechHeaderText;
        private Button _obdBtn;
        private Text _obdBtnText;
        private Button _deliverMechBtn;
        private Text _deliverMechText;
        private Transform _faultListContent;
        private Button _liftBtn, _inspectBtn;
        private Text _liftBtnText, _inspectBtnText, _mechStatusText;
        private readonly int[] _rowToFault = { -1, -1, -1, -1, -1 };
        private readonly List<FaultRowWidgets> _faultRows = new List<FaultRowWidgets>(8);
        // Interactive Torque Wrench Mini-Game (Bay 1)
        private GameObject _torqueBarRoot;
        private RectTransform _torqueNeedleRt;
        private Text _torquePromptTxt;
        private int _torqueFaultIdx = -1;
        private float _torquePhase;

        // Tab 1: Hand Car Wash
        private Text _washHeaderText;
        private Image _washCleanFill;
        private readonly Image[] _washToolBgs = new Image[5];
        private readonly Text[] _washToolLabels = new Text[5];
        private readonly Image[] _washExtraBgs = new Image[3];
        private readonly Text[] _washExtraLabels = new Text[3];
        private Text _washPackageText, _washHintText;
        private readonly Image[] _washZoneBgs = new Image[8];
        private readonly Text[] _washZoneLabels = new Text[8];
        private Button _deliverWashBtn;
        private Text _deliverWashText;

        // Tab 2: Workshop Upgrades
        private Text _obdUpgTxt;
        private Text _washUpgTxt;
        private Text _dynoUpgTxt;
        private Text _iapChromeTxt;

        // Tab 3: Player Own Car Customizer ("🚘 Aracım")
        private Text _myCarStatusTxt;
        private readonly Button[] _paintBtns = new Button[6];
        private readonly Text[] _paintBtnTxts = new Text[6];
        private readonly Button[] _rimBtns = new Button[3];
        private readonly Text[] _rimBtnTxts = new Text[3];
        private readonly Button[] _neonBtns = new Button[4];
        private readonly Text[] _neonBtnTxts = new Text[4];
        private Button _loweredBtn;
        private Text _loweredBtnTxt;
        private Image _loweredBtnBg;
        private Button _tintedBtn;
        private Text _tintedBtnTxt;
        private Image _tintedBtnBg;

        private float _refreshTimer;

        private struct FaultRowWidgets
        {
            public GameObject Root;
            public Text Label;
            public Button ActionBtn;
            public Text ActionTxt;
            public Image ActionBg;
            public Button AltBtn;
            public Text AltTxt;
        }

        private static readonly Color CardBg      = new Color(0.095f, 0.135f, 0.210f, 0.96f);
        private static readonly Color AccentOrange= new Color(0.95f,  0.54f,  0.18f,  1f);
        private static readonly Color AccentBlue  = new Color(0.18f,  0.72f,  0.94f,  1f);
        private static readonly Color AccentGold  = new Color(0.98f,  0.78f,  0.28f,  1f);
        private static readonly Color AccentGreen = new Color(0.20f,  0.76f,  0.44f,  1f);
        private static readonly Color TextLight   = new Color(0.96f,  0.98f,  1f,     1f);

        private static bool IsEn => LocalizationService.IsEnglish;

        public static AutoServiceSimPanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_AutoServiceSimPanel");
            return go.AddComponent<AutoServiceSimPanel>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        private void OnEnable()
        {
            if (KuzeyyakaAutoServiceComplex.Instance != null)
                KuzeyyakaAutoServiceComplex.Instance.OnServiceStateChanged += RefreshAll;
        }

        private void OnDisable()
        {
            if (KuzeyyakaAutoServiceComplex.Instance != null)
                KuzeyyakaAutoServiceComplex.Instance.OnServiceStateChanged -= RefreshAll;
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
            float dt = Time.unscaledDeltaTime;

            // Animate interactive torque wrench needle smoothly while a repair is active
            if (_torqueFaultIdx >= 0 && _torqueNeedleRt != null)
            {
                _torquePhase += dt * 1.9f;
                float t = Mathf.PingPong(_torquePhase, 1f);
                _torqueNeedleRt.anchorMin = new Vector2(t, 0f);
                _torqueNeedleRt.anchorMax = new Vector2(t, 1f);
            }

            _refreshTimer += dt;
            if (_refreshTimer >= 0.25f)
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
            SelectTab(Mathf.Clamp(initialTab, 0, 3));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _torqueFaultIdx = -1;
            if (_torqueBarRoot) _torqueBarRoot.SetActive(false);
            if (_panelRoot != null) _panelRoot.SetActive(false);
            if (PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void SelectTab(int tab)
        {
            _activeTab = tab;
            for (int i = 0; i < 4; i++)
            {
                bool active = i == tab;
                if (_tabBodies[i] != null) _tabBodies[i].SetActive(active);
                if (_tabBgs[i] != null) _tabBgs[i].color = active ? AccentOrange : CardBg;
                if (_tabLabels[i] != null) _tabLabels[i].color = active ? new Color(0.06f, 0.08f, 0.10f, 1f) : TextLight;
            }
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);
            OurWorldUiKit.EnsureInitialized();

            _canvasObj = new GameObject("Canvas_AutoServiceSim");
            _canvasObj.layer = LayerMask.NameToLayer("UI");
            _canvasObj.transform.SetParent(transform, false);
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 194;
            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            _canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("AutoServiceModalRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero; rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(_panelRoot.transform);
            GameObject card = CreateRect("Card", safeHost, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 870f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            ResponsiveTabletLayout.FitModalToSafeArea((RectTransform)card.transform);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.62f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentOrange, heightPx: 140f, alpha: 0.14f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentOrange.r, AccentOrange.g, AccentOrange.b, 0.36f));

            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -14f), new Vector2(880f, 38f), 28, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _subText = CreateText("Sub", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -52f), new Vector2(960f, 26f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject walletPill = CreateRect("WalletPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-180f, -44f), new Vector2(190f, 44f), new Color(0.18f, 0.16f, 0.10f, 0.96f), OurWorldUiKit.PillSprite);
            _moneyText = CreateText("Money", walletPill.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 22, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            Button closeBtn = CreateButton("CloseBtn", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-46f, -44f), new Vector2(54f, 44f), new Color(0.55f, 0.18f, 0.20f, 0.95f),
                "✕", 22, TextLight, out _);
            closeBtn.onClick.AddListener(Close);

            string[] tabs = IsEn
                ? new[] { "🔧 Repair & Tune", "💦 Car Wash", "🏭 Upgrades", "🚘 My Car" }
                : new[] { "🔧 Tamir & Modifiye", "💦 Oto Yıkama", "🏭 Ekipmanlar", "🚘 Aracım" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button tb = CreateButton($"Tab_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f + i * 336f, -90f), new Vector2(322f, 48f), CardBg,
                    tabs[i], 17, TextLight, out Text tl, out Image tbg, pivotTopLeft: true);
                _tabBgs[i] = tbg; _tabLabels[i] = tl;
                tb.onClick.AddListener(() => SelectTab(idx));
            }

            for (int i = 0; i < 4; i++)
            {
                _tabBodies[i] = CreateRect($"TabBody_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f, -148f), new Vector2(1332f, 666f), Color.clear, null, pivotTopLeft: true);
            }

            BuildMechanicTab(_tabBodies[0].transform);
            BuildCarWashTab(_tabBodies[1].transform);
            BuildUpgradesTab(_tabBodies[2].transform);
            BuildMyCarTab(_tabBodies[3].transform);

            _footerText = CreateText("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 14f), new Vector2(-68f, 34f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            _footerText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footerText.rectTransform.anchoredPosition = new Vector2(0f, 14f);

            _panelRoot.SetActive(false);
        }

        private void BuildMechanicTab(Transform parent)
        {
            GameObject hdrBar = CreateRect("MechHdr", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(1332f, 74f), CardBg, OurWorldUiKit.PillSprite, pivotTopLeft: true);

            _mechHeaderText = CreateText("MechHdrTxt", hdrBar.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(22f, 0f), new Vector2(740f, 0f), 17, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _mechHeaderText.rectTransform.pivot = new Vector2(0f, 0.5f);

            _obdBtn = CreateButton("ObdScanBtn", hdrBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-430f, 0f), new Vector2(270f, 50f), AccentBlue,
                string.Empty, 17, new Color(0.04f, 0.08f, 0.12f, 1f), out _obdBtnText);
            _obdBtn.onClick.AddListener(() =>
            {
                var svc = KuzeyyakaAutoServiceComplex.Instance;
                if (svc == null) return;
                AcceptFromMenu(0);
                Vector3 bay1 = KuzeyyakaAutoServiceComplex.Bay1Pos;
                AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                    bay1 + new Vector3(-1.85f, 0f, 0.55f),
                    bay1 + new Vector3(0f, 0.95f, 0.35f),
                    IsEn ? "🔍 Connecting OBD-II Diagnostic Scanner..." : "🔍 OBD-II Arıza Tespit Cihazı Bağlanıyor...",
                    AccentBlue, crouchForLowWork: false, workDuration: 1.55f, reopenTabAfter: 0,
                    tool: ServiceTool.Scanner, onComplete: () =>
                    {
                        if (svc.RunObdScan(0))
                        {
                            ShowFooter(IsEn ? "🔍 OBD-II scan done — stored fault codes added to the work order. Wear parts need an under-car look!" : "🔍 OBD-II taraması bitti, kayıtlı arıza kodları iş emrine eklendi. Aşınma parçaları için alta bak!");
                            RefreshAll();
                        }
                    });
            });

            _deliverMechBtn = CreateButton("DeliverMechBtn", hdrBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-146f, 0f), new Vector2(268f, 50f), AccentGreen,
                string.Empty, 17, new Color(0.04f, 0.08f, 0.10f, 1f), out _deliverMechText);
            _deliverMechBtn.onClick.AddListener(() =>
            {
                var svc = KuzeyyakaAutoServiceComplex.Instance;
                if (svc == null) return;
                CustomerServiceJob job = svc.GetJob(0);
                if (job != null && !job.Verified && !svc.IsJobComplete(0, out _) && svc.HasParkedJob(0))
                {
                    // Kontrol stage: start the engine / re-scan before the keys go back.
                    AcceptFromMenu(0);
                    Vector3 bay1 = KuzeyyakaAutoServiceComplex.Bay1Pos;
                    AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                        bay1 + new Vector3(-1.48f, 0f, 1.64f), bay1 + new Vector3(-.51f, 1.19f, 1.61f),
                        IsEn ? "🔎 Final check: test run..." : "🔎 Son kontrol: motor test ediliyor...",
                        AccentGreen, crouchForLowWork: false, workDuration: 1.6f, reopenTabAfter: 0,
                        tool: ServiceTool.Scanner, hood: true, onComplete: () =>
                        {
                            if (svc.GetJob(0) != job) return;
                            svc.RunFinalCheck(0, out string fc);
                            ShowFooter(fc);
                            RefreshAll();
                        });
                    return;
                }
                if (svc.TryDeliverCompletedCar(0, out _, out string fb)) Close();
                ShowFooter(fb);
                RefreshAll();
            });

            // Workshop tools row: hydraulic lift + under-car inspection lamp + customer mood
            _liftBtn = CreateButton("LiftBtn", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -84f), new Vector2(300f, 54f), AccentBlue,
                string.Empty, 17, new Color(0.04f, 0.08f, 0.12f, 1f), out _liftBtnText, pivotTopLeft: true);
            _liftBtn.onClick.AddListener(() =>
            {
                var svc = KuzeyyakaAutoServiceComplex.Instance;
                if (svc == null) return;
                AcceptFromMenu(0);
                svc.StartLiftWork(0);
            });
            _inspectBtn = CreateButton("InspectBtn", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(314f, -84f), new Vector2(300f, 54f), AccentOrange,
                string.Empty, 17, new Color(0.05f, 0.08f, 0.10f, 1f), out _inspectBtnText, pivotTopLeft: true);
            _inspectBtn.onClick.AddListener(() =>
            {
                var svc = KuzeyyakaAutoServiceComplex.Instance;
                if (svc == null) return;
                AcceptFromMenu(0);
                if (!svc.IsLiftUp(0))
                {
                    svc.RunUnderInspection(0, out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                    return;
                }
                Vector3 bay1 = KuzeyyakaAutoServiceComplex.Bay1Pos;
                AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                    bay1 + new Vector3(-1.55f, 0f, 0.15f),
                    bay1 + new Vector3(0f, 1.10f, 0.0f),
                    IsEn ? "🔦 Inspecting Undercarriage..." : "🔦 Lift Altı Muayene Yapılıyor...",
                    AccentOrange, crouchForLowWork: true, workDuration: 1.75f, reopenTabAfter: 0,
                    tool: ServiceTool.Inspection, onComplete: () =>
                    {
                        svc.RunUnderInspection(0, out string fb);
                        ShowFooter(fb);
                        RefreshAll();
                    });
            });
            _mechStatusText = CreateText("MechStatus", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(636f, -84f), new Vector2(696f, 54f), 16, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject listRoot = CreateRect("FaultList", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -148f), new Vector2(1332f, 396f), new Color(0.05f, 0.08f, 0.13f, 0.72f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            VerticalLayoutGroup vlg = listRoot.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f; vlg.padding = new RectOffset(14, 14, 10, 10);
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            _faultListContent = listRoot.transform;

            _faultRows.Clear();
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                GameObject row = new GameObject($"FaultRow_{i}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                row.transform.SetParent(_faultListContent, false);
                LayoutElement le = row.GetComponent<LayoutElement>();
                le.preferredHeight = 68f; le.minHeight = 68f;
                Image rBg = row.GetComponent<Image>();
                rBg.sprite = OurWorldUiKit.PillSprite; rBg.type = Image.Type.Sliced; rBg.color = CardBg;

                Text lbl = CreateText("Lbl", row.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(20f, 0f), new Vector2(660f, 0f), 16, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
                lbl.rectTransform.pivot = new Vector2(0f, 0.5f);

                Button altBtn = CreateButton("AftermarketBtn", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-478f, 0f), new Vector2(290f, 50f), new Color(0.46f, 0.40f, 0.30f, 1f),
                    string.Empty, 15, TextLight, out Text altTxt);
                altBtn.onClick.AddListener(() => DoStage(idx, 1));

                Button actBtn = CreateButton("FixBtn", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-166f, 0f), new Vector2(310f, 50f), AccentOrange,
                    string.Empty, 15, new Color(0.05f, 0.08f, 0.10f, 1f), out Text actTxt, out Image actBg);
                actBtn.onClick.AddListener(() => DoStage(idx, 0));

                _faultRows.Add(new FaultRowWidgets { Root = row, Label = lbl, ActionBtn = actBtn, ActionTxt = actTxt, ActionBg = actBg, AltBtn = altBtn, AltTxt = altTxt });
            }

            // Click-type torque wrench: needle sweeps, LOCK in the green band. Red ends = loose / stripped thread.
            _torqueBarRoot = CreateRect("TorqueMiniGame", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -556f), new Vector2(1332f, 104f), new Color(0.08f, 0.14f, 0.22f, 0.96f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            OurWorldUiKit.AddHairlineBorder(_torqueBarRoot.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.45f));

            _torquePromptTxt = CreateText("TorquePrompt", _torqueBarRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -8f), new Vector2(920f, 30f), 16, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject track = CreateRect("TorqueTrack", _torqueBarRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 16f), new Vector2(880f, 34f), new Color(0.04f, 0.06f, 0.10f, 0.96f), OurWorldUiKit.PillSprite, pivotTopLeft: false);
            RectTransform trackRt = (RectTransform)track.transform;
            trackRt.pivot = new Vector2(0f, 0f);
            trackRt.anchoredPosition = new Vector2(24f, 16f);

            AddTorqueZone(track.transform, 0f, 0.18f, new Color(0.86f, 0.24f, 0.22f, 0.85f));
            AddTorqueZone(track.transform, 0.18f, 0.37f, new Color(0.92f, 0.66f, 0.18f, 0.70f));
            AddTorqueZone(track.transform, 0.37f, 0.63f, new Color(0.18f, 0.86f, 0.46f, 0.90f));
            AddTorqueZone(track.transform, 0.63f, 0.84f, new Color(0.92f, 0.66f, 0.18f, 0.70f));
            AddTorqueZone(track.transform, 0.84f, 1f, new Color(0.86f, 0.24f, 0.22f, 0.85f));

            GameObject needle = new GameObject("Needle", typeof(RectTransform), typeof(Image));
            needle.transform.SetParent(track.transform, false);
            _torqueNeedleRt = (RectTransform)needle.transform;
            _torqueNeedleRt.anchorMin = new Vector2(0.5f, 0f); _torqueNeedleRt.anchorMax = new Vector2(0.5f, 1f);
            _torqueNeedleRt.sizeDelta = new Vector2(10f, 10f);
            needle.GetComponent<Image>().color = Color.white;

            Button lockBtn = CreateButton("TorqueLockBtn", _torqueBarRoot.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-200f, 0f), new Vector2(350f, 64f), AccentGreen,
                "🔧 TIK! — TORKLA", 19, new Color(0.04f, 0.08f, 0.10f, 1f), out _);
            lockBtn.onClick.AddListener(CompleteTorqueMiniGame);
            _torqueBarRoot.SetActive(false);
        }

        private static void AddTorqueZone(Transform track, float from, float to, Color col)
        {
            GameObject z = new GameObject("Zone", typeof(RectTransform), typeof(Image));
            z.transform.SetParent(track, false);
            RectTransform rt = (RectTransform)z.transform;
            rt.anchorMin = new Vector2(from, 0.1f); rt.anchorMax = new Vector2(to, 0.9f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            z.GetComponent<Image>().color = col;
        }

        /// <summary>Row button: option 0 = main action (OEM part / next stage / torque), 1 = aftermarket part.</summary>
        private void DoStage(int row, int option)
        {
            int faultIdx = row >= 0 && row < _rowToFault.Length ? _rowToFault[row] : -1;
            var svc = KuzeyyakaAutoServiceComplex.Instance;
            CustomerServiceJob job = svc != null ? svc.GetJob(0) : null;
            if (job == null || faultIdx < 0 || faultIdx >= job.Faults.Count) return;
            AcceptFromMenu(0);
            MechanicPartFault f = job.Faults[faultIdx];
            if (svc.IsLiftMoving(0) || (!f.NeedsLift && !svc.IsLiftDown(0)))
            {
                ShowFooter(IsEn ? "Lower the lift and let it stop first." : "Önce lifti indir ve durmasını bekle.");
                return;
            }
            if (option == 0 && KuzeyyakaAutoServiceComplex.StageIsTorque(f))
            {
                if (f.NeedsLift && !svc.IsLiftUp(0))
                {
                    ShowFooter(IsEn ? "Raise the lift first!" : "Önce lifti kaldır!");
                    return;
                }
                BeginTorqueMiniGame(faultIdx);
                return;
            }
            if (f.NeedsLift && !svc.IsLiftUp(0))
            {
                ShowFooter(IsEn ? "Raise the lift first!" : "Önce lifti kaldır!");
                return;
            }
            GetFaultWorkSpot(f, out Vector3 standPos, out Vector3 lookPos, out bool crouch, out Color fxCol);
            string[] stages = KuzeyyakaAutoServiceComplex.StageNames(f.Id, IsEn);
            string stageLbl = f.Stage >= 0 && f.Stage < stages.Length ? stages[f.Stage] : (IsEn ? f.NameEn : f.NameTr);
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                standPos, lookPos, $"🔧 {stageLbl}...", fxCol, crouch, 1.75f, reopenTabAfter: 0,
                tool: StageTool(f), hood: UsesCover(f), onComplete: () =>
                {
                    if (svc.GetJob(0) != job || job.Faults[faultIdx].Stage != f.Stage) return; // already done from the world
                    svc.TryAdvanceStage(0, faultIdx, option, 0.5f, out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                });
        }

        internal static ServiceTool StageTool(MechanicPartFault f) => f.Id switch
        {
            "mod_paint" => f.Stage == 0 ? ServiceTool.Pad : ServiceTool.Paint,
            "mod_tint" => ServiceTool.Pad,
            "mod_ecu" => ServiceTool.Scanner,
            _ => ServiceTool.Ratchet
        };

        internal static bool UsesCover(MechanicPartFault f) =>
            f.Id is "plugs" or "battery" or "turbo";

        internal static void GetFaultWorkSpot(MechanicPartFault f, out Vector3 standPos, out Vector3 lookPos, out bool crouch, out Color fxCol)
        {
            Vector3 bay = KuzeyyakaAutoServiceComplex.Bay1Pos;
            float lift = KuzeyyakaAutoServiceComplex.Instance.IsLiftUp(0) ? KuzeyyakaAutoServiceComplex.LiftTopY : 0;
            crouch = false;
            fxCol = f.IsTuningMod ? AccentGold : AccentOrange;
            switch (f.Id)
            {
                case "mod_paint":
                case "mod_tint":
                    standPos = bay+new Vector3(-1.69f,0,.28f);
                    lookPos = bay+new Vector3(-.93f,.92f,.25f);
                    if (f.Id == "mod_tint") { lookPos.y = 1.23f; fxCol = AccentBlue; }
                    else fxCol = f.Stage==2 ? f.TargetPaintColor : Color.white;
                    break;
                case "mod_spoiler":
                    standPos = bay+new Vector3(0,0,-2.68f);
                    lookPos = bay+new Vector3(0,1.15f,-1.93f);
                    break;
                case "oil":
                case "mod_neon":
                    standPos = bay+new Vector3(-1.49f,0,.59f);
                    lookPos = bay+new Vector3(-.68f,.21f,.58f);
                    break;
                case "brakes":
                case "susp":
                case "mod_rims":
                case "mod_lower":
                    standPos = bay+new Vector3(-1.67f,0,1.38f);
                    lookPos = bay+new Vector3(-.93f,.4f,1.38f);
                    break;
                case "battery": // front-left corner of the engine bay
                    standPos = bay+new Vector3(-1.45f,0,1.98f);
                    lookPos = bay+new Vector3(-.62f,1.13f,1.98f);
                    break;
                case "plugs": // coil packs on top of the engine
                    standPos = bay+new Vector3(-1.42f,0,1.5f);
                    lookPos = bay+new Vector3(-.45f,1.21f,1.5f);
                    break;
                case "turbo": // charge pipe behind the engine
                    standPos = bay+new Vector3(-1.42f,0,1.12f);
                    lookPos = bay+new Vector3(-.55f,1.1f,1.1f);
                    break;
                case "mod_ecu": // OBD-II port under the dash
                    standPos = bay+new Vector3(-1.48f,0,.45f);
                    lookPos = bay+new Vector3(-.78f,.86f,.48f);
                    fxCol = AccentBlue;
                    break;
                default:
                    standPos = bay+new Vector3(-1.42f,0,1.64f);
                    lookPos = bay+new Vector3(-.51f,1.19f,1.61f);
                    break;
            }
            lookPos.y += lift;
            crouch = lookPos.y < .8f;
        }

        private void BeginTorqueMiniGame(int faultIdx)
        {
            var svc = KuzeyyakaAutoServiceComplex.Instance;
            CustomerServiceJob job = svc != null ? svc.GetJob(0) : null;
            if (job == null || faultIdx < 0 || faultIdx >= job.Faults.Count || job.Faults[faultIdx].IsFixed) return;

            _torqueFaultIdx = faultIdx;
            _torquePhase = 0f;
            MechanicPartFault f = job.Faults[faultIdx];
            string nm = IsEn ? f.NameEn : f.NameTr;
            if (_torquePromptTxt != null)
            {
                _torquePromptTxt.text = IsEn
                    ? $"🔧 TORQUE WRENCH · {KuzeyyakaAutoServiceComplex.StageNames(f.Id, true)[f.Stage]} — lock in GREEN (+25%). Red = loose / stripped!"
                    : $"🔧 TORK ANAHTARI · {KuzeyyakaAutoServiceComplex.StageNames(f.Id, false)[f.Stage]} — YEŞİLDE kilitle (+%25). Kırmızı = gevşek / yalama!";
            }
            if (_torqueBarRoot != null) _torqueBarRoot.SetActive(true);
            GameFeelAudio.PlayUiClick();
        }

        private void CompleteTorqueMiniGame()
        {
            var svc = KuzeyyakaAutoServiceComplex.Instance;
            if (_torqueFaultIdx < 0 || svc == null) return;
            float t = Mathf.PingPong(_torquePhase, 1f);
            int idx = _torqueFaultIdx;
            CustomerServiceJob job = svc.GetJob(0);
            if (job == null || idx >= job.Faults.Count) return;

            MechanicPartFault f = job.Faults[idx];
            _torqueFaultIdx = -1;
            if (_torqueBarRoot != null) _torqueBarRoot.SetActive(false);

            GetFaultWorkSpot(f, out Vector3 standPos, out Vector3 lookPos, out bool crouch, out Color fxCol);
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                standPos, lookPos,
                IsEn ? $"🔧 Torquing Bolts ({f.NameEn})..." : $"🔧 Tork Anahtarıyla Sıkılıyor ({f.NameTr})...",
                fxCol, crouch, 1.65f, reopenTabAfter: 0,
                tool: StageTool(f), hood: UsesCover(f), onComplete: () =>
                {
                    if (svc.GetJob(0) != job || job.Faults[idx].Stage != f.Stage) return; // already done from the world
                    svc.TryAdvanceStage(0, idx, 0, t, out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                });
        }

        private void BuildCarWashTab(Transform parent)
        {
            GameObject hdrBar = CreateRect("WashHdr", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(1332f, 74f), CardBg, OurWorldUiKit.PillSprite, pivotTopLeft: true);

            _washHeaderText = CreateText("WashHdrTxt", hdrBar.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(22f, 0f), new Vector2(960f, 0f), 17, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _washHeaderText.rectTransform.pivot = new Vector2(0f, 0.5f);

            _deliverWashBtn = CreateButton("DeliverWashBtn", hdrBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-165f, 0f), new Vector2(300f, 50f), AccentGreen,
                string.Empty, 17, new Color(0.04f, 0.08f, 0.10f, 1f), out _deliverWashText);
            _deliverWashBtn.onClick.AddListener(() =>
            {
                if (KuzeyyakaAutoServiceComplex.Instance != null)
                {
                    AcceptFromMenu(1);
                    if (KuzeyyakaAutoServiceComplex.Instance.TryDeliverCompletedCar(1, out _, out string fb)) Close();
                    ShowFooter(fb);
                    RefreshAll();
                }
            });

            GameObject cleanTrack = CreateRect("WashCleanTrack", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -82f), new Vector2(1332f, 16f), new Color(0.05f, 0.09f, 0.15f, 0.92f), OurWorldUiKit.PillSprite, pivotTopLeft: true);
            GameObject cleanFillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            cleanFillGo.transform.SetParent(cleanTrack.transform, false);
            RectTransform cfRt = (RectTransform)cleanFillGo.transform;
            cfRt.anchorMin = Vector2.zero; cfRt.anchorMax = new Vector2(0f, 1f);
            cfRt.offsetMin = Vector2.zero; cfRt.offsetMax = Vector2.zero;
            _washCleanFill = cleanFillGo.GetComponent<Image>();
            _washCleanFill.color = AccentBlue;

            string[] tools = { "🫧 Köpük (tüm araç)", "🧤 Yıkama Eldiveni", "💦 Tazyikli Su", "🧽 Kurulama Havlusu", "✨ Seramik Cila" };
            for (int i = 0; i < 5; i++)
            {
                int tIdx = i;
                Button tb = CreateButton($"WashTool_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * 268f, -106f), new Vector2(256f, 52f), CardBg,
                    tools[i], 16, TextLight, out Text tl, out Image tbg, pivotTopLeft: true);
                _washToolBgs[i] = tbg; _washToolLabels[i] = tl;
                tb.onClick.AddListener(() =>
                {
                    _selectedWashTool = tIdx;
                    GameFeelAudio.PlayUiClick();
                    var svc = KuzeyyakaAutoServiceComplex.Instance;
                    if (tIdx == 0 && svc != null && svc.GetBayState(1) == ServiceBayState.ParkedWaiting)
                    {
                        AcceptFromMenu(1);
                        Vector3 bay2 = KuzeyyakaAutoServiceComplex.Bay2Pos;
                        AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                            bay2 + new Vector3(-2.05f, 0f, 0.85f),
                            bay2 + new Vector3(-.96f, .85f, .25f),
                            IsEn ? "🫧 Spraying Snow Foam..." : "🫧 Tüm Araca Aktif Köpük Sıkılıyor...",
                            Color.white, crouchForLowWork: false, workDuration: 1.65f, reopenTabAfter: 1,
                            tool: ServiceTool.Foam, onComplete: () =>
                            {
                                svc.TryWashZone(1, -1, 0, out string fb);
                                ShowFooter(fb);
                                RefreshAll();
                            });
                        return;
                    }
                    RefreshAll();
                });
            }

            for (int i = 0; i < 8; i++)
            {
                int zIdx = i;
                int row = i / 4;
                int col = i % 4;
                Button zb = CreateButton($"WashZone_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(col * 338f, -170f - row * 162f), new Vector2(318f, 150f), CardBg,
                    string.Empty, 16, TextLight, out Text zl, out Image zbg, pivotTopLeft: true);
                _washZoneBgs[i] = zbg; _washZoneLabels[i] = zl;
                zb.onClick.AddListener(() =>
                {
                    var svc = KuzeyyakaAutoServiceComplex.Instance;
                    if (svc == null || svc.GetBayState(1) != ServiceBayState.ParkedWaiting) return;
                    AcceptFromMenu(1);
                    GetWashZoneSpot(zIdx, out Vector3 standPos, out Vector3 lookPos, out bool crouch);
                    Color fxCol = _selectedWashTool == 0 ? Color.white
                                : _selectedWashTool == 4 ? AccentGold
                                : AccentBlue;
                    string actLbl = _selectedWashTool == 0 ? (IsEn ? "🫧 Foaming panel..." : "🫧 Köpük sıkılıyor...")
                                  : _selectedWashTool == 1 ? (IsEn ? "🧤 Scrubbing with wash mitt..." : "🧤 Eldivenle fırçalanıyor...")
                                  : _selectedWashTool == 2 ? (IsEn ? "💦 Pressure rinsing..." : "💦 Tazyikli suyla durulanıyor...")
                                  : _selectedWashTool == 3 ? (IsEn ? "🧽 Drying with microfiber..." : "🧽 Mikrofiber bezle kurulanıyor...")
                                  : (IsEn ? "✨ Applying ceramic wax..." : "✨ Seramik cila uygulanıyor...");
                    AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                        standPos, lookPos, actLbl, fxCol, crouch, 1.45f, reopenTabAfter: 1,
                        tool: WashTool(_selectedWashTool), onComplete: () =>
                        {
                            svc.TryWashZone(1, zIdx, _selectedWashTool, out string fb);
                            ShowFooter(fb);
                            RefreshAll();
                        });
                });
            }

            string[] extras = { "🧹 İç Süpürge", "🪟 Cam Temizliği", "🛞 Lastik Parlatıcı" };
            for (int i = 0; i < 3; i++)
            {
                int eIdx = i;
                Button eb = CreateButton($"WashExtra_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * 300f, -500f), new Vector2(288f, 52f), CardBg,
                    extras[i], 16, TextLight, out Text el, out Image ebg, pivotTopLeft: true);
                _washExtraBgs[i] = ebg; _washExtraLabels[i] = el;
                eb.onClick.AddListener(() =>
                {
                    var svc = KuzeyyakaAutoServiceComplex.Instance;
                    if (svc == null || svc.GetBayState(1) != ServiceBayState.ParkedWaiting) return;
                    AcceptFromMenu(1);
                    Vector3 bay2 = KuzeyyakaAutoServiceComplex.Bay2Pos;
                    Vector3 standPos = eIdx == 0 ? bay2 + new Vector3(-1.85f, 0f, 0.10f)
                                     : eIdx == 1 ? bay2 + new Vector3(-1.85f, 0f, 0.65f)
                                     :             bay2 + new Vector3( 1.85f, 0f, 1.20f);
                    Vector3 lookPos  = eIdx == 2 ? bay2 + new Vector3(0.8f, 0.35f, 1.20f)
                                     :             bay2 + new Vector3(0f, 1.05f, 0.25f);
                    string lbl = eIdx == 0 ? (IsEn ? "🧹 Vacuuming interior..." : "🧹 İç mekan süpürülüyor...")
                               : eIdx == 1 ? (IsEn ? "🪟 Polishing windows..." : "🪟 Camlar parlatılıyor...")
                               :             (IsEn ? "🛞 Applying tire shine..." : "🛞 Lastik parlatıcı sürülüyor...");
                    AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                        standPos, lookPos, lbl, eIdx == 2 ? AccentGold : AccentBlue,
                        crouchForLowWork: eIdx == 2, workDuration: 1.50f, reopenTabAfter: 1,
                        tool: ServiceTool.Pad, onComplete: () =>
                        {
                            svc.TryWashExtra(1, eIdx, out string fb);
                            if (!string.IsNullOrEmpty(fb)) ShowFooter(fb);
                            RefreshAll();
                        });
                });
            }
            _washPackageText = CreateText("WashPackage", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(912f, -500f), new Vector2(420f, 52f), 15, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
            _washHintText = CreateText("WashHint", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -560f), new Vector2(1332f, 40f), 15, FontStyle.Italic, new Color(0.75f, 0.85f, 0.95f, 1f), TextAnchor.MiddleLeft);
        }

        private void BuildUpgradesTab(Transform parent)
        {
            float cardW = 430f; float cardH = 190f;
            Button u1 = CreateButton("UpgObd", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(cardW, cardH), new Color(0.10f, 0.26f, 0.36f, 0.96f),
                string.Empty, 19, TextLight, out _obdUpgTxt, pivotTopLeft: true);
            u1.onClick.AddListener(() => TryBuyUpgrade(0));

            Button u2 = CreateButton("UpgWash", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(cardW + 21f, 0f), new Vector2(cardW, cardH), new Color(0.10f, 0.30f, 0.28f, 0.96f),
                string.Empty, 19, TextLight, out _washUpgTxt, pivotTopLeft: true);
            u2.onClick.AddListener(() => TryBuyUpgrade(1));

            Button u3 = CreateButton("UpgDyno", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2((cardW + 21f) * 2f, 0f), new Vector2(cardW, cardH), new Color(0.34f, 0.20f, 0.12f, 0.96f),
                string.Empty, 19, TextLight, out _dynoUpgTxt, pivotTopLeft: true);
            u3.onClick.AddListener(() => TryBuyUpgrade(2));

            // Real-Money Micro-IAP Cosmetic Pack (₺14,99 Gold Chrome & Rainbow Foam)
            Button iapChrome = CreateButton("IapGoldChrome", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -220f), new Vector2(1332f, 128f), new Color(0.40f, 0.28f, 0.08f, 0.96f),
                string.Empty, 20, AccentGold, out _iapChromeTxt, pivotTopLeft: true);
            iapChrome.onClick.AddListener(() => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.AutoGoldChromeKitId));
        }

        private void TryBuyUpgrade(int which)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            if (which == 0)
            {
                if (d.hasProObdScanner) { ShowFooter("Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(480)) { ShowFooter("480 ₺ gerekiyor!"); return; }
                d.hasProObdScanner = true;
                ShowFooter("🔍 Pro OBD-II Cihazı kuruldu! Tüm tamir gelirleri +%15 arttı!");
            }
            else if (which == 1)
            {
                if (d.hasProWashCannon) { ShowFooter("Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(520)) { ShowFooter("520 ₺ gerekiyor!"); return; }
                d.hasProWashCannon = true;
                ShowFooter("💦 Yüksek Basınçlı Köpük Makinesi kuruldu! Tek hamlede tertemiz yıkama!");
            }
            else
            {
                if (d.hasDynoTuningBench) { ShowFooter("Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(1150)) { ShowFooter("1.150 ₺ gerekiyor!"); return; }
                d.hasDynoTuningBench = true;
                ShowFooter("🔥 Dyno & Stage-1 ECU Tezgâhı kuruldu! VIP Modifiye müşterileri artık sıraya giriyor!");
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
            KuzeyyakaAutoServiceComplex.GetMechanicLevel(out int lv, out int cxp, out int nxp);

            _titleText.text = en ? "🔧 Kuzeyyaka Auto Service, Tuning & Pro Car Wash" : "🔧 Kuzeyyaka Oto Servis, Modifiye & Oto Yıkama";
            _subText.text = en
                ? $"Master Mechanic Lv.{lv} ({cxp}/{nxp} XP) · Repaired: {(d != null ? d.totalServiceCarsCompleted : 0)} · Hand-Washed: {(d != null ? d.totalCarsHandWashed : 0)} · Revenue: {(d != null ? d.mechanicTotalRevenue : 0)} ₺"
                : $"Usta Seviye Sv.{lv} ({cxp}/{nxp} XP) · Tamir: {(d != null ? d.totalServiceCarsCompleted : 0)} · Yıkama: {(d != null ? d.totalCarsHandWashed : 0)} · Toplam Ciro: {(d != null ? d.mechanicTotalRevenue : 0)} ₺";
            _moneyText.text = $"{money} ₺";

            if (_activeTab == 0) RefreshMechanicTab(en);
            else if (_activeTab == 1) RefreshCarWashTab(en);
            else if (_activeTab == 2) RefreshUpgradesTab(d, en);
            else RefreshMyCarTab(d, en);
        }

        private void RefreshMechanicTab(bool en)
        {
            var svc = KuzeyyakaAutoServiceComplex.Instance;
            ServiceBayState st = svc != null ? svc.GetBayState(0) : ServiceBayState.Cooldown;
            CustomerServiceJob job = svc != null ? svc.GetJob(0) : null;

            if (st != ServiceBayState.ParkedWaiting || job == null)
            {
                _mechHeaderText.text = st == ServiceBayState.DrivingIn
                    ? (en ? "🚗 New customer car is driving into Bay 1 right now..." : "🚗 Yeni müşteri aracı yoldan gelip Lift 1'e yanaşıyor...")
                    : (st == ServiceBayState.DrivingOut
                        ? (en ? "🚗 Customer is driving away! Next car arriving soon..." : "🚗 Müşteri aracıyla ayrılıyor! Bir sonraki müşteri yolda...")
                        : (en ? "⏳ Waiting for next customer car to drive in..." : "⏳ Bir sonraki müşteri aracının gelmesi bekleniyor..."));
                _obdBtn.interactable = false;
                _obdBtnText.text = en ? "Wait for Car..." : "Araç Bekleniyor...";
                _deliverMechBtn.interactable = false;
                _deliverMechText.text = en ? "Deliver Car" : "Aracı Teslim Et";
                _liftBtn.interactable = false; _liftBtnText.text = en ? "⬆ Lift" : "⬆ Lift";
                _inspectBtn.interactable = false; _inspectBtnText.text = en ? "🔦 Under-car Inspection" : "🔦 Alt Muayene";
                _mechStatusText.text = string.Empty;
                for (int i = 0; i < _faultRows.Count; i++) _faultRows[i].Root.SetActive(false);
                if (_torqueBarRoot != null && _torqueFaultIdx >= 0) { _torqueFaultIdx = -1; _torqueBarRoot.SetActive(false); }
                return;
            }

            int open = 0, fixedCnt = 0, totalPay = 0, hiddenGuess = 0;
            for (int i = 0; i < job.Faults.Count; i++)
            {
                MechanicPartFault f = job.Faults[i];
                if (!f.Discovered) { hiddenGuess++; continue; }
                if (f.IsFixed) fixedCnt++; else open++;
                totalPay += f.LaborPayTl;
            }

            totalPay = Mathf.RoundToInt(totalPay * KuzeyyakaAutoServiceComplex.RepairLaborScale);

            string hpStr = job.TunedHp > job.BaseHp ? $"{job.BaseHp}→{job.TunedHp} HP" : $"{job.BaseHp} HP";
            string complaint = en ? job.ComplaintEn : job.ComplaintTr;
            string verdict = job.Verified ? (en ? "  ✓ checked" : "  ✓ kontrol tamam")
                : !job.Accepted ? (en ? "  · new job" : "  · yeni iş") : string.Empty;
            _mechHeaderText.text = $"{job.CustomerName} · {job.CarModel} ({hpStr}){verdict}\n🗣 \"{complaint}\"";

            _obdBtn.interactable = !job.IsObdScanned;
            _obdBtnText.text = job.IsObdScanned
                ? (en ? "✓ OBD-II Scanned" : "✓ OBD-II Tarandı")
                : (en ? "🔍 Run OBD-II Scan" : "🔍 OBD-II Arıza Tara");

            bool liftUp = svc.IsLiftUp(0), liftDown = svc.IsLiftDown(0), moving = svc.IsLiftMoving(0);
            _liftBtn.interactable = !moving;
            _liftBtnText.text = moving ? (en ? "⏳ Lift moving..." : "⏳ Lift hareket ediyor...")
                : (liftUp ? (en ? "⬇ Lower Lift" : "⬇ Lifti İndir") : (en ? "⬆ Raise Lift" : "⬆ Lifti Kaldır"));
            _inspectBtn.interactable = !job.IsInspected;
            _inspectBtnText.text = job.IsInspected
                ? (en ? "✓ Under-car Inspected" : "✓ Alt Muayene Yapıldı")
                : (liftUp ? (en ? "🔦 Inspect Under Car" : "🔦 Alt Takımı Muayene Et") : (en ? "🔦 Inspect (raise lift)" : "🔦 Muayene (lift kaldır)"));

            int sat = Mathf.RoundToInt(job.Satisfaction);
            string satIcon = sat >= 85 ? "😊" : (sat >= 65 ? "😐" : "😠");
            _mechStatusText.text = en
                ? $"{satIcon} Satisfaction {sat}% · Work order {fixedCnt}/{fixedCnt + open} · ~{totalPay} ₺" + (job.StrippedBolts > 0 ? $" · stripped bolts {job.StrippedBolts}" : string.Empty)
                : $"{satIcon} Memnuniyet %{sat} · İş emri {fixedCnt}/{fixedCnt + open} · ~{totalPay} ₺" + (job.StrippedBolts > 0 ? $" · yalama cıvata {job.StrippedBolts}" : string.Empty);

            bool complete = svc.IsJobComplete(0, out string missing);
            bool canCheck = !job.Verified && job.IsObdScanned && open == 0 && liftDown && !moving;
            _deliverMechBtn.interactable = complete || canCheck;
            _deliverMechText.text = complete ? (en ? $"✅ Deliver (~{totalPay} ₺)" : $"✅ Teslim Et (~{totalPay} ₺)")
                : canCheck ? (en ? "🔎 Final Check" : "🔎 Son Kontrol")
                : !liftDown && open == 0 && job.IsObdScanned ? (en ? "⬇ Lower lift to deliver" : "⬇ Teslim için lifti indir")
                : (en ? $"✅ Deliver (~{totalPay} ₺)" : $"✅ Teslim Et (~{totalPay} ₺)");
            if (!complete && job.IsObdScanned && job.IsInspected) ShowHintIfIdle("➡ " + missing);

            int row = 0;
            for (int i = 0; i < job.Faults.Count && row < _faultRows.Count; i++)
            {
                MechanicPartFault f = job.Faults[i];
                if (!f.Discovered) continue;
                FaultRowWidgets w = _faultRows[row];
                // Row widgets map to fault index i (listeners were bound to the row index, so keep order compact).
                w.Root.SetActive(true);
                _rowToFault[row] = i;
                string nm = en ? f.NameEn : f.NameTr;
                string sym = en ? f.SymptomEn : f.SymptomTr;
                string code = string.IsNullOrEmpty(f.ObdCode) ? "" : $"[{f.ObdCode}] ";
                string liftTag = f.NeedsLift ? (en ? " [LIFT]" : " [LİFT]") : string.Empty;
                string partTag = f.Aftermarket ? (en ? " · aftermarket" : " · yan sanayi") : string.Empty;
                w.Label.text = f.IsFixed
                    ? (f.IsPerfectFix ? $"⚡ {code}{nm} ✓ (+{Mathf.RoundToInt(f.LaborPayTl * KuzeyyakaAutoServiceComplex.RepairLaborScale)} ₺){partTag}" : $"✓ {code}{nm} ✓ (+{Mathf.RoundToInt(f.LaborPayTl * KuzeyyakaAutoServiceComplex.RepairLaborScale)} ₺){partTag}")
                    : $"{(f.IsTuningMod ? "★" : "⚠")} {code}{nm}{liftTag}\n{sym} · +{Mathf.RoundToInt(f.LaborPayTl * KuzeyyakaAutoServiceComplex.RepairLaborScale)} ₺";
                w.Label.color = f.IsFixed ? AccentGreen : (f.IsTuningMod ? AccentGold : TextLight);

                bool partStage = KuzeyyakaAutoServiceComplex.StageIsPart(f);
                bool blocked = !f.IsFixed && (f.NeedsLift ? !liftUp : !liftDown);
                w.ActionBtn.interactable = !f.IsFixed && !blocked && !moving;
                w.ActionBg.color = f.IsFixed ? new Color(0.14f, 0.34f, 0.22f, 0.9f) : (f.IsTuningMod ? AccentGold : AccentOrange);
                string stage = KuzeyyakaAutoServiceComplex.StageLabel(f, en);
                w.ActionTxt.text = f.IsFixed ? (en ? "Done ✓" : "Tamamlandı ✓")
                    : blocked && !f.NeedsLift ? (en ? "Lower lift" : "Lifti indir")
                    : blocked ? (en ? "⬆ Needs lift up" : "⬆ Lift kalkmalı")
                    : partStage ? (f.IsTuningMod ? $"{stage} (-{f.PartCostTl} ₺)" : (en ? $"OEM part (-{f.PartCostTl} ₺)" : $"Orijinal parça (-{f.PartCostTl} ₺)"))
                    : stage;

                bool showAlt = partStage && !f.IsTuningMod && !blocked;
                w.AltBtn.gameObject.SetActive(showAlt);
                if (showAlt)
                {
                    int alt = KuzeyyakaAutoServiceComplex.AftermarketCost(f);
                    w.AltTxt.text = en ? $"Aftermarket (-{alt} ₺, mood -)" : $"Yan sanayi (-{alt} ₺, memnuniyet -)";
                }
                row++;
            }
            for (; row < _faultRows.Count; row++) { _faultRows[row].Root.SetActive(false); _rowToFault[row] = -1; }

            if (!job.IsObdScanned || !job.IsInspected)
            {
                // show a hint row describing what still needs diagnosing
                string hint = !job.IsObdScanned && !job.IsInspected
                    ? (en ? "🧰 Diagnose first: OBD-II scan finds stored codes, lift + inspection finds worn parts." : "🧰 Önce teşhis: OBD-II kayıtlı kodları, lift + alt muayene aşınmış parçaları bulur.")
                    : (!job.IsObdScanned
                        ? (en ? "🧰 OBD-II scan not done yet — electronic faults may be hiding." : "🧰 OBD-II taraması yapılmadı, elektronik arızalar gizli olabilir.")
                        : (en ? "🧰 Under-car not inspected — skipping it risks a comeback!" : "🧰 Alt muayene yapılmadı, atlarsan müşteri geri dönebilir!"));
                ShowHintIfIdle(hint);
            }
        }

        /// <summary>Working a car from the menu is the same as accepting the job in the world (same CustomerServiceJob).</summary>
        private static void AcceptFromMenu(int bay) => KuzeyyakaAutoServiceComplex.Instance?.AcceptJob(bay);

        private void ShowHintIfIdle(string hint)
        {
            if (_footerText != null && string.IsNullOrEmpty(_footerText.text)) _footerText.text = hint;
        }

        private void RefreshCarWashTab(bool en)
        {
            for (int i = 0; i < 5; i++)
            {
                bool active = i == _selectedWashTool;
                _washToolBgs[i].color = active ? AccentBlue : CardBg;
                _washToolLabels[i].color = active ? new Color(0.04f, 0.08f, 0.12f, 1f) : TextLight;
            }

            var svc = KuzeyyakaAutoServiceComplex.Instance;
            ServiceBayState st = svc != null ? svc.GetBayState(1) : ServiceBayState.Cooldown;
            CustomerServiceJob job = svc != null ? svc.GetJob(1) : null;

            if (st != ServiceBayState.ParkedWaiting || job == null || job.WashZones == null)
            {
                _washHeaderText.text = st == ServiceBayState.DrivingIn
                    ? (en ? "🚗 Muddy customer car is driving into Wash Bay 2..." : "🚗 Çamurlu müşteri aracı yoldan gelip Yıkama Peronu'na giriyor...")
                    : (en ? "🚗 Next muddy customer arriving..." : "🚗 Sıradaki çamurlu müşteri yolda...");
                _deliverWashBtn.interactable = false;
                _deliverWashText.text = en ? "Wait for Car..." : "Araç Bekleniyor...";
                for (int i = 0; i < 8; i++) { _washZoneBgs[i].color = CardBg; _washZoneLabels[i].text = "—"; }
                for (int i = 0; i < 3; i++) { _washExtraBgs[i].color = CardBg; }
                _washPackageText.text = string.Empty;
                _washHintText.text = string.Empty;
                return;
            }

            bool pro = SaveManager.Instance != null && SaveManager.Instance.Data.hasProWashCannon;
            float dwellNeed = KuzeyyakaAutoServiceComplex.FoamDwellSeconds(pro);
            float now = Time.realtimeSinceStartup;
            int washed = 0, waxed = 0;
            for (int i = 0; i < job.WashZones.Length; i++)
            {
                if (KuzeyyakaAutoServiceComplex.IsWashed(job.WashZones[i])) washed++;
                if (job.WashZones[i] == WashZoneState.Waxed) waxed++;
            }
            int cleanPct = job.GetCleanlinessPct();
            int progress = KuzeyyakaAutoServiceComplex.GetWashProgressPct(job);
            int cleanPanels = 0;
            for (int i = 0; i < job.WashZones.Length; i++)
                if (KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, i) == WashPanelStage.Clean) cleanPanels++;
            if (_washCleanFill != null)
            {
                _washCleanFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress / 100f), 1f);
                _washCleanFill.color = progress >= 100 ? AccentGold : (progress >= 75 ? AccentGreen : AccentBlue);
            }

            int sat = Mathf.RoundToInt(job.Satisfaction);
            string pkg = KuzeyyakaAutoServiceComplex.PackageName(job.WashPackage, en);
            _washHeaderText.text = en
                ? $"{job.CustomerName} · {job.CarModel} · 📋 {pkg}\nProgress {progress}% · Quality {cleanPct}% · Waxed {waxed}/8 · Satisfaction {sat}%"
                : $"{job.CustomerName} · {job.CarModel} · 📋 {pkg}\nİlerleme %{progress} · Kalite %{cleanPct} · Cila {waxed}/8 · Memnuniyet %{sat}";

            bool washComplete = svc.IsJobComplete(1, out string washMissing);
            _deliverWashBtn.interactable = washComplete;
            _deliverWashText.text = en ? $"✅ Deliver ({cleanPanels}/8 clean)" : $"✅ Teslim Et ({cleanPanels}/8 temiz)";

            for (int i = 0; i < 8; i++)
            {
                WashZoneState z = job.WashZones[i];
                string nm = en ? job.WashZoneNamesEn[i] : job.WashZoneNamesTr[i];
                bool heavy = job.HeavyMud[i];
                bool streak = job.Streaked[i];
                switch (z)
                {
                    case WashZoneState.Dirty:
                        _washZoneBgs[i].color = heavy ? new Color(0.28f, 0.17f, 0.09f, 0.96f) : new Color(0.36f, 0.24f, 0.14f, 0.96f);
                        _washZoneLabels[i].text = $"🟤 {nm}\n" + (heavy ? (en ? "CAKED MUD (foam + mitt)" : "KURU ÇAMUR (köpük + eldiven)") : (en ? "DIRTY (foam)" : "KİRLİ (köpük)"));
                        break;
                    case WashZoneState.Foamed:
                        float left = dwellNeed - (now - job.FoamAt[i]);
                        if (!job.Scrubbed[i])
                        {
                            _washZoneBgs[i].color = new Color(0.48f, 0.58f, 0.70f, 0.96f);
                            _washZoneLabels[i].text = $"🫧 {nm}\n" + (en ? "FOAMED (scrub)" : "KÖPÜKLÜ (ov)");
                        }
                        else
                        {
                            string dwell = left > 0f ? (en ? $"dwell {left:0.0}s" : $"bekle {left:0.0} sn") : (en ? "rinse" : "durula");
                            _washZoneBgs[i].color = left > 0f ? new Color(0.55f, 0.62f, 0.70f, 0.96f) : new Color(0.62f, 0.74f, 0.84f, 0.96f);
                            _washZoneLabels[i].text = $"🧤 {nm}\n" + (en ? "SCRUBBED" : "OVULMUŞ") + $" ({dwell})";
                        }
                        break;
                    case WashZoneState.Rinsed:
                        _washZoneBgs[i].color = streak ? new Color(0.46f, 0.38f, 0.24f, 0.96f) : new Color(0.12f, 0.44f, 0.56f, 0.96f);
                        _washZoneLabels[i].text = streak ? $"⚠ {nm}\n" + (en ? "STREAKS (re-foam)" : "İZ KALDI (tekrar köpük)") : $"💧 {nm}\n" + (en ? "RINSED (dry it)" : "DURULANMIŞ (kurula)");
                        break;
                    case WashZoneState.Dried:
                        _washZoneBgs[i].color = streak ? new Color(0.46f, 0.38f, 0.24f, 0.96f) : new Color(0.14f, 0.40f, 0.36f, 0.98f);
                        _washZoneLabels[i].text = $"🧽 {nm}\n" + (streak ? (en ? "dry but streaky" : "kuru ama izli") : (en ? "CLEAN (wax optional)" : "TEMİZ (cila yapılabilir)"));
                        break;
                    default:
                        _washZoneBgs[i].color = new Color(0.14f, 0.50f, 0.30f, 0.98f);
                        _washZoneLabels[i].text = $"✨ {nm}\n" + (en ? "SHOWROOM SHINE!" : "AYNA GİBİ PARLAK!");
                        break;
                }
            }

            bool[] done = { job.Vacuumed, job.GlassDone, job.TireShine };
            bool[] needed = { job.PackageNeedsInterior, job.PackageNeedsInterior, job.PackageNeedsDetail };
            for (int i = 0; i < 3; i++)
            {
                _washExtraBgs[i].color = done[i] ? new Color(0.14f, 0.50f, 0.30f, 0.98f) : (needed[i] ? new Color(0.50f, 0.34f, 0.10f, 0.98f) : CardBg);
                _washExtraLabels[i].color = TextLight;
            }
            _washPackageText.text = en
                ? $"📋 Package: {pkg}\n" + (job.WashPackage == 0 ? "exterior only (extras = tip)" : (job.WashPackage == 1 ? "needs vacuum + glass" : "vacuum + glass + tyres + full wax"))
                : $"📋 Paket: {pkg}\n" + (job.WashPackage == 0 ? "sadece dış (ekstra = bahşiş)" : (job.WashPackage == 1 ? "süpürge + cam gerekli" : "süpürge + cam + lastik + tam cila"));
            _washHintText.text = en
                ? "Dirty → Foam → Scrub (mitt) → Rinse → Dry = Clean · wax on dry paint." + (washComplete ? string.Empty : "  ➡ " + washMissing)
                : "Kirli → Köpükle → Ov (eldiven) → Durula → Kurula = Temiz · kuru boyaya cila." + (washComplete ? string.Empty : "  ➡ " + washMissing);
        }

        private void RefreshUpgradesTab(SaveData d, bool en)
        {
            bool obd  = d != null && d.hasProObdScanner;
            bool wash = d != null && d.hasProWashCannon;
            bool dyno = d != null && d.hasDynoTuningBench;

            _obdUpgTxt.text = obd
                ? (en ? "🔍 Pro OBD-II Scanner\n✓ INSTALLED (+15% Pay)" : "🔍 Pro OBD-II Arıza Cihazı\n✓ KURULU (+%15 Gelir)")
                : (en ? "🔍 Pro OBD-II Scanner\n480 ₺ · +15% all repair payouts" : "🔍 Pro OBD-II Arıza Cihazı\n480 ₺ · Tüm tamir gelirleri +%15");

            _washUpgTxt.text = wash
                ? (en ? "💦 Pro Pressure Cannon\n✓ INSTALLED (2x Wash Speed)" : "💦 Yüksek Basınçlı Köpük Makinesi\n✓ KURULU (Tek Hamlede Temiz)")
                : (en ? "💦 Pro Pressure Cannon\n520 ₺ · Foam & rinse in 1 click!" : "💦 Yüksek Basınçlı Köpük Makinesi\n520 ₺ · Tek tıkla köpük + durulama!");

            _dynoUpgTxt.text = dyno
                ? (en ? "🔥 Dyno & Stage-1 ECU Bench\n✓ INSTALLED (VIP Mods Active)" : "🔥 Dyno & Stage-1 ECU Tezgâhı\n✓ KURULU (VIP Modifiye Aktif)")
                : (en ? "🔥 Dyno & Stage-1 ECU Bench\n1,150 ₺ · Unlocks VIP ECU mods!" : "🔥 Dyno & Stage-1 ECU Tezgâhı\n1.150 ₺ · VIP ECU siparişleri!");

            var iap = OurWorldIapManager.Instance;
            string pChrome = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.AutoGoldChromeKitId) : "₺14,99";
            bool ownsChrome = OurWorldIapManager.IsOwned(OurWorldIapCatalog.AutoGoldChromeKitId);
            if (_iapChromeTxt != null)
                _iapChromeTxt.text = ownsChrome
                    ? (en ? "👑 Gold Chrome Finish & Rainbow Foam Pack (Cosmetic)\n✓ OWNED & ACTIVE IN YOUR GARAGE" : "👑 Altın Krom Kaplama & Gökkuşağı Köpük Paketi (Kozmetik)\n✓ SAHİPSİN & SERVİSİNDE AKTİF")
                    : (en ? $"👑 Gold Chrome Finish & Rainbow Foam Pack (Cosmetic)\nStand out with luxury Gold Chrome & Rainbow Foam · {pChrome}" : $"👑 Altın Krom Kaplama & Gökkuşağı Köpük Paketi (Kozmetik)\nServisinde özel Altın Krom ve Gökkuşağı Köpük görünümü · {pChrome}");
        }

        // =====================================================================
        // TAB 3: PLAYER OWN CAR PERMANENT CUSTOMIZER ("🚘 Aracım")
        // =====================================================================
        private void BuildMyCarTab(Transform parent)
        {
            GameObject hdr = CreateRect("MyCarHdr", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(1332f, 68f), CardBg, OurWorldUiKit.PillSprite, pivotTopLeft: true);
            _myCarStatusTxt = CreateText("MyCarStatus", hdr.transform, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(24f, 0f), new Vector2(-48f, 0f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
            _myCarStatusTxt.rectTransform.pivot = new Vector2(0f, 0.5f);

            // Row 0: Boya (6 renk, 600 ₺)
            GameObject r0 = CreateMyCarRow(parent, "Row_Paint", -84f, "🎨 Boya (600 ₺)");
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                Color c = PlayerCarCustomizer.PaintColors[i];
                Color txtCol = (c.r * 0.3f + c.g * 0.6f + c.b * 0.1f) > 0.55f ? new Color(0.06f, 0.08f, 0.10f) : TextLight;
                _paintBtns[i] = CreateButton($"Paint_{i}", r0.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(395f + i * 158f, 0f), new Vector2(148f, 54f), c,
                    PlayerCarCustomizer.PaintNamesTr[i], 15, txtCol, out _paintBtnTxts[i]);
                _paintBtns[i].onClick.AddListener(() => TryBuyMyCarPaint(idx));
            }

            // Row 1: Jant (3 stil, 450 ₺)
            GameObject r1 = CreateMyCarRow(parent, "Row_Rims", -186f, "🛞 Jant (450 ₺)");
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Color c = PlayerCarCustomizer.RimColors[i];
                Color txtCol = (c.r * 0.3f + c.g * 0.6f + c.b * 0.1f) > 0.55f ? new Color(0.06f, 0.08f, 0.10f) : TextLight;
                _rimBtns[i] = CreateButton($"Rim_{i}", r1.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(455f + i * 310f, 0f), new Vector2(292f, 54f), c,
                    PlayerCarCustomizer.RimNamesTr[i], 17, txtCol, out _rimBtnTxts[i]);
                _rimBtns[i].onClick.AddListener(() => TryBuyMyCarRims(idx));
            }

            // Row 2: Neon (4 renk, 350 ₺)
            GameObject r2 = CreateMyCarRow(parent, "Row_Neon", -288f, "💡 Neon (350 ₺)");
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Color c = PlayerCarCustomizer.NeonColors[i];
                Color txtCol = (c.r * 0.3f + c.g * 0.6f + c.b * 0.1f) > 0.55f ? new Color(0.06f, 0.08f, 0.10f) : TextLight;
                _neonBtns[i] = CreateButton($"Neon_{i}", r2.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(430f + i * 234f, 0f), new Vector2(220f, 54f), c,
                    PlayerCarCustomizer.NeonNamesTr[i], 16, txtCol, out _neonBtnTxts[i]);
                _neonBtns[i].onClick.AddListener(() => TryBuyMyCarNeon(idx));
            }

            // Row 3: Basık (400 ₺)
            GameObject r3 = CreateMyCarRow(parent, "Row_Lowered", -390f, "⬇ Basık Süspansiyon (400 ₺)");
            _loweredBtn = CreateButton("BuyLowered", r3.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-210f, 0f), new Vector2(380f, 54f), AccentOrange,
                string.Empty, 17, new Color(0.05f, 0.08f, 0.10f), out _loweredBtnTxt, out _loweredBtnBg);
            _loweredBtn.onClick.AddListener(TryBuyMyCarLowered);

            // Row 4: Cam Filmi (250 ₺)
            GameObject r4 = CreateMyCarRow(parent, "Row_Tinted", -492f, "🕶 Cam Filmi (250 ₺)");
            _tintedBtn = CreateButton("BuyTinted", r4.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-210f, 0f), new Vector2(380f, 54f), AccentOrange,
                string.Empty, 17, new Color(0.05f, 0.08f, 0.10f), out _tintedBtnTxt, out _tintedBtnBg);
            _tintedBtn.onClick.AddListener(TryBuyMyCarTint);
        }

        private GameObject CreateMyCarRow(Transform parent, string name, float yOffset, string title)
        {
            GameObject row = CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, yOffset), new Vector2(1332f, 86f), CardBg, OurWorldUiKit.PillSprite, pivotTopLeft: true);
            Text lbl = CreateText("Title", row.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(24f, 0f), new Vector2(280f, 0f), 18, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            lbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            lbl.text = title;
            return row;
        }

        private static SedanVehicleController GetPlayerCar()
        {
            if (PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan != null)
                return PlayerModeController.Instance.PlayerSedan;
            return FindAnyObjectByType<SedanVehicleController>();
        }

        private static bool IsPlayerCarNearLift1(out SedanVehicleController car, out float distMeters)
        {
            car = GetPlayerCar();
            if (car == null) { distMeters = 999f; return false; }
            Vector3 p = car.transform.position;
            Vector3 bay1 = KuzeyyakaAutoServiceComplex.Bay1Pos;
            distMeters = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(bay1.x, bay1.z));
            return distMeters <= 6.0f;
        }

        private void RefreshMyCarTab(SaveData d, bool en)
        {
            bool near = IsPlayerCarNearLift1(out _, out float dist);
            if (_myCarStatusTxt != null)
            {
                _myCarStatusTxt.text = near
                    ? (en ? "✅ Your car is parked at Lift 1! Select permanent upgrades:" : "✅ Aracın Lift 1'de! Kalıcı modifiye seç:")
                    : (en ? $"⚠ Bring your car to Lift 1 ({dist:0.0} m away — max 6 m)" : $"⚠ Aracını Lift 1'e getir ({dist:0.0} m uzakta — 6 m yakına park et)");
                _myCarStatusTxt.color = near ? AccentGreen : AccentGold;
            }

            int pIdx = d != null ? d.playerCarPaintIdx : -1;
            for (int i = 0; i < 6; i++)
            {
                if (_paintBtns[i] == null) continue;
                bool selected = pIdx == i;
                _paintBtns[i].interactable = near && !selected;
                _paintBtnTxts[i].text = selected ? $"✓ {PlayerCarCustomizer.PaintNamesTr[i]}" : PlayerCarCustomizer.PaintNamesTr[i];
            }

            int rIdx = d != null ? d.playerRimsIdx : -1;
            for (int i = 0; i < 3; i++)
            {
                if (_rimBtns[i] == null) continue;
                bool selected = rIdx == i;
                _rimBtns[i].interactable = near && !selected;
                _rimBtnTxts[i].text = selected ? $"✓ {PlayerCarCustomizer.RimNamesTr[i]}" : PlayerCarCustomizer.RimNamesTr[i];
            }

            int nIdx = d != null ? d.playerNeonIdx : -1;
            for (int i = 0; i < 4; i++)
            {
                if (_neonBtns[i] == null) continue;
                bool selected = nIdx == i;
                _neonBtns[i].interactable = near && !selected;
                _neonBtnTxts[i].text = selected ? $"✓ {PlayerCarCustomizer.NeonNamesTr[i]}" : PlayerCarCustomizer.NeonNamesTr[i];
            }

            bool lowered = d != null && d.playerCarLowered;
            if (_loweredBtn != null)
            {
                _loweredBtn.interactable = near && !lowered;
                _loweredBtnBg.color = lowered ? new Color(0.14f, 0.36f, 0.24f, 0.96f) : AccentOrange;
                _loweredBtnTxt.text = lowered ? "✓ Basık Uygulandı" : "Basık Uygula (400 ₺)";
            }

            bool tinted = d != null && d.playerCarTinted;
            if (_tintedBtn != null)
            {
                _tintedBtn.interactable = near && !tinted;
                _tintedBtnBg.color = tinted ? new Color(0.14f, 0.36f, 0.24f, 0.96f) : AccentOrange;
                _tintedBtnTxt.text = tinted ? "✓ Cam Filmi Uygulandı" : "Cam Filmi Uygula (250 ₺)";
            }
        }

        internal static ServiceTool WashTool(int index) => index == 0 ? ServiceTool.Foam :
            index == 2 ? ServiceTool.Water : ServiceTool.Pad;

        internal static void GetWashZoneSpot(int zoneIdx, out Vector3 standPos, out Vector3 lookPos, out bool crouch)
        {
            Vector3 bay2 = KuzeyyakaAutoServiceComplex.Bay2Pos;
            crouch = zoneIdx == 4 || zoneIdx == 5 || zoneIdx == 7;
            switch (zoneIdx)
            {
                case 0: // Hood
                    standPos = bay2 + new Vector3(-1.85f, 0f, 1.55f);
                    lookPos  = bay2 + new Vector3(-.49f,1.10f,1.35f);
                    break;
                case 1: // Roof
                    standPos = bay2 + new Vector3(-1.85f, 0f, -0.10f);
                    lookPos  = bay2 + new Vector3(-.48f,1.63f,-.1f);
                    break;
                case 2: // Left Doors
                    standPos = bay2 + new Vector3(-1.90f, 0f, 0.00f);
                    lookPos  = bay2 + new Vector3(-.99f, .78f, 0);
                    break;
                case 3: // Right Doors
                    standPos = bay2 + new Vector3(1.90f, 0f, 0.00f);
                    lookPos  = bay2 + new Vector3(.99f,.78f,0);
                    break;
                case 4: // Front Bumper
                    standPos = bay2 + new Vector3(0f, 0f, 2.95f);
                    lookPos  = bay2 + new Vector3(0,.52f,2.25f);
                    break;
                case 5: // Rear Bumper
                    standPos = bay2 + new Vector3(0f, 0f, -2.95f);
                    lookPos  = bay2 + new Vector3(0,.52f,-2.25f);
                    break;
                case 6: // Trunk
                    standPos = bay2 + new Vector3(0f, 0f, -2.85f);
                    lookPos  = bay2 + new Vector3(0,1.1f,-1.88f);
                    break;
                default: // 7: Rims & Skirts
                    standPos = bay2 + new Vector3(1.90f, 0f, 1.10f);
                    lookPos  = bay2 + new Vector3(0.85f, 0.35f, 1.05f);
                    break;
            }
        }

        private void TryBuyMyCarPaint(int idx)
        {
            if (!IsPlayerCarNearLift1(out SedanVehicleController car, out _)) { ShowFooter("Aracını Lift 1'e getir!"); return; }
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.playerCarPaintIdx == idx) return;
            if (d.money < 600) { ShowFooter("Boya için 600 ₺ gerekiyor!"); return; }

            Vector3 standPos = car.transform.TransformPoint(new Vector3(-1.85f, 0f, 0.35f));
            Vector3 lookPos  = car.transform.TransformPoint(new Vector3(-.95f, 0.95f, 0.20f));
            Color col = PlayerCarCustomizer.PaintColors[idx];
            string nm = PlayerCarCustomizer.PaintNamesTr[idx];
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                standPos, lookPos, $"🎨 {nm} boya püskürtülüyor...", col,
                crouchForLowWork: false, workDuration: 1.95f, reopenTabAfter: 3,
                tool: ServiceTool.Paint, onComplete: () =>
                {
                    if (!SaveManager.Instance.TrySpend(600)) { ShowFooter("Boya için 600 ₺ gerekiyor!"); return; }
                    d.playerCarPaintIdx = idx;
                    SaveManager.Instance.Save();
                    if (car != null)
                    {
                        PlayerCarCustomizer.ApplyTo(car.gameObject);
                        GameFeelAudio.SpawnBurst(car.transform.position + Vector3.up * 1.2f, col, count: 18, spread: 0.75f);
                    }
                    GameFeelAudio.PlayMilestoneFanfare();
                    ShowFooter($"🎨 Aracın {nm} boyandı!");
                    RefreshAll();
                });
        }

        private void TryBuyMyCarRims(int idx)
        {
            if (!IsPlayerCarNearLift1(out SedanVehicleController car, out _)) { ShowFooter("Aracını Lift 1'e getir!"); return; }
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.playerRimsIdx == idx) return;
            if (d.money < 450) { ShowFooter("Jant için 450 ₺ gerekiyor!"); return; }

            Vector3 standPos = car.transform.TransformPoint(new Vector3(-1.80f, 0f, 1.25f));
            Vector3 lookPos  = car.transform.TransformPoint(new Vector3(-0.75f, 0.38f, 1.25f));
            Color col = PlayerCarCustomizer.RimColors[idx];
            string nm = PlayerCarCustomizer.RimNamesTr[idx];
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                standPos, lookPos, $"🛞 {nm} jantlar takılıyor...", col,
                crouchForLowWork: true, workDuration: 1.95f, reopenTabAfter: 3,
                onComplete: () =>
                {
                    if (!SaveManager.Instance.TrySpend(450)) { ShowFooter("Jant için 450 ₺ gerekiyor!"); return; }
                    d.playerRimsIdx = idx;
                    SaveManager.Instance.Save();
                    if (car != null)
                    {
                        PlayerCarCustomizer.ApplyTo(car.gameObject);
                        GameFeelAudio.SpawnBurst(car.transform.position + Vector3.up * 0.6f, col, count: 16, spread: 0.65f);
                    }
                    GameFeelAudio.PlayMilestoneFanfare();
                    ShowFooter($"🛞 {nm} jantlar takıldı!");
                    RefreshAll();
                });
        }

        private void TryBuyMyCarNeon(int idx)
        {
            if (!IsPlayerCarNearLift1(out SedanVehicleController car, out _)) { ShowFooter("Aracını Lift 1'e getir!"); return; }
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.playerNeonIdx == idx) return;
            if (d.money < 350) { ShowFooter("Neon için 350 ₺ gerekiyor!"); return; }

            Vector3 standPos = car.transform.TransformPoint(new Vector3(-1.80f, 0f, 0.0f));
            Vector3 lookPos  = car.transform.TransformPoint(new Vector3(-0.55f, 0.24f, 0.0f));
            Color col = PlayerCarCustomizer.NeonColors[idx];
            string nm = PlayerCarCustomizer.NeonNamesTr[idx];
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                standPos, lookPos, $"💡 {nm} alt neon monte ediliyor...", col,
                crouchForLowWork: true, workDuration: 1.85f, reopenTabAfter: 3,
                onComplete: () =>
                {
                    if (!SaveManager.Instance.TrySpend(350)) { ShowFooter("Neon için 350 ₺ gerekiyor!"); return; }
                    d.playerNeonIdx = idx;
                    SaveManager.Instance.Save();
                    if (car != null)
                    {
                        PlayerCarCustomizer.ApplyTo(car.gameObject);
                        GameFeelAudio.SpawnBurst(car.transform.position + Vector3.up * 0.4f, col, count: 18, spread: 0.75f);
                    }
                    GameFeelAudio.PlayMilestoneFanfare();
                    ShowFooter($"💡 {nm} alt neon takıldı!");
                    RefreshAll();
                });
        }

        private void TryBuyMyCarLowered()
        {
            if (!IsPlayerCarNearLift1(out SedanVehicleController car, out _)) { ShowFooter("Aracını Lift 1'e getir!"); return; }
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.playerCarLowered) return;
            if (d.money < 400) { ShowFooter("Basık süspansiyon için 400 ₺ gerekiyor!"); return; }

            Vector3 standPos = car.transform.TransformPoint(new Vector3(1.80f, 0f, 1.20f));
            Vector3 lookPos  = car.transform.TransformPoint(new Vector3(0.75f, 0.40f, 1.20f));
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                standPos, lookPos, "⬇ Coilover süspansiyon alçaltılıyor...", AccentOrange,
                crouchForLowWork: true, workDuration: 1.95f, reopenTabAfter: 3,
                onComplete: () =>
                {
                    if (!SaveManager.Instance.TrySpend(400)) { ShowFooter("Basık süspansiyon için 400 ₺ gerekiyor!"); return; }
                    d.playerCarLowered = true;
                    SaveManager.Instance.Save();
                    if (car != null)
                    {
                        PlayerCarCustomizer.ApplyTo(car.gameObject);
                        GameFeelAudio.SpawnBurst(car.transform.position + Vector3.up * 0.5f, AccentOrange, count: 16, spread: 0.65f);
                    }
                    GameFeelAudio.PlayMilestoneFanfare();
                    ShowFooter("⬇ Basık süspansiyon (-7 cm) uygulandı!");
                    RefreshAll();
                });
        }

        private void TryBuyMyCarTint()
        {
            if (!IsPlayerCarNearLift1(out SedanVehicleController car, out _)) { ShowFooter("Aracını Lift 1'e getir!"); return; }
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.playerCarTinted) return;
            if (d.money < 250) { ShowFooter("Cam filmi için 250 ₺ gerekiyor!"); return; }

            Vector3 standPos = car.transform.TransformPoint(new Vector3(-1.75f, 0f, -0.15f));
            Vector3 lookPos  = car.transform.TransformPoint(new Vector3(-0.65f, 1.18f, -0.15f));
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(
                standPos, lookPos, "🕶 Koyu cam filmi çekiliyor...", AccentBlue,
                crouchForLowWork: false, workDuration: 1.80f, reopenTabAfter: 3,
                tool: ServiceTool.Pad, onComplete: () =>
                {
                    if (!SaveManager.Instance.TrySpend(250)) { ShowFooter("Cam filmi için 250 ₺ gerekiyor!"); return; }
                    d.playerCarTinted = true;
                    SaveManager.Instance.Save();
                    if (car != null)
                    {
                        PlayerCarCustomizer.ApplyTo(car.gameObject);
                        GameFeelAudio.SpawnBurst(car.transform.position + Vector3.up * 1.3f, AccentBlue, count: 16, spread: 0.65f);
                    }
                    GameFeelAudio.PlayMilestoneFanfare();
                    ShowFooter("🕶 Koyu cam filmi uygulandı!");
                    RefreshAll();
                });
        }

        private void ShowFooter(string msg)
        {
            if (!IsOpen && PlayerModeController.Instance) PlayerModeController.Instance.RaiseStatusMessage(msg);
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
