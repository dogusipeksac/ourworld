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
    /// Every entry is a picture card (UiArt.Tile): photo or large icon, short title, one line, price chip, buttons.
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

            _titleText = OurWorldUiKit.CreateText("Title", card.transform, "Şehir Merkezi", 32, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_titleText);
            _titleText.resizeTextForBestFit = true;
            _titleText.resizeTextMinSize = 18;
            _titleText.resizeTextMaxSize = 32;
            RectTransform trt = _titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(32f, -20f); trt.sizeDelta = new Vector2(-744f, 48f);

            Button guideQuickBtn = OurWorldUiKit.CreatePillButton("BtnOpenWorldGuide", card.transform,
                LocalizationService.IsEnglish ? "Guide" : "Rehber", 19,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.AccentTeal, OurWorldUiKit.AccentTeal, out Text gqLabel, () =>
                {
                    Close();
                    WorldGuidePanel.OpenGuide(-1);
                });
            UiArt.AddTabIcon(guideQuickBtn, gqLabel, OurWorldIconId.UiCompass, 38f);
            RectTransform gqrt = (RectTransform)guideQuickBtn.transform;
            gqrt.anchorMin = gqrt.anchorMax = gqrt.pivot = new Vector2(1f, 1f);
            gqrt.anchoredPosition = new Vector2(-504f, -18f); gqrt.sizeDelta = new Vector2(174f, 52f);

            _balanceText = UiArt.AddWallet(card.transform, new Vector2(-300f, -20f), 190f);

            Button vipBtn = OurWorldUiKit.CreatePillButton("BtnOpenVipStore", card.transform,
                LocalizationService.IsEnglish ? "Store" : "Mağaza", 20,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out Text vipLabel, () =>
                {
                    Close();
                    PremiumStorePanel.OpenStore();
                });
            UiArt.AddTabIcon(vipBtn, vipLabel, OurWorldIconId.UiCrown, 40f);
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
                _tabBtns[i] = OurWorldUiKit.CreatePillButton($"Tab_{i}", tabRow.transform, "", 19,
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out _tabLabels[i], () =>
                    {
                        GameFeelAudio.PlayUiClick();
                        _activeTab = tab;
                        RefreshView();
                    });
                UiArt.AddTabIcon(_tabBtns[i], _tabLabels[i], tabIcons[i]);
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

            UiArt.UseGrid(_content, 3, 296f);

            _footerText = OurWorldUiKit.CreateText("Footer", card.transform, "", 19, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            RectTransform frt = _footerText.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f); frt.anchorMax = new Vector2(1f, 0f); frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(0f, 14f); frt.sizeDelta = new Vector2(-60f, 40f);

            _root.SetActive(false);
        }

        private void SetFooter(string msg)
        {
            if (_footerText != null) _footerText.text = UiArt.Clean(msg) ?? string.Empty;
        }

        private void RefreshView()
        {
            bool en = LocalizationService.IsEnglish;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _titleText.text = en ? "City Center" : "Şehir Merkezi";
            _balanceText.text = $"{(d != null ? d.money : 0):N0} ₺";

            string[] namesTr = { "Şehir", "Yarış", "İşletme", "Emlak", "Dostlar", "Keşif" };
            string[] namesEn = { "City", "Racing", "Business", "Homes", "Friends", "Explore" };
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

        // ------------------------------------------------------------------ TAB 0: CITY, WORK AND TRANSIT
        private void BuildTabCityAndTransit(bool en)
        {
            AgroSave farm = SaveManager.Instance != null ? SaveManager.Instance.Data.agro : null;
            bool founded = farm != null && farm.started;
            Add("tractor", OurWorldIconId.UiTractor, OurWorldUiKit.AccentGold, en ? "Aydos Farm" : "Aydos Çiftliği",
                founded ? (en ? "Fields, animals and machines" : "Tarla, hayvan ve makineler") : (en ? "Start your own farm" : "Kendi çiftliğini kur"),
                en ? "Open Farm" : "Çiftliği Aç", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    PhonePanelController.Instance?.SetCustomWaypoint(OurWorld.Agro.AgroYard.Office);
                    OurWorld.Agro.AgroPanel.Open(0);
                });

            int coolerCnt = FishingSimulationEconomy.GetCoolerFishCount();
            Add("fishing", OurWorldIconId.UiFish, OurWorldUiKit.AccentSky, en ? "Fishing & Diving" : "Balıkçılık ve Dalış",
                en ? $"{FishingSimulationEconomy.GetDiscoveredSpeciesCount()}/{FishingSimulationEconomy.SpeciesCount} species found" : $"{FishingSimulationEconomy.GetDiscoveredSpeciesCount()}/{FishingSimulationEconomy.SpeciesCount} tür bulundu",
                en ? "Fish Market" : "Balık Pazarı", OurWorldUiKit.AccentSky, () =>
                {
                    Close();
                    FishMarketPanelController.EnsureInstance().Open(0);
                }, status: coolerCnt > 0 ? new UiArt.Chip(en ? $"{coolerCnt} fish" : $"{coolerCnt} balık") : (UiArt.Chip?)null,
                value: coolerCnt > 0 ? new UiArt.Chip($"{FishingSimulationEconomy.GetCoolerTotalValue()} ₺", OurWorldIconId.UiCoins) : (UiArt.Chip?)null);

            var orange = new Color(0.95f, 0.54f, 0.18f);
            var shop = OurWorld.Automotive.BusinessSite.Data(false);
            Add("service", OurWorldIconId.GarageWrench, orange, en ? "Auto Service" : "Oto Servis",
                shop.owned ? (en ? $"{shop.jobs.Count} customers waiting" : $"{shop.jobs.Count} müşteri bekliyor") : (en ? "Repair, wash and tune your car" : "Aracını tamir et, yıka, modifiye et"),
                en ? "Open Service" : "Servisi Aç", orange, () =>
                {
                    Close();
                    PhonePanelController.Instance?.SetCustomWaypoint(RepairServiceLocator.ServicePosition);
                    OurWorld.Automotive.ServicePanel.Open(0);
                }, value: shop.owned && shop.cash > 0 ? new UiArt.Chip($"{shop.cash} ₺", OurWorldIconId.UiCoins) : (UiArt.Chip?)null);

            SportsCareerSimulation.GetCareerLevel(out int spLv, out _, out _);
            Add("sports", OurWorldIconId.TrophyStar, OurWorldUiKit.AccentGreen, en ? "Sports Career" : "Spor Kariyeri",
                en ? "5 sports, leagues and training" : "5 spor, ligler ve antrenman", en ? "Open Career" : "Kariyere Bak", OurWorldUiKit.AccentGreen, () =>
                {
                    Close();
                    SportsCareerHubPanel.EnsureInstance().Open(0);
                }, status: new UiArt.Chip(en ? $"Level {spLv}" : $"Seviye {spLv}"));

            var violet = new Color(0.66f, 0.54f, 0.98f);
            ValetParkingJob.GetValetCareerLevel(out int valLv, out _, out _);
            Add("valet", OurWorldIconId.UiParking, violet, en ? "Valet Career" : "Vale Kariyeri", en ? "Park guests' cars, earn tips" : "Araçları park et, bahşiş kazan",
                en ? "Open Valet" : "Valeye Bak", violet, () =>
                {
                    Close();
                    ValetCareerHubPanel.EnsureInstance().Open();
                }, status: new UiArt.Chip(en ? $"Level {valLv}" : $"Seviye {valLv}"));

            var ev = DynamicStreetEventManager.Instance;
            bool evOn = ev != null && ev.HasActiveEvent;
            Add("street", OurWorldIconId.UiTarget, OurWorldUiKit.AccentTeal, en ? "Street Events" : "Sokak Olayları",
                evOn ? ev.GetActiveEventTitle(en) : (en ? "Someone nearby needs help" : "Yakında yardım bekleyen var"),
                evOn ? (en ? "Show on Map" : "Haritada Göster") : (en ? "Find Event" : "Olay Bul"), OurWorldUiKit.AccentTeal, () =>
                {
                    if (ev != null)
                    {
                        if (!ev.HasActiveEvent) ev.ForceSpawnEventNearPlayer();
                        else PhonePanelController.Instance?.SetCustomWaypoint(ev.ActiveEventTargetPos);
                    }
                    Close();
                }, status: evOn ? new UiArt.Chip(en ? "Live" : "Canlı", null, OurWorldUiKit.AccentCoral) : (UiArt.Chip?)null);

            Add("metro", OurWorldIconId.MetroTrain, OurWorldUiKit.AccentCoral, en ? "Metro" : "Metro", en ? "4 stations, fast travel" : "4 istasyon, hızlı ulaşım",
                en ? "Choose Station" : "İstasyon Seç", OurWorldUiKit.AccentCoral, () =>
                {
                    Close();
                    TransitAndDolmusManager.Instance?.OpenMetroModal(-1);
                }, value: new UiArt.Chip("15 ₺", OurWorldIconId.UiCoins));

            var tr = TransitAndDolmusManager.Instance;
            bool dolActive = tr != null && tr.IsDolmusShiftActive;
            Add("market", OurWorldIconId.MinibusDolmus, OurWorldUiKit.AccentSky, en ? "Minibus Driver" : "Dolmuş Şoförlüğü", en ? "6 stops, give the right change" : "6 durak, doğru para üstü ver",
                dolActive ? (en ? "End Shift" : "Vardiyayı Bitir") : (en ? "Start Shift" : "Vardiyaya Başla"), dolActive ? OurWorldUiKit.AccentRed : OurWorldUiKit.AccentTeal, () =>
                {
                    Close();
                    if (dolActive) tr.StopDolmusShift(false); else tr?.StartDolmusShift();
                }, value: new UiArt.Chip("+140 ₺", OurWorldIconId.UiCoins));

            var pol = PoliceWantedSystem.Instance;
            bool wanted = pol != null && pol.IsWanted;
            Add(null, OurWorldIconId.PoliceBadge, wanted ? OurWorldUiKit.AccentRed : OurWorldUiKit.AccentSky, en ? "Police Record" : "Polis Kaydı",
                wanted ? (en ? "Hide, respray or pay the fine" : "Saklan, boyat ya da cezayı öde") : (en ? "Your record is clean" : "Sicilin temiz"),
                wanted ? (en ? $"Pay {pol.CurrentFineAmount} ₺" : $"{pol.CurrentFineAmount} ₺ Öde") : (en ? "All Clear" : "Sorun Yok"),
                wanted ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceSoft, () =>
                {
                    if (wanted && pol.TryPayFineToClear()) RefreshView();
                    else if (!wanted)
                    {
                        // A dead button feels broken, so it answers
                        GameFeelAudio.PlayUiClick();
                        PlayerModeController.Instance?.RaiseStatusMessage(en ? "Your record is clean, no fines to pay." : "Sicilin temiz, ödenecek ceza yok.");
                    }
                }, status: wanted ? new UiArt.Chip(new string('★', Mathf.Clamp(pol.WantedLevel, 1, 5)), null, OurWorldUiKit.AccentCoral) : (UiArt.Chip?)null, done: !wanted);
        }

        // ------------------------------------------------------------------ TAB 1: RACING AND BOATS
        private void BuildTabRacingAndBoat(bool en)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            UiArt.Chip? Wins(int n) => n > 0 ? new UiArt.Chip(en ? $"{n} wins" : $"{n} galibiyet", OurWorldIconId.TrophyStar) : (UiArt.Chip?)null;
            UiArt.Chip Prize(int n) => new UiArt.Chip($"+{n} ₺", OurWorldIconId.UiCoins);

            Add("circuit", OurWorldIconId.CarSupercar, OurWorldUiKit.AccentGold, en ? "Car Circuit" : "Araba Pisti", en ? "Lap race against 3 rivals" : "3 rakiple tur yarışı",
                en ? "Teleport" : "Işınlan", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    PlayerModeController pm = PlayerModeController.Instance;
                    Vector3 paddock = KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn;
                    string label = en ? "Car Racing Circuit" : "Araba Yarış Pisti";
                    if (pm != null && Vector3.Distance(pm.ActiveWorldPosition, paddock) <= 48f)
                    {
                        MotorsportCircuitRaceManager.EnsureInstance().OpenTrackMenu(MotorsportDiscipline.CarGtCircuit);
                    }
                    else if (PhonePanelController.TryValidateFastTravel(paddock, out string err, out bool isDriving, out Vector3 safeDest))
                    {
                        PhonePanelController.ExecuteFastTravelLanding(safeDest, paddock, null, isDriving);
                        GameFeelAudio.PlayCoinChime();
                        pm?.RaiseStatusMessage(en ? $"Teleported to {label}" : $"Işınlandın: {label}");
                    }
                    else
                    {
                        PhonePanelController.Instance?.SetCustomWaypoint(paddock, label);
                        pm?.RaiseStatusMessage(err);
                    }
                }, status: Wins(d != null ? d.gtCarRacesWon : 0), value: Prize(850));

            Add(null, OurWorldIconId.CarMotorbike, OurWorldUiKit.AccentTeal, en ? "Bike Circuit" : "Motor Pisti", en ? "1000cc bikes, 3 rivals" : "1000cc motorlar, 3 rakip",
                en ? "Teleport" : "Işınlan", OurWorldUiKit.AccentTeal, () =>
                {
                    Close();
                    PlayerModeController pm = PlayerModeController.Instance;
                    Vector3 paddock = KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn;
                    string label = en ? "Motorcycle Racing Circuit" : "Motor Yarış Pisti";
                    if (pm != null && Vector3.Distance(pm.ActiveWorldPosition, paddock) <= 48f)
                    {
                        MotorsportCircuitRaceManager.EnsureInstance().OpenTrackMenu(MotorsportDiscipline.MotoGpCircuit);
                    }
                    else if (PhonePanelController.TryValidateFastTravel(paddock, out string err, out bool isDriving, out Vector3 safeDest))
                    {
                        PhonePanelController.ExecuteFastTravelLanding(safeDest, paddock, null, isDriving);
                        GameFeelAudio.PlayCoinChime();
                        pm?.RaiseStatusMessage(en ? $"Teleported to {label}" : $"Işınlandın: {label}");
                    }
                    else
                    {
                        PhonePanelController.Instance?.SetCustomWaypoint(paddock, label);
                        pm?.RaiseStatusMessage(err);
                    }
                }, status: Wins(d != null ? d.motoGpRacesWon : 0));

            var pink = new Color(0.98f, 0.42f, 0.64f);
            int bestDrift = d != null ? Mathf.RoundToInt(d.bestDriftScore) : 0;
            Add("night_race", OurWorldIconId.RaceFlag, pink, en ? "Night Race Club" : "Gece Yarışları",
                bestDrift > 0 ? (en ? $"Best drift {bestDrift:N0}" : $"En iyi drift {bestDrift:N0}") : (en ? "Rival race, sprint and drift" : "Rakip yarışı, sprint ve drift"),
                en ? "Choose Race" : "Yarış Seç", pink, () =>
                {
                    Close();
                    NightRacingAndDriftManager.Instance?.OpenRaceMenu();
                }, status: Wins(d != null ? d.nightRacesWon : 0), value: Prize(450));

            Add("night", OurWorldIconId.GarageNitro, OurWorldUiKit.AccentGold, en ? "Quick 1v1 Race" : "Hemen 1'e 1 Yarış", en ? "Straight to the start line" : "Doğrudan başlangıç çizgisine",
                en ? "Race Now" : "Hemen Yarış", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    NightRacingAndDriftManager.Instance?.StartNightEvent(NightRaceMode.AydosRival1v1);
                }, value: Prize(350));

            bool islFound = d != null && d.discoveredLakeIsland;
            Add("lake", OurWorldIconId.Speedboat, OurWorldUiKit.AccentTeal, en ? "Lake Speedboat" : "Gölde Sürat Teknesi",
                islFound ? (en ? "Hidden island found" : "Gizli ada bulundu") : (en ? "Find the hidden island" : "Gizli adayı bul"),
                en ? "Board Boat" : "Tekneye Bin", OurWorldUiKit.AccentTeal, () =>
                {
                    Close();
                    LakeBoatingManager.Instance?.BoardBoat(speedboat: true);
                }, value: new UiArt.Chip("30 ₺", OurWorldIconId.UiCoins), done: islFound);

            Add("fishing", OurWorldIconId.UiTarget, OurWorldUiKit.AccentGold, en ? "Buoy Slalom" : "Şamandıra Slalomu", en ? "Weave through 8 buoys" : "8 şamandıranın arasından geç",
                en ? "Start" : "Başla", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    LakeBoatingManager.Instance?.StartBuoySlalomRace();
                }, status: Wins(d != null ? d.boatRacesWon : 0), value: Prize(250));
        }

        // ------------------------------------------------------------------ TAB 2: BUSINESSES
        private static readonly string[] BusinessPhotos = { "cafe", "kebab", "washbiz" };
        private static readonly string[] HomePhotos = { "home_lake", "home_mall", "home_villa" };
        private static readonly string[] ParkourPhotos = { "parkour_castle", "parkour_street", "parkour_mall" };
        private static readonly string[] PhotoQuestPhotos = { "clock", "lake", "castle", "mall", "farm", "drive", null, "night" };

        private void BuildTabBusinesses(bool en)
        {
            var mgr = PlayerBusinessEmpireManager.Instance;
            mgr?.AccruePassiveIncome();
            int pending = PlayerBusinessEmpireManager.PendingCash;

            Add(null, OurWorldIconId.UiBank, OurWorldUiKit.AccentGold, en ? "Business Safe" : "İşletme Kasası", en ? "Staff earn while you play" : "Çalışanların sen gezerken kazanır",
                pending > 0 ? (en ? $"Collect {pending} ₺" : $"{pending} ₺ Topla") : (en ? "Safe is Empty" : "Kasa Boş"), pending > 0 ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceSoft, () =>
                {
                    int got = mgr != null ? mgr.CollectPassiveIncome() : 0;
                    SetFooter(got > 0 ? (en ? $"Collected +{got} ₺" : $"+{got} ₺ kasadan alındı") : (en ? "Nothing to collect yet." : "Henüz birikmiş para yok."));
                    RefreshView();
                }, value: new UiArt.Chip(en ? $"{PlayerBusinessEmpireManager.GetTotalHourlyPassiveIncome()} ₺/h" : $"{PlayerBusinessEmpireManager.GetTotalHourlyPassiveIncome()} ₺/saat", OurWorldIconId.UiClock));

            for (int i = 0; i < PlayerBusinessEmpireManager.Catalog.Length; i++)
            {
                int idx = i;
                var b = PlayerBusinessEmpireManager.Catalog[i];
                string title = en ? b.NameEn : b.NameTr, photo = i < BusinessPhotos.Length ? BusinessPhotos[i] : null;
                if (!PlayerBusinessEmpireManager.IsOwned(i))
                {
                    Add(photo, b.IconId, b.BrandColor, title, After(en ? b.SubtitleEn : b.SubtitleTr), en ? "Buy" : "Satın Al", OurWorldUiKit.AccentGold, () =>
                    {
                        if (mgr != null && mgr.TryBuyBusiness(idx, out string msg)) SetFooter(msg); else SetFooter(en ? "Not enough cash!" : "Yetersiz bakiye!");
                        RefreshView();
                    }, value: new UiArt.Chip($"{b.BuyPrice:N0} ₺", OurWorldIconId.UiCoins));
                    continue;
                }
                int lv = PlayerBusinessEmpireManager.GetLevel(i), st = PlayerBusinessEmpireManager.GetStaffCount(i);
                Add(photo, b.IconId, b.BrandColor, title, en ? $"Level {lv}/3   Staff {st}/3" : $"Seviye {lv}/3   Çalışan {st}/3",
                    en ? "Serve" : "Çalış", OurWorldUiKit.AccentTeal, () =>
                    {
                        Close();
                        mgr?.StartServingShift(idx);
                    }, value: new UiArt.Chip(en ? $"{PlayerBusinessEmpireManager.GetHourlyPassiveIncome(i)} ₺/h" : $"{PlayerBusinessEmpireManager.GetHourlyPassiveIncome(i)} ₺/saat", OurWorldIconId.UiClock),
                    done: lv >= 3 && st >= 3, progress: (lv + st) / 6f,
                    btn2: lv < 3 ? (en ? $"Upgrade {b.UpgradeBaseCost * lv} ₺" : $"Geliştir {b.UpgradeBaseCost * lv} ₺") : st < 3 ? (en ? $"Hire {b.StaffCost} ₺" : $"Eleman {b.StaffCost} ₺") : null,
                    go2: () =>
                    {
                        string msg = "";
                        if (lv < 3) mgr?.TryUpgradeBusiness(idx, out msg);
                        else if (st < 3) mgr?.TryHireStaff(idx, out msg);
                        SetFooter(msg);
                        RefreshView();
                    });
            }
        }

        // ------------------------------------------------------------------ TAB 3: REAL ESTATE
        private void BuildTabRealEstate(bool en)
        {
            var mgr = RealEstatePortfolioManager.Instance;
            int rentDue = RealEstatePortfolioManager.GetPendingRentTotal();
            Add(null, OurWorldIconId.UiBank, OurWorldUiKit.AccentGold, en ? "Rent Income" : "Kira Geliri", en ? "Rent out the homes you own" : "Aldığın evleri kiraya ver",
                rentDue > 0 ? (en ? $"Collect {rentDue} ₺" : $"{rentDue} ₺ Topla") : (en ? "No Rent Yet" : "Kira Yok"), rentDue > 0 ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceSoft, () =>
                {
                    int got = mgr != null ? mgr.CollectAllRent() : 0;
                    SetFooter(got > 0 ? (en ? $"Collected +{got} ₺ rent" : $"+{got} ₺ kira toplandı") : (en ? "Rent out one of your homes first." : "Önce bir evini kiraya ver."));
                    RefreshView();
                });

            for (int i = 0; i < RealEstatePortfolioManager.Catalog.Length; i++)
            {
                int idx = i;
                var p = RealEstatePortfolioManager.Catalog[i];
                string title = en ? p.NameEn : p.NameTr, photo = i < HomePhotos.Length ? HomePhotos[i] : null;
                if (!RealEstatePortfolioManager.IsOwned(i))
                {
                    Add(photo, OurWorldIconId.RealEstateVilla, OurWorldUiKit.AccentTeal, title, Before(en ? p.DescEn : p.DescTr), en ? "Buy" : "Satın Al", OurWorldUiKit.AccentGold, () =>
                    {
                        if (mgr != null && mgr.TryBuyProperty(idx, out string msg)) SetFooter(msg); else SetFooter(en ? "Not enough cash!" : "Yetersiz bakiye!");
                        RefreshView();
                    }, value: new UiArt.Chip($"{p.BuyPrice:N0} ₺", OurWorldIconId.UiCoins));
                    continue;
                }
                bool rented = RealEstatePortfolioManager.IsRentedOut(i);
                int tier = RealEstatePortfolioManager.GetDecorTier(i);
                Add(photo, OurWorldIconId.RealEstateVilla, OurWorldUiKit.AccentTeal, title, en ? $"Decor {tier}/3" : $"Dekor {tier}/3", en ? "Go Home" : "Eve Git", OurWorldUiKit.AccentTeal, () =>
                    {
                        Close();
                        mgr?.RestAtProperty(idx);
                    }, status: rented ? new UiArt.Chip(en ? "Rented" : "Kirada", null, OurWorldUiKit.AccentGreen) : new UiArt.Chip(en ? "Yours" : "Senin"),
                    value: rented ? new UiArt.Chip(en ? $"{RealEstatePortfolioManager.GetPropertyRentPerHour(i)} ₺/h" : $"{RealEstatePortfolioManager.GetPropertyRentPerHour(i)} ₺/saat", OurWorldIconId.UiClock) : (UiArt.Chip?)null,
                    progress: tier / 3f,
                    btn2: rented ? (en ? "Stop Rent" : "Kiradan Al") : tier < 3 ? (en ? $"Decorate {p.DecorCost * tier} ₺" : $"Dekor {p.DecorCost * tier} ₺") : (en ? "Rent Out" : "Kiraya Ver"),
                    go2: () =>
                    {
                        string msg = "";
                        if (!rented && tier < 3) mgr?.TryUpgradeDecor(idx, out msg);
                        else mgr?.ToggleRentOut(idx, out msg);
                        SetFooter(msg);
                        RefreshView();
                    });
            }
        }

        // ------------------------------------------------------------------ TAB 4: FRIENDS AND PET
        private void BuildTabSocialAndPet(bool en)
        {
            var pet = PetCompanionManager.Instance;
            if (pet == null || !pet.HasPet)
            {
                void Adopt(string kind, string name)
                {
                    string msg = string.Empty;
                    pet?.AdoptPet(kind, name, out msg);
                    SetFooter(msg);
                    RefreshView();
                }
                Add(null, OurWorldIconId.PetDog, OurWorldUiKit.AccentGold, "Pati", en ? "Walks, rides and plays with you" : "Seninle gezer, biner ve oynar", en ? "Adopt Dog" : "Köpeği Sahiplen", OurWorldUiKit.AccentGold,
                    () => Adopt("dog", "Pati"), value: new UiArt.Chip(en ? "Free" : "Ücretsiz", OurWorldIconId.UiGift));
                Add(null, OurWorldIconId.PetCat, OurWorldUiKit.AccentTeal, "Pamuk", en ? "Walks, rides and plays with you" : "Seninle gezer, biner ve oynar", en ? "Adopt Cat" : "Kediyi Sahiplen", OurWorldUiKit.AccentTeal,
                    () => Adopt("cat", "Pamuk"), value: new UiArt.Chip(en ? "Free" : "Ücretsiz", OurWorldIconId.UiGift));
            }
            else
            {
                Add(null, pet.PetKind == "cat" ? OurWorldIconId.PetCat : OurWorldIconId.PetDog, OurWorldUiKit.AccentTeal, pet.PetName,
                    pet.HasDoghouse ? (en ? "Has a house in your garden" : "Bahçende kulübesi var") : (en ? "Would love a house" : "Bir kulübe istiyor"),
                    en ? "Play" : "Top At", OurWorldUiKit.AccentTeal, () =>
                    {
                        Close();
                        pet.ThrowFetchBall(out _);
                    }, value: new UiArt.Chip($"{pet.Affection}", OurWorldIconId.UiHealth),
                    btn2: pet.HasDoghouse ? null : (en ? "House 180 ₺" : "Kulübe 180 ₺"), go2: () =>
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
                Add(null, f.IconId, OurWorldUiKit.AccentCoral, f.Name, en ? f.PerkEn : f.PerkTr, en ? "Meet" : "Buluş", OurWorldUiKit.AccentTeal, () =>
                    {
                        Close();
                        soc?.TryMeetForCoffee(idx, out _);
                    }, status: new UiArt.Chip(SocialContactsAndSquadManager.GetTierLabel(pts, en)), value: new UiArt.Chip($"{pts}", OurWorldIconId.FriendsHeart), progress: pts / 100f,
                    btn2: pts >= 60 ? (en ? "Join Squad" : "Takıma Al") : (en ? "Gift 40 ₺" : "Hediye 40 ₺"), go2: () =>
                    {
                        string msg = "";
                        if (pts >= 60) soc?.TryInviteToSquad(idx, out msg);
                        else soc?.TrySendGift(idx, out msg);
                        SetFooter(msg);
                        RefreshView();
                    });
            }
        }

        // ------------------------------------------------------------------ TAB 5: PARKOUR AND PHOTOS
        private void BuildTabExploreAndPhoto(bool en)
        {
            int total = ParkourAndPhotoQuestManager.PhotoQuests.Length, shot = ParkourAndPhotoQuestManager.CompletedPhotoCount;
            Add("town", OurWorldIconId.CameraPhoto, OurWorldUiKit.AccentTeal, en ? "Photo Mode" : "Fotoğraf Modu",
                en ? $"Hidden memories {NeighborhoodCollectibleManager.CollectedCount}/{NeighborhoodCollectibleManager.TotalCount}" : $"Gizli hatıralar {NeighborhoodCollectibleManager.CollectedCount}/{NeighborhoodCollectibleManager.TotalCount}",
                en ? "Open Camera" : "Kamerayı Aç", OurWorldUiKit.AccentGold, () =>
                {
                    Close();
                    MobileDrivingAndPhotoHud.Instance?.OpenPhotoModePublic();
                }, value: new UiArt.Chip($"{shot}/{total}", OurWorldIconId.CameraPhoto), progress: total > 0 ? shot / (float)total : 0f);

            for (int i = 0; i < ParkourAndPhotoQuestManager.ParkourCourses.Length; i++)
            {
                int idx = i;
                var pk = ParkourAndPhotoQuestManager.ParkourCourses[i];
                Add(i < ParkourPhotos.Length ? ParkourPhotos[i] : null, OurWorldIconId.ParkourBoot, OurWorldUiKit.AccentGold, en ? pk.NameEn : pk.NameTr,
                    en ? $"{pk.Platforms.Length} jumps to the top" : $"{pk.Platforms.Length} atlayışla zirveye", en ? "Start" : "Başla", OurWorldUiKit.AccentTeal, () =>
                    {
                        Close();
                        ParkourAndPhotoQuestManager.Instance?.StartParkourCourse(idx);
                    }, value: new UiArt.Chip($"+{pk.RewardTl} ₺", OurWorldIconId.UiCoins), done: ParkourAndPhotoQuestManager.IsParkourCompleted(pk.Id));
            }

            for (int i = 0; i < ParkourAndPhotoQuestManager.PhotoQuests.Length; i++)
            {
                var q = ParkourAndPhotoQuestManager.PhotoQuests[i];
                bool done = ParkourAndPhotoQuestManager.IsPhotoCompleted(q.Id);
                Vector3 pinPos = q.SubjectPos;
                bool hasPos = !q.SpecialCar && !q.SpecialPet && !q.SpecialNight;
                Add(i < PhotoQuestPhotos.Length ? PhotoQuestPhotos[i] : null, q.SpecialPet ? OurWorldIconId.PetCat : OurWorldIconId.CameraPhoto, OurWorldUiKit.AccentSky, en ? q.NameEn : q.NameTr, en ? q.HintEn : q.HintTr,
                    done ? (en ? "Done" : "Çekildi") : hasPos ? (en ? "Show on Map" : "Haritada Göster") : (en ? "Open Camera" : "Kamerayı Aç"), done ? OurWorldUiKit.SurfaceSoft : OurWorldUiKit.AccentGold, () =>
                    {
                        if (done) return;
                        if (hasPos) { PhonePanelController.Instance?.SetCustomWaypoint(pinPos); Close(); }
                        else { Close(); MobileDrivingAndPhotoHud.Instance?.OpenPhotoModePublic(); }
                    }, value: done ? (UiArt.Chip?)null : new UiArt.Chip("+120 ₺", OurWorldIconId.UiCoins), done: done);
            }
        }

        // ------------------------------------------------------------------ CARDS
        /// <summary>"Street · what it sells" keeps the second half, "view · extra" the first: one short line is enough on a card.</summary>
        private static string After(string s) { int i = s.IndexOf('·'); return i < 0 ? s : s.Substring(i + 1).Trim(); }
        private static string Before(string s) { int i = s.IndexOf('·'); return i < 0 ? s : s.Substring(0, i).Trim(); }

        private void Add(string photo, OurWorldIconId icon, Color accent, string title, string line, string btn, Color btnColor, Action go,
            UiArt.Chip? status = null, UiArt.Chip? value = null, bool done = false, float progress = -1f, string btn2 = null, Action go2 = null)
        {
            UiArt.AddTile(_content, new UiArt.Tile
            {
                Name = "HubTile", Photo = photo, Icon = icon, Accent = accent, Title = title, Line = line, Status = status, Value = value, Done = done, Progress = progress,
                Button = btn, ButtonColor = btnColor, OnButton = go, Button2 = btn2, OnButton2 = go2, PictureHeight = 140f
            });
        }
    }
}
