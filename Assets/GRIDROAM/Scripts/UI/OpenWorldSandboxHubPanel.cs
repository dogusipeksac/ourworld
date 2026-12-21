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
    /// Flagship Illustrated Open-World Control Hub ("Şehir Merkezi / Open World Hub"):
    /// Gives instant 1-tap visual access to all 5 Open-World Sandbox Pillars:
    ///   Tab 0: Olaylar & Ulaşım (Street Events, Soft Wanted Patrol Fine, M5 Metro, Istanbul Dolmuş Shift)
    ///   Tab 1: Yarış & Tekne    (Aydos 1v1 Night Race, Night Sprint, Drift Attack, Lake Boat & Hidden Island)
    ///   Tab 2: İşletmeler       (Cafe, Döner Shop, Car Wash: Buy, Serve Orders, Upgrade, Hire Staff, Collect Cash)
    ///   Tab 3: Emlak            (Lake Cabin, Atlas Residence, Aydos Villa: Buy, Rest, Decor Upgrade, Rent Income)
    ///   Tab 4: Sosyal & Evcil   (6 Neighbor Contacts: Meet/Gift/Squad Invite + Adopt Dog/Cat, Play Fetch, Doghouse)
    ///   Tab 5: Keşif & Foto     (3 Parkour Courses, 8 Camera Photo Quests + Open Camera, 20/20 Hidden Memories)
    /// Zero plain-text cards — every tab, card, and action pairs crisp OurWorldItemIcons illustrations!
    /// </summary>
    public sealed class OpenWorldSandboxHubPanel : MonoBehaviour
    {
        public static OpenWorldSandboxHubPanel Instance { get; private set; }

        private GameObject _root;
        private RectTransform _content;
        private Text _titleText;
        private Text _balanceText;
        private Text _footerText;
        private readonly Button[] _tabBtns = new Button[6];
        private readonly Text[] _tabLabels = new Text[6];
        private int _activeTab;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_OpenWorldSandboxHub");
            DontDestroyOnLoad(go);
            go.AddComponent<OpenWorldSandboxHubPanel>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (_isOpen) PlayerModeController.Instance?.SetModalLock(this, false);
            if (Instance == this) Instance = null;
        }

        public static void OpenToTab(int tabIndex = 0)
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("OurWorld_OpenWorldSandboxHub");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<OpenWorldSandboxHubPanel>();
            }
            Instance.Show(tabIndex);
        }

        public void Show(int tabIndex = 0)
        {
            if (_root == null) BuildUi();
            _activeTab = Mathf.Clamp(tabIndex, 0, 5);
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
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (_isOpen && kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (!_isOpen && kb.oKey.wasPressedThisFrame && !MainMenuController.IsMenuActive)
            {
                PlayerModeController pm = PlayerModeController.Instance;
                if (pm != null && !pm.IsModalLocked) Show(_activeTab);
            }
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_OpenWorldHub", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            Canvas c = cGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 160;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);

            _root = new GameObject("HubScrim", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(cGo.transform, false);
            RectTransform srt = (RectTransform)_root.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            _root.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(_root.transform);

            GameObject card = new GameObject("HubCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(1380f, 860f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform, 28f, -12f, 0.60f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentTeal, 150f, 0.16f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(0.18f, 0.86f, 0.80f, 0.42f));

            _titleText = OurWorldUiKit.CreateText("Title", card.transform, "KUZEYYAKA AÇIK DÜNYA MERKEZİ", 28, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            _titleText.resizeTextForBestFit = true;
            _titleText.resizeTextMinSize = 18;
            _titleText.resizeTextMaxSize = 28;
            RectTransform trt = _titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(32f, -20f); trt.sizeDelta = new Vector2(-548f, 48f);

            _balanceText = OurWorldUiKit.CreateText("Balance", card.transform, "₺ 0", 24, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleRight);
            RectTransform brt = _balanceText.rectTransform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(-308f, -22f); brt.sizeDelta = new Vector2(190f, 44f);

            Button vipBtn = OurWorldUiKit.CreatePillButton("BtnOpenVipStore", card.transform,
                LocalizationService.IsEnglish ? "★ VIP Store" : "★ VIP Mağaza", 18,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                {
                    Close();
                    PremiumStorePanel.OpenStore();
                });
            RectTransform vrt = (RectTransform)vipBtn.transform;
            vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(1f, 1f);
            vrt.anchoredPosition = new Vector2(-94f, -18f); vrt.sizeDelta = new Vector2(196f, 52f);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton("BtnClose", card.transform, OurWorldUiKit.IconClose, 54f, 20f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, Close);
            RectTransform clrt = (RectTransform)closeBtn.transform;
            clrt.anchorMin = clrt.anchorMax = clrt.pivot = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-24f, -18f);

            // 6 Illustrated Top Tabs (tall 58px mobile touch targets)
            GameObject tabRow = new GameObject("TabRow", typeof(RectTransform));
            tabRow.transform.SetParent(card.transform, false);
            RectTransform tabRt = (RectTransform)tabRow.transform;
            tabRt.anchorMin = new Vector2(0f, 1f); tabRt.anchorMax = new Vector2(1f, 1f); tabRt.pivot = new Vector2(0.5f, 1f);
            tabRt.anchoredPosition = new Vector2(0f, -82f); tabRt.sizeDelta = new Vector2(-60f, 58f);
            HorizontalLayoutGroup thlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 10f; thlg.childControlWidth = true; thlg.childControlHeight = true;
            thlg.childForceExpandWidth = true; thlg.childForceExpandHeight = true;

            OurWorldIconId[] tabIcons =
            {
                OurWorldIconId.MinibusDolmus,
                OurWorldIconId.RaceFlag,
                OurWorldIconId.BusinessShop,
                OurWorldIconId.RealEstateVilla,
                OurWorldIconId.FriendsHeart,
                OurWorldIconId.CameraPhoto
            };
            for (int i = 0; i < 6; i++)
            {
                int tab = i;
                _tabBtns[i] = OurWorldUiKit.CreatePillButton($"Tab_{i}", tabRow.transform, "", 16,
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out _tabLabels[i], () =>
                    {
                        GameFeelAudio.PlayUiClick();
                        _activeTab = tab;
                        RefreshView();
                    });
                OurWorldItemIcons.AttachLeftIconBadge(_tabBtns[i].transform, OurWorldItemIcons.Get(tabIcons[i]), 36f, 8f, new Color(1f, 1f, 1f, 0.22f));
                _tabLabels[i].alignment = TextAnchor.MiddleLeft;
                _tabLabels[i].rectTransform.offsetMin = new Vector2(50f, 2f);
                _tabLabels[i].rectTransform.offsetMax = new Vector2(-6f, -2f);
            }

            // Scrollable Content Area
            GameObject scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(Image));
            scrollGo.transform.SetParent(card.transform, false);
            RectTransform scRt = (RectTransform)scrollGo.transform;
            scRt.anchorMin = Vector2.zero; scRt.anchorMax = Vector2.one;
            scRt.offsetMin = new Vector2(28f, 64f); scRt.offsetMax = new Vector2(-28f, -146f);
            scrollGo.GetComponent<Image>().color = Color.clear;

            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 36f;

            GameObject vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vp.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = (RectTransform)vp.transform;
            vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one; vpRt.offsetMin = Vector2.zero; vpRt.offsetMax = Vector2.zero;
            sr.viewport = vpRt;

            GameObject cont = new GameObject("Content", typeof(RectTransform));
            cont.transform.SetParent(vp.transform, false);
            _content = (RectTransform)cont.transform;
            _content.anchorMin = new Vector2(0f, 1f); _content.anchorMax = new Vector2(1f, 1f); _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero; _content.sizeDelta = new Vector2(0f, 600f);
            sr.content = _content;

            VerticalLayoutGroup vlg = cont.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f; vlg.padding = new RectOffset(4, 4, 4, 16);
            vlg.childControlWidth = true; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            cont.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _footerText = OurWorldUiKit.CreateText("Footer", card.transform, "", 19, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            RectTransform frt = _footerText.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f); frt.anchorMax = new Vector2(1f, 0f); frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(0f, 14f); frt.sizeDelta = new Vector2(-60f, 40f);

            _root.SetActive(false);
        }

        private void SetFooter(string msg)
        {
            if (_footerText != null) _footerText.text = msg ?? string.Empty;
        }

        private void RefreshView()
        {
            bool en = LocalizationService.IsEnglish;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _titleText.text = en ? "KUZEYYAKA CITY HUB" : "KUZEYYAKA ŞEHİR MERKEZİ";
            _balanceText.text = $"₺ {(d != null ? d.money : 0)}";

            string[] namesTr = { "Olay & Ulaşım", "Yarış & Tekne", "İşletmeler", "Emlak", "Sosyal & Evcil", "Keşif & Foto" };
            string[] namesEn = { "City & Transit", "Race & Boat", "Businesses", "Real Estate", "Social & Pet", "Explore & Photo" };
            for (int i = 0; i < 6; i++)
            {
                bool act = i == _activeTab;
                _tabLabels[i].text = en ? namesEn[i] : namesTr[i];
                _tabBtns[i].GetComponent<Image>().color = act ? OurWorldUiKit.AccentTeal : OurWorldUiKit.SurfaceBg;
                _tabLabels[i].color = act ? OurWorldUiKit.InkDark : OurWorldUiKit.TextSecondary;
            }

            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);

            switch (_activeTab)
            {
                case 0: BuildTabCityAndTransit(en); break;
                case 1: BuildTabRacingAndBoat(en); break;
                case 2: BuildTabBusinesses(en); break;
                case 3: BuildTabRealEstate(en); break;
                case 4: BuildTabSocialAndPet(en); break;
                default: BuildTabExploreAndPhoto(en); break;
            }
        }

        // ------------------------------------------------------------------ TAB 0: CITY EVENTS, WANTED & TRANSIT
        private void BuildTabCityAndTransit(bool en)
        {
            int ripeCount = 0;
            int activePlots = 0;
            for (int i = 0; i < FarmPlotInteractable.AllPlots.Count; i++)
            {
                var p = FarmPlotInteractable.AllPlots[i];
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                activePlots++;
                if (p.IsRipe) ripeCount++;
            }
            int siloVal = FarmEconomyManager.GetTotalProduceValue();
            string farmDesc = en
                ? $"{activePlots} Fields ({ripeCount} ripe!) · Silo: {siloVal} ₺ · Plant, water, expand 3D parcels & trade on the live Crop Exchange!"
                : $"{activePlots} Tarla ({ripeCount} hasada hazır!) · Ambar: {siloVal} ₺ · Tohum ek, sula, parsel aç ve Canlı Tarım Borsası'nda al-sat yap!";
            AddCard(OurWorldIconId.TrophyStar, OurWorldUiKit.AccentGold,
                en ? "🌾 Kuzeyyaka Farm & Live Crop Exchange" : "🌾 Kuzeyyaka Çiftliği & Tarım Borsası",
                farmDesc,
                en ? "Open Farm" : "Çiftliği Aç",
                OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    FarmPanelController.EnsureInstance().Open();
                });

            int coolerCnt = FishingSimulationEconomy.GetCoolerFishCount();
            int coolerVal = FishingSimulationEconomy.GetCoolerTotalValue();
            int discSp = FishingSimulationEconomy.GetDiscoveredSpeciesCount();
            AddCard(OurWorldIconId.TrophyStar, OurWorldUiKit.AccentSky,
                en ? "🎣 Fishing, Scuba Spearfishing & Fish Market" : "🎣 Balıkçılık, Dalış (Zıpkın) & Balık Pazarı",
                en
                    ? $"Ice Cooler: {coolerCnt} fish ({coolerVal} ₺) · {discSp}/{FishingSimulationEconomy.SpeciesCount} Species · Upgrade Rod/Harpoon/Scuba & trade live!"
                    : $"Buzlu Kasa: {coolerCnt} balık ({coolerVal} ₺) · {discSp}/{FishingSimulationEconomy.SpeciesCount} Tür · Olta/Zıpkın/Dalgıç yükselt ve Balık Pazarı'nda sat!",
                en ? "Fish Market" : "Balık Pazarı",
                OurWorldUiKit.AccentSky, () =>
                {
                    Close();
                    FishMarketPanelController.EnsureInstance().Open(0);
                });

            var autoSvc = KuzeyyakaAutoServiceComplex.Instance;
            bool b1Ready = autoSvc != null && autoSvc.HasParkedJob(0);
            bool b2Ready = autoSvc != null && autoSvc.HasParkedJob(1);
            AddCard(OurWorldIconId.TrophyStar, new Color(0.95f, 0.54f, 0.18f),
                en ? "🔧 Auto Service, Custom Tuning & Hand Car Wash" : "🔧 Oto Servis, Modifiye & Tazyikli Yıkama",
                en
                    ? $"Bay 1 Lift: {(b1Ready ? "Customer Waiting!" : "Car Driving In")} · Bay 2 Wash: {(b2Ready ? "Muddy Car Waiting!" : "Car Driving In")} · Live 3D customers drive in & out!"
                    : $"Lift 1 Tamir: {(b1Ready ? "Müşteri Bekliyor!" : "Araç Yolda")} · Peron 2 Yıkama: {(b2Ready ? "Çamurlu Araç Bekliyor!" : "Araç Yolda")} · Gerçek araçlar gelip gider!",
                en ? "Open Service" : "Servisi Aç",
                new Color(0.95f, 0.54f, 0.18f), () =>
                {
                    Close();
                    PhonePanelController.Instance?.SetCustomWaypoint(KuzeyyakaAutoServiceComplex.ComplexWorldPos);
                    AutoServiceSimPanel.EnsureInstance().Open(b1Ready ? 0 : (b2Ready ? 1 : 0));
                });

            SportsCareerSimulation.GetCareerLevel(out int spLv, out _, out _);
            AddCard(OurWorldIconId.TrophyStar, new Color(0.18f, 0.80f, 0.48f),
                en ? "🏆 Pro Sports Career, Training & Leagues" : "🏆 Spor Kariyeri, Antrenman & Ligler",
                en
                    ? $"Career Lv.{spLv} · Sponsor: {SportsCareerSimulation.SponsorNamesEn[SportsCareerSimulation.SponsorTier]} · Train Speed/Power/Technique for Football, Basketball, Volleyball, Tennis & Swim!"
                    : $"Kariyer Sv.{spLv} · Sponsor: {SportsCareerSimulation.SponsorNamesTr[SportsCareerSimulation.SponsorTier]} · Hız/Güç/Teknik antrenmanı yap, Pro ekipman al & 5 sporda şampiyon ol!",
                en ? "Sports Hub" : "Spor Kariyeri",
                new Color(0.18f, 0.80f, 0.48f), () =>
                {
                    Close();
                    SportsCareerHubPanel.EnsureInstance().Open(0);
                });

            ValetParkingJob.GetValetCareerLevel(out int valLv, out _, out _);
            AddCard(OurWorldIconId.TrophyStar, new Color(0.58f, 0.42f, 0.96f),
                en ? "🅿️ VIP Valet Career & Parking Hub" : "🅿️ VIP Vale Kariyeri & Park Merkezi",
                en
                    ? $"Valet Lv.{valLv} · Upgrade Park Sensor, VIP Radio & Red Carpet for huge Kuzey Plaza AVM tips!"
                    : $"Vale Sv.{valLv} · Park Sensörü, VIP Telsiz & Kırmızı Halı yükseltmeleriyle Kuzey Plaza AVM'de yüksek bahşişler kazan!",
                en ? "Valet Hub" : "Vale Kariyeri",
                new Color(0.58f, 0.42f, 0.96f), () =>
                {
                    Close();
                    ValetCareerHubPanel.EnsureInstance().Open();
                });

            var ev = DynamicStreetEventManager.Instance;
            string evStatus = ev != null && ev.HasActiveEvent
                ? ev.GetActiveEventTitle(en)
                : (en ? "Trigger a live street event nearby (Stranded Car, Lost Cat, Flash Sale, Urgent Pharmacy, Busker)!" : "Yakında canlı sokak olayı başlat (Yolda Kalan Sürücü, Kaçan Kedi, İndirim, Acil Eczane, Müzisyen)!");
            AddCard(OurWorldIconId.TrophyStar, OurWorldUiKit.AccentTeal,
                en ? "Dynamic Street Events" : "Dinamik Sokak Olayları", evStatus,
                ev != null && ev.HasActiveEvent ? (en ? "Pin GPS" : "GPS İşaretle") : (en ? "Find Event" : "Olay Bul"),
                OurWorldUiKit.AccentTeal, () =>
                {
                    if (ev != null)
                    {
                        if (!ev.HasActiveEvent) ev.ForceSpawnEventNearPlayer();
                        else PhonePanelController.Instance?.SetCustomWaypoint(ev.ActiveEventTargetPos);
                    }
                    Close();
                });

            var pol = PoliceWantedSystem.Instance;
            bool wanted = pol != null && pol.IsWanted;
            AddCard(OurWorldIconId.PoliceBadge, wanted ? new Color(0.96f, 0.28f, 0.28f) : OurWorldUiKit.AccentSky,
                en ? "Traffic Patrol & Soft Wanted" : "Trafik Devriyesi & Aranma Durumu",
                wanted
                    ? (en ? $"Active {pol.WantedLevel}-Star Pursuit! Hide in alleys, respray at No:73, or pay fine ({pol.CurrentFineAmount} ₺)." : $"Aktif {pol.WantedLevel} Yıldızlı Takip! Ara sokakta saklan, No:73'te boyat veya cezayı öde ({pol.CurrentFineAmount} ₺).")
                    : (en ? "Clean Record! Speed radars (>85 km/h), traffic wrecks & break-ins alert neighborhood patrol." : "Temiz Sicil! Hız radarı (>85 km/s), kazalar ve izinsiz eve girme devriyeyi harekete geçirir."),
                wanted ? (en ? $"Pay {pol.CurrentFineAmount} ₺" : $"Öde {pol.CurrentFineAmount} ₺") : (en ? "Clean ✓" : "Temiz ✓"),
                wanted ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceSoft, () =>
                {
                    if (wanted && pol.TryPayFineToClear()) RefreshView();
                    else if (!wanted)
                    {
                        // "Clean ✓" looked like a button but did nothing when tapped.
                        GameFeelAudio.PlayUiClick();
                        PlayerModeController.Instance?.RaiseStatusMessage(en ? "✓ Your record is clean — no fines to pay." : "✓ Sicilin temiz — ödenecek ceza yok.");
                    }
                });

            AddCard(OurWorldIconId.MetroTrain, new Color(0.88f, 0.22f, 0.24f),
                en ? "Working Ada Raylı Hattı (4 Stations · 15 ₺)" : "Çalışan Ada Raylı Hattısu (4 İstasyon · 15 ₺)",
                en ? "Fast animated rail travel between Rüzgarlı, Zeytinlik, Clock Tower & Büyük Meydan!" : "Rüzgarlı, Zeytinlik, Saat Kulesi ve Büyük Meydan arasında hızlı metro yolculuğu!",
                en ? "Metro Map" : "İstasyon Seç", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    TransitAndDolmusManager.Instance?.OpenMetroModal(-1);
                });

            var tr = TransitAndDolmusManager.Instance;
            bool dolActive = tr != null && tr.IsDolmusShiftActive;
            AddCard(OurWorldIconId.MinibusDolmus, OurWorldUiKit.AccentSky,
                en ? "Kuzeyyaka Island Dolmuş Driver Shift (6 Stops)" : "Kuzeyyaka Minibüs / Dolmuş Şoförlüğü (6 Durak)",
                en ? "Pick up passengers at blue stops and hand back exact change for extra tips!" : "Mavi duraklardan yolcu topla, doğru para üstü vererek bahşiş ve +140 ₺ hat bonusu kazan!",
                dolActive ? (en ? "End Shift" : "Bitir") : (en ? "Start Shift" : "Vardiya Başlat"),
                dolActive ? new Color(0.68f, 0.22f, 0.22f) : OurWorldUiKit.AccentTeal, () =>
                {
                    Close();
                    if (dolActive) tr.StopDolmusShift(false); else tr?.StartDolmusShift();
                });
        }

        // ------------------------------------------------------------------ TAB 1: NIGHT RACING & BOATING
        private void BuildTabRacingAndBoat(bool en)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int gtWins = d != null ? d.gtCarRacesWon : 0;
            int motoWins = d != null ? d.motoGpRacesWon : 0;

            AddCard(OurWorldIconId.RaceFlag, OurWorldUiKit.AccentGold,
                en ? $"🏎️ Kuzeyyaka GT Car Autodrome (Wins: {gtWins})" : $"🏎️ Kuzeyyaka GT Araba Yarış Pisti (Şampiyonluk: {gtWins})",
                en ? "Closed FIA GT asphalt circuit! 5-Light F1 start, slipstream nitro & 3 racing-line AI bots (up to +850 ₺)!" : "Kapalı GT pistinde 5 kırmızı ışık startı, rüzgâr tüneli nitro ve 3 akıllı bot rakiple tur yarışı (+850 ₺'ye kadar)!",
                en ? "Race GT Cars" : "Piste Işınlan", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    PlayerModeController pm = PlayerModeController.Instance;
                    if (pm != null)
                    {
                        if (pm.CurrentMode == ControlMode.Cycling) pm.ForceDismountBicycleImmediate(KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn, Quaternion.identity);
                        else if (pm.IsDriving && pm.CurrentVehicle != null) pm.CurrentVehicle.TeleportAndReset(KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn + Vector3.up * 0.2f, Quaternion.identity);
                        else pm.FootController?.TeleportTo(KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn, Quaternion.identity);
                    }
                    MotorsportCircuitRaceManager.EnsureInstance().OpenTrackMenu(MotorsportDiscipline.CarGtCircuit);
                });

            AddCard(OurWorldIconId.GarageNitro, OurWorldUiKit.AccentTeal,
                en ? $"🏍️ Kuzeyyaka MotoGP Supermoto Circuit (Wins: {motoWins})" : $"🏍️ Kuzeyyaka MotoGP Motor Yarış Pisti (Şampiyonluk: {motoWins})",
                en ? "Mount a 1000cc race superbike & battle 3 leaning (37°) MotoGP AI riders through technical esses!" : "1000cc yarış motoruyla virajlara 37° yatan 3 MotoGP bot sürücüye karşı teknik şikanlarda yarış!",
                en ? "Race MotoGP" : "Motor Pistine Git", OurWorldUiKit.AccentTeal, () =>
                {
                    Close();
                    PlayerModeController pm = PlayerModeController.Instance;
                    if (pm != null)
                    {
                        if (pm.CurrentMode == ControlMode.Cycling) pm.ForceDismountBicycleImmediate(KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn, Quaternion.identity);
                        else if (pm.IsDriving && pm.CurrentVehicle != null) { pm.SetOnFootMode(snapCamera: true); pm.FootController?.TeleportTo(KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn, Quaternion.identity); }
                        else pm.FootController?.TeleportTo(KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn, Quaternion.identity);
                    }
                    MotorsportCircuitRaceManager.EnsureInstance().OpenTrackMenu(MotorsportDiscipline.MotoGpCircuit);
                });

            int wins = d != null ? d.nightRacesWon : 0;
            int bestDrift = d != null ? Mathf.RoundToInt(d.bestDriftScore) : 0;

            AddCard(OurWorldIconId.RaceFlag, new Color(0.98f, 0.24f, 0.56f),
                en ? $"Çamtepe Night Racing & Drift Club (Wins: {wins} · Best Drift: {bestDrift:N0})" : $"Çamtepe Gece Yarışları & Drift Kulübü (Galibiyet: {wins} · Rekor Drift: {bestDrift:N0})",
                en ? "1v1 AI Rival Race (+350 ₺), Fatih Night Sprint (+300 ₺) & 75s Drift Attack (+450 ₺)!" : "1v1 Rakip Yarışı (+350 ₺), Fatih Gece Sprinti (+300 ₺) ve 75sn Drift Mücadelesi (+450 ₺)!",
                en ? "Open Race Club" : "Yarış Seç", new Color(0.98f, 0.24f, 0.56f), () =>
                {
                    Close();
                    NightRacingAndDriftManager.Instance?.OpenRaceMenu();
                });

            AddCard(OurWorldIconId.GarageNitro, OurWorldUiKit.AccentGold,
                en ? "Instant 1v1 Çamtepe Night Race (Auto 20:30)" : "Hemen 1v1 Çamtepe Gece Yarışına Çık (20:30)",
                en ? "Teleport your tuned car straight to the neon Auto Meet start arch and challenge the rival!" : "Modifiyeli aracınla neon Oto Buluşma başlangıcına geç ve rakibe meydan oku!",
                en ? "Race Now" : "Hemen Yarış", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    NightRacingAndDriftManager.Instance?.StartNightEvent(NightRaceMode.AydosRival1v1);
                });

            bool islFound = d != null && d.discoveredLakeIsland;
            int boatWins = d != null ? d.boatRacesWon : 0;
            AddCard(OurWorldIconId.Speedboat, OurWorldUiKit.AccentTeal,
                en ? $"Emerald Lake Speedboat & Hidden Island (Races Won: {boatWins})" : $"Zümrüt Göleti Sürat Teknesi & Gizli Ada (Parkur: {boatWins})",
                islFound
                    ? (en ? "Hidden Island Discovered ✓ · Board Speedboat for free roam or 8-Buoy Slalom (+250 ₺)!" : "Gizli Ada Keşfedildi ✓ · Tekneye bin veya 8 Şamandıralı Su Parkuru'nda yarış (+250 ₺)!")
                    : (en ? "Rent a Speedboat (30 ₺), discover the NW Hidden Pine Island (+350 ₺ chest) & race buoys!" : "Tekne kirala (30 ₺), KB'deki Gizli Çam Adası hazinesini (+350 ₺) bul ve su parkurunda yarış!"),
                en ? "Launch Boat" : "Tekneye Bin", OurWorldUiKit.AccentTeal, () =>
                {
                    Close();
                    LakeBoatingManager.Instance?.BoardBoat(speedboat: true);
                });

            AddCard(OurWorldIconId.Speedboat, OurWorldUiKit.AccentGold,
                en ? "Lake Buoy Slalom Speedboat Race (+250 ₺)" : "Gölet Şamandıra Parkur Yarışı (+250 ₺)",
                en ? "Weave through 8 glowing water buoys across Emerald Lake!" : "Zümrüt Göleti üzerinde 8 ışıklı şamandıradan slalom yap!",
                en ? "Start Slalom" : "Parkura Başla", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    LakeBoatingManager.Instance?.StartBuoySlalomRace();
                });
        }

        // ------------------------------------------------------------------ TAB 2: PLAYER BUSINESSES
        private void BuildTabBusinesses(bool en)
        {
            var mgr = PlayerBusinessEmpireManager.Instance;
            mgr?.AccruePassiveIncome();
            int pending = PlayerBusinessEmpireManager.PendingCash;
            int hourly = PlayerBusinessEmpireManager.GetTotalHourlyPassiveIncome();

            AddCard(OurWorldIconId.BusinessShop, OurWorldUiKit.AccentGold,
                en ? $"Business Safe · Pending: {pending} ₺ ({hourly} ₺/hr passive)" : $"İşletme Kasası · Biriken: {pending} ₺ (Saatlik {hourly} ₺ pasif)",
                en ? "Your hired staff earn real-time income even while you explore or close the game!" : "İşe aldığın çalışanlar sen gezerken veya oyun kapalıyken gerçek zamanlı gelir üretir!",
                pending > 0 ? (en ? $"Collect {pending} ₺" : $"Topla {pending} ₺") : (en ? "0 ₺ Ready" : "0 ₺ Hazır"),
                pending > 0 ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceSoft, () =>
                {
                    int got = mgr != null ? mgr.CollectPassiveIncome() : 0;
                    SetFooter(got > 0 ? (en ? $"Collected +{got} ₺!" : $"+{got} ₺ kasadan alındı!") : (en ? "No passive cash ready yet." : "Henüz birikmiş nakit yok."));
                    RefreshView();
                });

            for (int i = 0; i < PlayerBusinessEmpireManager.Catalog.Length; i++)
            {
                int idx = i;
                var b = PlayerBusinessEmpireManager.Catalog[i];
                bool owned = PlayerBusinessEmpireManager.IsOwned(i);
                int lv = PlayerBusinessEmpireManager.GetLevel(i);
                int st = PlayerBusinessEmpireManager.GetStaffCount(i);
                string title = en ? b.NameEn : b.NameTr;
                string sub = owned
                    ? (en ? $"Lv.{lv}/3 · Staff: {st}/3 · Income: {PlayerBusinessEmpireManager.GetHourlyPassiveIncome(i)} ₺/hr" : $"Sv.{lv}/3 · Çalışan: {st}/3 · Pasif Gelir: {PlayerBusinessEmpireManager.GetHourlyPassiveIncome(i)} ₺/saat")
                    : (en ? $"{b.SubtitleEn} · Buy: {b.BuyPrice} ₺" : $"{b.SubtitleTr} · Fiyat: {b.BuyPrice} ₺");

                if (!owned)
                {
                    AddCard(b.IconId, b.BrandColor, title, sub,
                        en ? $"Buy · {b.BuyPrice} ₺" : $"Satın Al · {b.BuyPrice} ₺", OurWorldUiKit.AccentGold, () =>
                        {
                            if (mgr != null && mgr.TryBuyBusiness(idx, out string msg)) SetFooter(msg); else SetFooter(en ? "Not enough cash!" : "Yetersiz bakiye!");
                            RefreshView();
                        });
                }
                else
                {
                    AddDualActionCard(b.IconId, b.BrandColor, title, sub,
                        en ? "Serve Shift" : "Sipariş Hazırla", OurWorldUiKit.AccentTeal, () =>
                        {
                            Close();
                            mgr?.StartServingShift(idx);
                        },
                        lv < 3 ? (en ? $"Upgrade ({b.UpgradeBaseCost * lv}₺)" : $"Geliştir ({b.UpgradeBaseCost * lv}₺)") : (st < 3 ? (en ? $"Hire Staff ({b.StaffCost}₺)" : $"Eleman Al ({b.StaffCost}₺)") : (en ? "MAX ✓" : "TAM ✓")),
                        OurWorldUiKit.AccentGold, () =>
                        {
                            string msg = "";
                            if (lv < 3) mgr?.TryUpgradeBusiness(idx, out msg);
                            else if (st < 3) mgr?.TryHireStaff(idx, out msg);
                            SetFooter(msg);
                            RefreshView();
                        });
                }
            }
        }

        // ------------------------------------------------------------------ TAB 3: REAL ESTATE
        private void BuildTabRealEstate(bool en)
        {
            var mgr = RealEstatePortfolioManager.Instance;
            int rentDue = RealEstatePortfolioManager.GetPendingRentTotal();
            AddCard(OurWorldIconId.RealEstateVilla, OurWorldUiKit.AccentGold,
                en ? $"Rental Income Portfolio · Ready: {rentDue} ₺" : $"Emlak Kira Geliri · Biriken: {rentDue} ₺",
                en ? "Buy Lake Cabin, Atlas Residence & Çamtepe Villa — rest at home, upgrade exterior decor, or rent out!" : "Gölet Ahşap Evi, Atlas Rezidans ve Çamtepe Villası al — dinlen, dekore et veya kiraya ver!",
                rentDue > 0 ? (en ? $"Collect {rentDue} ₺" : $"Kira Al {rentDue} ₺") : (en ? "0 ₺ Due" : "0 ₺ Hazır"),
                rentDue > 0 ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceSoft, () =>
                {
                    int got = mgr != null ? mgr.CollectAllRent() : 0;
                    SetFooter(got > 0 ? (en ? $"Collected +{got} ₺ rent!" : $"+{got} ₺ kira toplandı!") : (en ? "Rent out an owned home first!" : "Önce bir evini kiraya ver!"));
                    RefreshView();
                });

            for (int i = 0; i < RealEstatePortfolioManager.Catalog.Length; i++)
            {
                int idx = i;
                var p = RealEstatePortfolioManager.Catalog[i];
                bool owned = RealEstatePortfolioManager.IsOwned(i);
                bool rented = RealEstatePortfolioManager.IsRentedOut(i);
                int tier = RealEstatePortfolioManager.GetDecorTier(i);
                string title = en ? p.NameEn : p.NameTr;
                string sub = owned
                    ? (en ? $"Decor Tier {tier}/3 · {(rented ? $"RENTED ({RealEstatePortfolioManager.GetPropertyRentPerHour(i)} ₺/hr)" : "Private Residence")}" : $"Dekor Sv.{tier}/3 · {(rented ? $"KİRADA ({RealEstatePortfolioManager.GetPropertyRentPerHour(i)} ₺/saat)" : "Kişisel Ev")}")
                    : (en ? $"{p.DescEn} · {p.BuyPrice} ₺" : $"{p.DescTr} · {p.BuyPrice} ₺");

                if (!owned)
                {
                    AddCard(OurWorldIconId.RealEstateVilla, OurWorldUiKit.AccentTeal, title, sub,
                        en ? $"Buy · {p.BuyPrice} ₺" : $"Satın Al · {p.BuyPrice} ₺", OurWorldUiKit.AccentGold, () =>
                        {
                            if (mgr != null && mgr.TryBuyProperty(idx, out string msg)) SetFooter(msg); else SetFooter(en ? "Not enough cash!" : "Yetersiz bakiye!");
                            RefreshView();
                        });
                }
                else
                {
                    AddDualActionCard(OurWorldIconId.RealEstateVilla, OurWorldUiKit.AccentTeal, title, sub,
                        en ? "Go & Rest" : "Eve Git", OurWorldUiKit.AccentTeal, () =>
                        {
                            Close();
                            mgr?.RestAtProperty(idx);
                        },
                        rented ? (en ? "Stop Rent" : "Kiradan Al") : (tier < 3 ? (en ? $"Decor ({p.DecorCost * tier}₺)" : $"Dekor ({p.DecorCost * tier}₺)") : (en ? "Rent Out" : "Kiraya Ver")),
                        OurWorldUiKit.AccentGold, () =>
                        {
                            string msg = "";
                            if (!rented && tier < 3) mgr?.TryUpgradeDecor(idx, out msg);
                            else mgr?.ToggleRentOut(idx, out msg);
                            SetFooter(msg);
                            RefreshView();
                        });
                }
            }
        }

        // ------------------------------------------------------------------ TAB 4: SOCIAL CONTACTS & PET COMPANION
        private void BuildTabSocialAndPet(bool en)
        {
            var pet = PetCompanionManager.Instance;
            bool hasPet = pet != null && pet.HasPet;
            if (!hasPet)
            {
                AddDualActionCard(OurWorldIconId.PetDog, OurWorldUiKit.AccentGold,
                    en ? "Adopt a Loyal Pet Companion (FREE!)" : "Evcil Köpek veya Kedi Sahiplen (ÜCRETSİZ!)",
                    en ? "Follows you everywhere, rides in your car's passenger seat & plays Fetch!" : "Arkandan yürür, arabanın yan koltuğuna biner ve top atınca getirir!",
                    en ? "Adopt Dog (Pati)" : "Köpek (Pati)", OurWorldUiKit.AccentGold, () =>
                    {
                        string msg = string.Empty;
                        pet?.AdoptPet("dog", "Pati", out msg);
                        SetFooter(msg);
                        RefreshView();
                    },
                    en ? "Adopt Cat (Pamuk)" : "Kedi (Pamuk)", OurWorldUiKit.AccentTeal, () =>
                    {
                        string msg = string.Empty;
                        pet?.AdoptPet("cat", "Pamuk", out msg);
                        SetFooter(msg);
                        RefreshView();
                    });
            }
            else
            {
                AddDualActionCard(pet.PetKind == "cat" ? OurWorldIconId.PetCat : OurWorldIconId.PetDog, OurWorldUiKit.AccentTeal,
                    en ? $"My Companion: {pet.PetName} (Affection: {pet.Affection})" : $"Yoldaşım: {pet.PetName} (Sevgi: {pet.Affection})",
                    pet.HasDoghouse
                        ? (en ? "No:48 Garden Doghouse Installed ✓ · Toss a tennis ball to play Fetch!" : "No:48 Bahçe Kulübesi Kurulu ✓ · Top atarak birlikte oyna!")
                        : (en ? "Toss a ball to play Fetch or buy a wooden Doghouse for No:48 (180 ₺)!" : "Top atıp oyna veya No:48 bahçesine ahşap kulübe al (180 ₺)!"),
                    en ? "🎾 Play Fetch" : "🎾 Top At", OurWorldUiKit.AccentTeal, () =>
                    {
                        Close();
                        pet.ThrowFetchBall(out _);
                    },
                    pet.HasDoghouse ? (en ? "House ✓" : "Kulübe ✓") : (en ? "Doghouse 180₺" : "Kulübe 180₺"),
                    OurWorldUiKit.AccentGold, () =>
                    {
                        if (!pet.HasDoghouse) { pet.TryBuyDoghouse(out string msg); SetFooter(msg); RefreshView(); }
                    });
            }

            var soc = SocialContactsAndSquadManager.Instance;
            for (int i = 0; i < SocialContactsAndSquadManager.Contacts.Length; i++)
            {
                int idx = i;
                var f = SocialContactsAndSquadManager.Contacts[i];
                int pts = SocialContactsAndSquadManager.GetPoints(f.Id);
                string tier = SocialContactsAndSquadManager.GetTierLabel(pts, en);
                string sub = $"{(en ? f.RoleEn : f.RoleTr)} · {pts}/100 ({tier})\n{(en ? f.PerkEn : f.PerkTr)}";

                AddDualActionCard(f.IconId, OurWorldUiKit.AccentCoral, f.Name, sub,
                    en ? "☕ Coffee" : "☕ Buluş", OurWorldUiKit.AccentTeal, () =>
                    {
                        Close();
                        soc?.TryMeetForCoffee(idx, out _);
                    },
                    pts >= 60 ? (en ? "⚔ Squad" : "⚔ Takıma Al") : (en ? "🎁 Gift 40₺" : "🎁 Hediye 40₺"),
                    OurWorldUiKit.AccentGold, () =>
                    {
                        string msg = "";
                        if (pts >= 60) soc?.TryInviteToSquad(idx, out msg);
                        else soc?.TrySendGift(idx, out msg);
                        SetFooter(msg);
                        RefreshView();
                    });
            }
        }

        // ------------------------------------------------------------------ TAB 5: EXPLORE, PARKOUR & PHOTO QUESTS
        private void BuildTabExploreAndPhoto(bool en)
        {
            int memDone = NeighborhoodCollectibleManager.CollectedCount;
            int memTot = NeighborhoodCollectibleManager.TotalCount;
            int pkDone = ParkourAndPhotoQuestManager.CompletedParkourCount;
            int phDone = ParkourAndPhotoQuestManager.CompletedPhotoCount;

            AddCard(OurWorldIconId.CameraPhoto, OurWorldUiKit.AccentTeal,
                en ? $"Photography Quests ({phDone}/{ParkourAndPhotoQuestManager.PhotoQuests.Length} · +120 ₺ each)" : $"Fotoğrafçılık Görevleri ({phDone}/{ParkourAndPhotoQuestManager.PhotoQuests.Length} · Her biri +120 ₺)",
                en ? $"Hidden Memories: {memDone}/{memTot} · Parkours: {pkDone}/3 — Open Photo Mode & tap Snap Photo near landmarks, cars, pets, or night sky!" : $"Gizli Hatıralar: {memDone}/{memTot} · Parkurlar: {pkDone}/3 — Fotoğraf Modu'nda manzara/araba/hayvan çek!",
                en ? "Open Camera" : "Kamerayı Aç", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    MobileDrivingAndPhotoHud.Instance?.OpenPhotoModePublic();
                });

            // 3 Parkour Courses
            for (int i = 0; i < ParkourAndPhotoQuestManager.ParkourCourses.Length; i++)
            {
                int idx = i;
                var pk = ParkourAndPhotoQuestManager.ParkourCourses[i];
                bool done = ParkourAndPhotoQuestManager.IsParkourCompleted(pk.Id);
                AddCard(OurWorldIconId.ParkourBoot, done ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentGold,
                    (en ? pk.NameEn : pk.NameTr) + (done ? " ✓" : ""),
                    en ? pk.DescEn : pk.DescTr,
                    en ? "Start Parkour" : "Parkura Başla", OurWorldUiKit.AccentTeal, () =>
                    {
                        Close();
                        ParkourAndPhotoQuestManager.Instance?.StartParkourCourse(idx);
                    });
            }

            // 8 Photo Quest Checklist Cards with GPS Pin!
            for (int i = 0; i < ParkourAndPhotoQuestManager.PhotoQuests.Length; i++)
            {
                var q = ParkourAndPhotoQuestManager.PhotoQuests[i];
                bool done = ParkourAndPhotoQuestManager.IsPhotoCompleted(q.Id);
                Vector3 pinPos = q.SubjectPos;
                bool hasPos = !q.SpecialCar && !q.SpecialPet && !q.SpecialNight;
                AddCard(q.IconId, done ? OurWorldUiKit.AccentTeal : OurWorldUiKit.BorderSubtle,
                    (en ? q.NameEn : q.NameTr) + (done ? (en ? "  [SNAPPED ✓]" : "  [ÇEKİLDİ ✓]") : "  (+120 ₺)"),
                    en ? q.HintEn : q.HintTr,
                    done ? "✓" : (hasPos ? (en ? "Pin GPS" : "GPS İşaretle") : (en ? "Camera" : "Kamera")),
                    done ? OurWorldUiKit.SurfaceSoft : OurWorldUiKit.AccentGold, () =>
                    {
                        if (done) return;
                        if (hasPos) { PhonePanelController.Instance?.SetCustomWaypoint(pinPos); Close(); }
                        else { Close(); MobileDrivingAndPhotoHud.Instance?.OpenPhotoModePublic(); }
                    });
            }
        }

        // ------------------------------------------------------------------ CARD HELPERS
        private void AddCard(OurWorldIconId icon, Color accent, string title, string desc, string btnText, Color btnColor, Action onClick)
        {
            GameObject row = new GameObject("HubRow", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(_content, false);
            row.AddComponent<LayoutElement>().preferredHeight = 104f;
            OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg);
            OurWorldUiKit.AddHairlineBorder(row.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(accent.r, accent.g, accent.b, 0.42f));

            OurWorldItemIcons.AttachLeftIconBadge(row.transform, OurWorldItemIcons.Get(icon), 66f, 14f, accent);

            Text t = OurWorldUiKit.CreateStretchText("Info", row.transform,
                $"<b>{title}</b>\n<size=15><color=#B8CBD9>{desc}</color></size>",
                19, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, 94f, 6f);
            t.supportRichText = true;
            t.rectTransform.offsetMax = new Vector2(-236f, -6f);

            Color ink = (btnColor == OurWorldUiKit.AccentGold || btnColor == OurWorldUiKit.AccentTeal) ? OurWorldUiKit.InkDark : Color.white;
            Button btn = OurWorldUiKit.CreatePillButton("BtnAct", row.transform, btnText, 18, btnColor, ink, Color.clear, out _, () => onClick?.Invoke());
            RectTransform brt = (RectTransform)btn.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 0.5f);
            brt.anchoredPosition = new Vector2(-14f, 0f); brt.sizeDelta = new Vector2(208f, 54f);
        }

        private void AddDualActionCard(OurWorldIconId icon, Color accent, string title, string desc,
            string btn1Text, Color btn1Col, Action onBtn1, string btn2Text, Color btn2Col, Action onBtn2)
        {
            GameObject row = new GameObject("HubDualRow", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(_content, false);
            row.AddComponent<LayoutElement>().preferredHeight = 106f;
            OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg);
            OurWorldUiKit.AddHairlineBorder(row.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(accent.r, accent.g, accent.b, 0.42f));

            OurWorldItemIcons.AttachLeftIconBadge(row.transform, OurWorldItemIcons.Get(icon), 66f, 14f, accent);

            Text t = OurWorldUiKit.CreateStretchText("Info", row.transform,
                $"<b>{title}</b>\n<size=14><color=#B8CBD9>{desc}</color></size>",
                18, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, 94f, 6f);
            t.supportRichText = true;
            t.rectTransform.offsetMax = new Vector2(-384f, -6f);

            Color ink1 = (btn1Col == OurWorldUiKit.AccentGold || btn1Col == OurWorldUiKit.AccentTeal) ? OurWorldUiKit.InkDark : Color.white;
            Button b1 = OurWorldUiKit.CreatePillButton("Btn1", row.transform, btn1Text, 16, btn1Col, ink1, Color.clear, out _, () => onBtn1?.Invoke());
            RectTransform b1rt = (RectTransform)b1.transform;
            b1rt.anchorMin = b1rt.anchorMax = b1rt.pivot = new Vector2(1f, 0.5f);
            b1rt.anchoredPosition = new Vector2(-196f, 0f); b1rt.sizeDelta = new Vector2(170f, 54f);

            Color ink2 = (btn2Col == OurWorldUiKit.AccentGold || btn2Col == OurWorldUiKit.AccentTeal) ? OurWorldUiKit.InkDark : Color.white;
            Button b2 = OurWorldUiKit.CreatePillButton("Btn2", row.transform, btn2Text, 16, btn2Col, ink2, Color.clear, out _, () => onBtn2?.Invoke());
            RectTransform b2rt = (RectTransform)b2.transform;
            b2rt.anchorMin = b2rt.anchorMax = b2rt.pivot = new Vector2(1f, 0.5f);
            b2rt.anchoredPosition = new Vector2(-14f, 0f); b2rt.sizeDelta = new Vector2(170f, 54f);
        }
    }
}
