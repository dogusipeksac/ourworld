using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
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

        private int _activeTab; // 0 = Mechanic Bay 1, 1 = Car Wash Bay 2, 2 = Upgrades
        private int _selectedWashTool; // 0 = Foam, 1 = Rinse, 2 = Ceramic Wax

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;

        private Text _titleText;
        private Text _subText;
        private Text _moneyText;
        private Text _footerText;

        private readonly Image[] _tabBgs = new Image[3];
        private readonly Text[] _tabLabels = new Text[3];
        private readonly GameObject[] _tabBodies = new GameObject[3];

        // Tab 0: Mechanic & Tuning
        private Text _mechHeaderText;
        private Button _obdBtn;
        private Text _obdBtnText;
        private Button _deliverMechBtn;
        private Text _deliverMechText;
        private Transform _faultListContent;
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
        private readonly Image[] _washToolBgs = new Image[3];
        private readonly Text[] _washToolLabels = new Text[3];
        private readonly Image[] _washZoneBgs = new Image[8];
        private readonly Text[] _washZoneLabels = new Text[8];
        private Button _deliverWashBtn;
        private Text _deliverWashText;

        // Tab 2: Workshop Upgrades
        private Text _obdUpgTxt;
        private Text _washUpgTxt;
        private Text _dynoUpgTxt;
        private Text _iapChromeTxt;

        private float _refreshTimer;

        private struct FaultRowWidgets
        {
            public GameObject Root;
            public Text Label;
            public Button ActionBtn;
            public Text ActionTxt;
            public Image ActionBg;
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
                _torquePhase += dt * 2.55f;
                float t = Mathf.PingPong(_torquePhase, 1f);
                _torqueNeedleRt.anchorMin = new Vector2(t, 0f);
                _torqueNeedleRt.anchorMax = new Vector2(t, 1f);
            }

            _refreshTimer += dt;
            if (_refreshTimer >= 0.75f)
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
            SelectTab(Mathf.Clamp(initialTab, 0, 2));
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

        private void SelectTab(int tab)
        {
            _activeTab = tab;
            for (int i = 0; i < 3; i++)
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
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("AutoServiceModalRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero; rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject card = CreateRect("Card", _panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 870f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.62f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentOrange, heightPx: 140f, alpha: 0.14f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentOrange.r, AccentOrange.g, AccentOrange.b, 0.36f));

            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -14f), new Vector2(880f, 38f), 28, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _subText = CreateText("Sub", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -52f), new Vector2(960f, 26f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject walletPill = CreateRect("WalletPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-108f, -44f), new Vector2(190f, 44f), new Color(0.18f, 0.16f, 0.10f, 0.96f), OurWorldUiKit.PillSprite);
            _moneyText = CreateText("Money", walletPill.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 22, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            Button closeBtn = CreateButton("CloseBtn", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-42f, -44f), new Vector2(54f, 44f), new Color(0.55f, 0.18f, 0.20f, 0.95f),
                "✕", 22, TextLight, out _);
            closeBtn.onClick.AddListener(Close);

            string[] tabs = { "🔧 Tamir & Modifiye (Lift 1)", "💦 Oto Yıkama (Peron 2)", "🏭 Servis Ekipmanları" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button tb = CreateButton($"Tab_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f + i * 350f, -110f), new Vector2(336f, 48f), CardBg,
                    tabs[i], 19, TextLight, out Text tl, out Image tbg);
                _tabBgs[i] = tbg; _tabLabels[i] = tl;
                tb.onClick.AddListener(() => SelectTab(idx));
            }

            for (int i = 0; i < 3; i++)
            {
                _tabBodies[i] = CreateRect($"TabBody_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f, -148f), new Vector2(1332f, 666f), Color.clear, null, pivotTopLeft: true);
            }

            BuildMechanicTab(_tabBodies[0].transform);
            BuildCarWashTab(_tabBodies[1].transform);
            BuildUpgradesTab(_tabBodies[2].transform);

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
                new Vector2(22f, 0f), new Vector2(720f, 0f), 19, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _mechHeaderText.rectTransform.pivot = new Vector2(0f, 0.5f);

            _obdBtn = CreateButton("ObdScanBtn", hdrBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-430f, 0f), new Vector2(270f, 50f), AccentBlue,
                string.Empty, 17, new Color(0.04f, 0.08f, 0.12f, 1f), out _obdBtnText);
            _obdBtn.onClick.AddListener(() =>
            {
                if (KuzeyyakaAutoServiceComplex.Instance != null && KuzeyyakaAutoServiceComplex.Instance.RunObdScan(0))
                {
                    ShowFooter(IsEn ? "🔍 OBD-II Scan complete! Faulty parts revealed." : "🔍 OBD-II taraması tamamlandı! Arızalı parçalar listelendi.");
                    RefreshAll();
                }
            });

            _deliverMechBtn = CreateButton("DeliverMechBtn", hdrBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-146f, 0f), new Vector2(268f, 50f), AccentGreen,
                string.Empty, 17, new Color(0.04f, 0.08f, 0.10f, 1f), out _deliverMechText);
            _deliverMechBtn.onClick.AddListener(() =>
            {
                if (KuzeyyakaAutoServiceComplex.Instance != null)
                {
                    KuzeyyakaAutoServiceComplex.Instance.TryDeliverCompletedCar(0, out _, out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                }
            });

            // Scrollable Fault & Tuning list
            GameObject listRoot = CreateRect("FaultList", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -86f), new Vector2(1332f, 456f), new Color(0.05f, 0.08f, 0.13f, 0.72f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            VerticalLayoutGroup vlg = listRoot.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f; vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            _faultListContent = listRoot.transform;

            _faultRows.Clear();
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                GameObject row = new GameObject($"FaultRow_{i}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                row.transform.SetParent(_faultListContent, false);
                LayoutElement le = row.GetComponent<LayoutElement>();
                le.preferredHeight = 66f; le.minHeight = 66f;
                Image rBg = row.GetComponent<Image>();
                rBg.sprite = OurWorldUiKit.PillSprite; rBg.type = Image.Type.Sliced; rBg.color = CardBg;

                Text lbl = CreateText("Lbl", row.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(22f, 0f), new Vector2(900f, 0f), 17, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
                lbl.rectTransform.pivot = new Vector2(0f, 0.5f);

                Button actBtn = CreateButton("FixBtn", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-170f, 0f), new Vector2(300f, 48f), AccentOrange,
                    string.Empty, 16, new Color(0.05f, 0.08f, 0.10f, 1f), out Text actTxt, out Image actBg);
                actBtn.onClick.AddListener(() => BeginTorqueMiniGame(idx));

                _faultRows.Add(new FaultRowWidgets { Root = row, Label = lbl, ActionBtn = actBtn, ActionTxt = actTxt, ActionBg = actBg });
            }

            // Interactive Torque Wrench Precision Bar (bottom of Bay 1 tab)
            _torqueBarRoot = CreateRect("TorqueMiniGame", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -554f), new Vector2(1332f, 102f), new Color(0.08f, 0.14f, 0.22f, 0.96f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            OurWorldUiKit.AddHairlineBorder(_torqueBarRoot.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.45f));

            _torquePromptTxt = CreateText("TorquePrompt", _torqueBarRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -10f), new Vector2(920f, 28f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject track = CreateRect("TorqueTrack", _torqueBarRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 18f), new Vector2(880f, 32f), new Color(0.04f, 0.06f, 0.10f, 0.96f), OurWorldUiKit.PillSprite, pivotTopLeft: false);
            RectTransform trackRt = (RectTransform)track.transform;
            trackRt.pivot = new Vector2(0f, 0f);
            trackRt.anchoredPosition = new Vector2(24f, 18f);

            // Green sweet-spot zone (0.37 .. 0.63)
            GameObject sweet = new GameObject("SweetSpot", typeof(RectTransform), typeof(Image));
            sweet.transform.SetParent(track.transform, false);
            RectTransform swRt = (RectTransform)sweet.transform;
            swRt.anchorMin = new Vector2(0.37f, 0.08f); swRt.anchorMax = new Vector2(0.63f, 0.92f);
            swRt.offsetMin = Vector2.zero; swRt.offsetMax = Vector2.zero;
            sweet.GetComponent<Image>().color = new Color(0.18f, 0.86f, 0.46f, 0.88f);

            // Moving needle
            GameObject needle = new GameObject("Needle", typeof(RectTransform), typeof(Image));
            needle.transform.SetParent(track.transform, false);
            _torqueNeedleRt = (RectTransform)needle.transform;
            _torqueNeedleRt.anchorMin = new Vector2(0.5f, 0f); _torqueNeedleRt.anchorMax = new Vector2(0.5f, 1f);
            _torqueNeedleRt.sizeDelta = new Vector2(10f, 8f);
            needle.GetComponent<Image>().color = AccentGold;

            Button lockBtn = CreateButton("TorqueLockBtn", _torqueBarRoot.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-200f, 0f), new Vector2(350f, 62f), AccentGreen,
                "⚡ TORKLA & MONTAJLA!", 19, new Color(0.04f, 0.08f, 0.10f, 1f), out _);
            lockBtn.onClick.AddListener(CompleteTorqueMiniGame);
            _torqueBarRoot.SetActive(false);
        }

        private void BeginTorqueMiniGame(int faultIdx)
        {
            var svc = KuzeyyakaAutoServiceComplex.Instance;
            CustomerServiceJob job = svc != null ? svc.GetJob(0) : null;
            if (job == null || !job.IsObdScanned || faultIdx < 0 || faultIdx >= job.Faults.Count || job.Faults[faultIdx].IsFixed) return;

            _torqueFaultIdx = faultIdx;
            _torquePhase = 0f;
            MechanicPartFault f = job.Faults[faultIdx];
            string nm = IsEn ? f.NameEn : f.NameTr;
            if (_torquePromptTxt != null)
            {
                _torquePromptTxt.text = IsEn
                    ? $"🔧 TORQUE WRENCH: Tap in the GREEN zone for {nm} (+25% Perfect Bonus!)"
                    : $"🔧 TORK ANAHTARI: {nm} için YEŞİL bölgede bas (+%25 Kusursuz İşçilik Bonusu!)";
            }
            if (_torqueBarRoot != null) _torqueBarRoot.SetActive(true);
            GameFeelAudio.PlayUiClick();
        }

        private void CompleteTorqueMiniGame()
        {
            if (_torqueFaultIdx < 0 || KuzeyyakaAutoServiceComplex.Instance == null) return;
            float t = Mathf.PingPong(_torquePhase, 1f);
            bool perfect = t >= 0.37f && t <= 0.63f;
            int idx = _torqueFaultIdx;
            _torqueFaultIdx = -1;
            if (_torqueBarRoot != null) _torqueBarRoot.SetActive(false);

            KuzeyyakaAutoServiceComplex.Instance.TryRepairFault(0, idx, out string fb, perfectTorque: perfect);
            ShowFooter(fb);
            RefreshAll();
        }

        private void BuildCarWashTab(Transform parent)
        {
            GameObject hdrBar = CreateRect("WashHdr", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(1332f, 74f), CardBg, OurWorldUiKit.PillSprite, pivotTopLeft: true);

            _washHeaderText = CreateText("WashHdrTxt", hdrBar.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(22f, 0f), new Vector2(920f, 0f), 19, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _washHeaderText.rectTransform.pivot = new Vector2(0f, 0.5f);

            _deliverWashBtn = CreateButton("DeliverWashBtn", hdrBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-165f, 0f), new Vector2(300f, 50f), AccentGreen,
                string.Empty, 18, new Color(0.04f, 0.08f, 0.10f, 1f), out _deliverWashText);
            _deliverWashBtn.onClick.AddListener(() =>
            {
                if (KuzeyyakaAutoServiceComplex.Instance != null)
                {
                    KuzeyyakaAutoServiceComplex.Instance.TryDeliverCompletedCar(1, out _, out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                }
            });

            // Live Cleanliness Progress Bar (0% .. 100%)
            GameObject cleanTrack = CreateRect("WashCleanTrack", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -84f), new Vector2(1332f, 18f), new Color(0.05f, 0.09f, 0.15f, 0.92f), OurWorldUiKit.PillSprite, pivotTopLeft: true);
            GameObject cleanFillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            cleanFillGo.transform.SetParent(cleanTrack.transform, false);
            RectTransform cfRt = (RectTransform)cleanFillGo.transform;
            cfRt.anchorMin = Vector2.zero; cfRt.anchorMax = new Vector2(0f, 1f);
            cfRt.offsetMin = Vector2.zero; cfRt.offsetMax = Vector2.zero;
            _washCleanFill = cleanFillGo.GetComponent<Image>();
            _washCleanFill.color = AccentBlue;

            // 3 Wash Tools bar
            string[] tools = { "1. 🫧 Köpük Tabancası", "2. 💦 Tazyikli Su", "3. ✨ Seramik Cila (+%40)" };
            for (int i = 0; i < 3; i++)
            {
                int tIdx = i;
                Button tb = CreateButton($"WashTool_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * 450f, -112f), new Vector2(432f, 54f), CardBg,
                    tools[i], 19, TextLight, out Text tl, out Image tbg, pivotTopLeft: true);
                _washToolBgs[i] = tbg; _washToolLabels[i] = tl;
                tb.onClick.AddListener(() => { _selectedWashTool = tIdx; GameFeelAudio.PlayUiClick(); RefreshAll(); });
            }

            // 8 Interactive Car Wash Zone Cards (2 rows x 4)
            for (int i = 0; i < 8; i++)
            {
                int zIdx = i;
                int row = i / 4;
                int col = i % 4;
                Button zb = CreateButton($"WashZone_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(col * 338f, -182f - row * 188f), new Vector2(318f, 168f), CardBg,
                    string.Empty, 18, TextLight, out Text zl, out Image zbg, pivotTopLeft: true);
                _washZoneBgs[i] = zbg; _washZoneLabels[i] = zl;
                zb.onClick.AddListener(() =>
                {
                    if (KuzeyyakaAutoServiceComplex.Instance != null)
                    {
                        KuzeyyakaAutoServiceComplex.Instance.TryWashZone(1, zIdx, _selectedWashTool, out string fb);
                        ShowFooter(fb);
                        RefreshAll();
                    }
                });
            }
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
            else RefreshUpgradesTab(d, en);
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
                        ? (en ? "🚗 Satisfied customer is driving away! Next car arriving soon..." : "🚗 Müşteri aracıyla ayrılıyor! Bir sonraki müşteri yolda...")
                        : (en ? "⏳ Waiting for next customer car to drive in..." : "⏳ Bir sonraki müşteri aracının gelmesi bekleniyor..."));
                _obdBtn.interactable = false;
                _obdBtnText.text = en ? "Wait for Car..." : "Araç Bekleniyor...";
                _deliverMechBtn.interactable = false;
                _deliverMechText.text = en ? "Deliver Car" : "Aracı Teslim Et";
                for (int i = 0; i < _faultRows.Count; i++) _faultRows[i].Root.SetActive(false);
                return;
            }

            int fixedCnt = 0;
            int totalPay = 0;
            for (int i = 0; i < job.Faults.Count; i++)
            {
                if (job.Faults[i].IsFixed) fixedCnt++;
                totalPay += job.Faults[i].LaborPayTl;
            }

            string hpStr = job.TunedHp > job.BaseHp ? $"{job.BaseHp}→{job.TunedHp} HP" : $"{job.BaseHp} HP";
            _mechHeaderText.text = en
                ? $"{job.CustomerName} · {job.CarModel} ({hpStr}) · {fixedCnt}/{job.Faults.Count} (~{totalPay} ₺)"
                : $"{job.CustomerName} · {job.CarModel} ({hpStr}) · İşlem: {fixedCnt}/{job.Faults.Count} (~{totalPay} ₺)";

            _obdBtn.interactable = !job.IsObdScanned;
            _obdBtnText.text = job.IsObdScanned
                ? (en ? "✓ OBD-II Scanned" : "✓ OBD-II Tarandı")
                : (en ? "🔍 Run OBD-II Scan" : "🔍 OBD-II Arıza Tara");

            _deliverMechBtn.interactable = job.IsObdScanned && fixedCnt >= job.Faults.Count;
            _deliverMechText.text = en ? $"✅ Deliver (+{totalPay} ₺)" : $"✅ Teslim Et (+{totalPay} ₺)";

            for (int i = 0; i < _faultRows.Count; i++)
            {
                if (!job.IsObdScanned || i >= job.Faults.Count)
                {
                    _faultRows[i].Root.SetActive(false);
                    continue;
                }
                _faultRows[i].Root.SetActive(true);
                MechanicPartFault f = job.Faults[i];
                string nm = en ? f.NameEn : f.NameTr;
                string sym = en ? f.SymptomEn : f.SymptomTr;
                string code = string.IsNullOrEmpty(f.ObdCode) ? "" : $"[{f.ObdCode}] ";
                string liftTag = f.NeedsLift ? (en ? " [LIFT]" : " [LİFT]") : string.Empty;
                _faultRows[i].Label.text = f.IsFixed
                    ? (f.IsPerfectFix ? $"⚡ {code}{nm} — %100 MÜKEMMEL (+{f.LaborPayTl} ₺)" : $"✓ {code}{nm} — %100 (+{f.LaborPayTl} ₺)")
                    : $"{(f.IsTuningMod ? "★" : "⚠")} {code}{nm}{liftTag} · {sym} (%{f.HealthPct} · +{f.LaborPayTl} ₺)";
                _faultRows[i].Label.color = f.IsFixed ? AccentGreen : (f.IsTuningMod ? AccentGold : TextLight);
                _faultRows[i].ActionBtn.interactable = !f.IsFixed;
                _faultRows[i].ActionBg.color = f.IsFixed ? new Color(0.14f, 0.34f, 0.22f, 0.9f) : (f.IsTuningMod ? AccentGold : AccentOrange);
                _faultRows[i].ActionTxt.text = f.IsFixed
                    ? (en ? "Completed ✓" : "Tamamlandı ✓")
                    : (en ? $"🔧 Torque & Fix (-{f.PartCostTl} ₺)" : $"🔧 Torkla & Tak (-{f.PartCostTl} ₺)");
            }
        }

        private void RefreshCarWashTab(bool en)
        {
            for (int i = 0; i < 3; i++)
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
                    : (en ? "🚗 Sparkling car driving out! Next muddy customer arriving..." : "🚗 Tertemiz araç ayrılıyor! Sıradaki çamurlu müşteri yolda...");
                _deliverWashBtn.interactable = false;
                _deliverWashText.text = en ? "Wait for Car..." : "Araç Bekleniyor...";
                for (int i = 0; i < 8; i++)
                {
                    _washZoneBgs[i].color = CardBg;
                    _washZoneLabels[i].text = "—";
                }
                return;
            }

            int rinsed = 0, waxed = 0;
            for (int i = 0; i < job.WashZones.Length; i++)
            {
                if (job.WashZones[i] >= WashZoneState.Rinsed) rinsed++;
                if (job.WashZones[i] == WashZoneState.Waxed) waxed++;
            }
            int cleanPct = job.GetCleanlinessPct();
            if (_washCleanFill != null)
            {
                _washCleanFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(cleanPct / 100f), 1f);
                _washCleanFill.color = cleanPct >= 100 ? AccentGold : (cleanPct >= 85 ? AccentGreen : AccentBlue);
            }

            _washHeaderText.text = en
                ? $"Customer: {job.CustomerName} · {job.CarModel} · Cleanliness: {cleanPct}% · Waxed: {waxed}/8"
                : $"Müşteri: {job.CustomerName} · {job.CarModel} · Temizlik: %{cleanPct} · Cila: {waxed}/8";

            _deliverWashBtn.interactable = rinsed >= job.WashZones.Length;
            _deliverWashText.text = waxed == job.WashZones.Length
                ? (en ? "✅ Deliver Showroom (+40% Tip!)" : "✅ Parlak Teslim (+%40 Bahşiş!)")
                : (en ? "✅ Deliver Clean Car" : "✅ Temiz Aracı Teslim Et");

            for (int i = 0; i < 8; i++)
            {
                WashZoneState z = job.WashZones[i];
                string nm = en ? job.WashZoneNamesEn[i] : job.WashZoneNamesTr[i];
                switch (z)
                {
                    case WashZoneState.Dirty:
                        _washZoneBgs[i].color = new Color(0.36f, 0.24f, 0.14f, 0.96f);
                        _washZoneLabels[i].text = $"🟤 {nm}\n" + (en ? "MUDDY (Apply Foam)" : "ÇAMURLU (Köpük Sık)");
                        break;
                    case WashZoneState.Foamed:
                        _washZoneBgs[i].color = new Color(0.56f, 0.68f, 0.78f, 0.96f);
                        _washZoneLabels[i].text = $"🫧 {nm}\n" + (en ? "FOAMED (Rinse Now)" : "KÖPÜKLÜ (Su Tut)");
                        break;
                    case WashZoneState.Rinsed:
                        _washZoneBgs[i].color = new Color(0.12f, 0.44f, 0.56f, 0.96f);
                        _washZoneLabels[i].text = $"💧 {nm}\n" + (en ? "CLEAN (Optional Wax)" : "TEMİZ (Cila Yap)");
                        break;
                    default:
                        _washZoneBgs[i].color = new Color(0.14f, 0.50f, 0.30f, 0.98f);
                        _washZoneLabels[i].text = $"✨ {nm}\n" + (en ? "SHOWROOM SHINE!" : "AYNA GİBİ PARLAK!");
                        break;
                }
            }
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
                : (en ? "🔥 Dyno & Stage-1 ECU Bench\n1,150 ₺ · Unlocks VIP +460 ₺ ECU mods!" : "🔥 Dyno & Stage-1 ECU Tezgâhı\n1.150 ₺ · VIP +460 ₺ ECU siparişleri!");

            var iap = OurWorldIapManager.Instance;
            string pChrome = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.AutoGoldChromeKitId) : "₺14,99";
            bool ownsChrome = OurWorldIapManager.IsOwned(OurWorldIapCatalog.AutoGoldChromeKitId);
            if (_iapChromeTxt != null)
                _iapChromeTxt.text = ownsChrome
                    ? (en ? "👑 Gold Chrome Finish & Rainbow Foam Pack (Cosmetic)\n✓ OWNED & ACTIVE IN YOUR GARAGE" : "👑 Altın Krom Kaplama & Gökkuşağı Köpük Paketi (Kozmetik)\n✓ SAHİPSİN & SERVİSİNDE AKTİF")
                    : (en ? $"👑 Gold Chrome Finish & Rainbow Foam Pack (Cosmetic)\nStand out with luxury Gold Chrome & Rainbow Foam · {pChrome}" : $"👑 Altın Krom Kaplama & Gökkuşağı Köpük Paketi (Kozmetik)\nServisinde özel Altın Krom ve Gökkuşağı Köpük görünümü · {pChrome}");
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
