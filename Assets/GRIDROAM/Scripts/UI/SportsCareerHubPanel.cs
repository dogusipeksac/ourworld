using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// 3-Tab Kuzeyyaka Sports Career, Athlete Training &amp; Championship Hub:
    /// 1. Turnuvalar: All 5 Sports (Football 3v3, Basketball 2v2, Volleyball 2v2, Tennis 1v1, Swimming) with League Tier,
    ///    Wins, Records &amp; 1-tap GPS pin straight to each court!
    /// 2. Antrenman: Train Speed, Power, Technique &amp; Stamina (Lv.1–10) — genuinely boosts on-field physics!
    /// 3. Ekipman &amp; Sponsor: Buy Pro Cleats, Basketball Shoes, Carbon Racket, Swimsuit &amp; sign up to 2.3x Sponsors!
    /// </summary>
    public sealed class SportsCareerHubPanel : MonoBehaviour
    {
        public static SportsCareerHubPanel Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private int _activeTab;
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

        // Tab 0: 5 Sport League Rows + Kuzeyyaka Cup Ladder
        private readonly Text[] _sportRowLabels = new Text[5];
        private Text _cupBannerTxt;

        // Tab 1: 4 Athlete Stats
        private readonly Text[] _statBtnLabels = new Text[4];

        // Tab 2: Pro Gear + Sponsor
        private Text _sponsorInfoTxt;
        private Text _sponsorBtnTxt;
        private readonly Text[] _gearBtnLabels = new Text[4];
        private Text _iapNeonCleatsTxt;

        private static readonly Color CardBg      = new Color(0.085f, 0.223f, 0.336f, 0.96f);
        private static readonly Color AccentGreen = new Color(0.18f,  0.80f,  0.48f,  1f);
        private static readonly Color AccentGold  = new Color(0.98f,  0.78f,  0.28f,  1f);
        private static readonly Color TextLight   = new Color(0.96f,  0.98f,  1f,     1f);

        private static bool IsEn => LocalizationService.IsEnglish;

        // Verified court coordinates in Kuzeyyaka Island
        private static readonly Vector3[] SportCoords =
        {
            new Vector3(-41f, 0f, -18f), // 0: Football Pitch
            new Vector3(-41f, 0f, -66f), // 1: Basketball Court
            new Vector3(-16f, 0f, -40f), // 2: Sand Volleyball Court
            new Vector3(-41f, 0f, -42f), // 3: Tennis Court
            new Vector3( 16f, 0f, -40f), // 4: Swimming Pool
        };

        public static SportsCareerHubPanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_SportsCareerHub");
            return go.AddComponent<SportsCareerHubPanel>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        private void OnEnable() => SportsCareerSimulation.OnSportsCareerChanged += RefreshAll;

        private void OnDisable()
        {
            SportsCareerSimulation.OnSportsCareerChanged -= RefreshAll;
            if (IsOpen && PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open(int tab = 0)
        {
            if (_panelRoot == null) BuildUi();
            IsOpen = true;
            _panelRoot.SetActive(true);
            if (_footerText != null) _footerText.text = string.Empty;
            PlayerModeController.Instance?.SetModalLock(this, true);
            SelectTab(Mathf.Clamp(tab, 0, 2));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void SelectTab(int tab)
        {
            _activeTab = tab;
            for (int i = 0; i < 3; i++)
            {
                bool active = i == tab;
                if (_tabBodies[i] != null) _tabBodies[i].SetActive(active);
                if (_tabBgs[i] != null) _tabBgs[i].color = active ? AccentGreen : CardBg;
                if (_tabLabels[i] != null) _tabLabels[i].color = active ? new Color(0.04f, 0.08f, 0.10f, 1f) : TextLight;
            }
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);
            OurWorldUiKit.EnsureInitialized();

            _canvasObj = new GameObject("Canvas_SportsCareerHub");
            _canvasObj.layer = LayerMask.NameToLayer("UI");
            _canvasObj.transform.SetParent(transform, false);
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 195;
            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("SportsCareerRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero; rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject card = CreateRect("Card", _panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 860f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.62f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentGreen, heightPx: 140f, alpha: 0.15f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentGreen.r, AccentGreen.g, AccentGreen.b, 0.36f));

            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -14f), new Vector2(880f, 38f), 28, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _subText = CreateText("Sub", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -52f), new Vector2(960f, 26f), 17, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);

            GameObject walletPill = CreateRect("WalletPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-108f, -44f), new Vector2(190f, 44f), new Color(0.08f, 0.24f, 0.18f, 0.96f), OurWorldUiKit.PillSprite);
            _moneyText = CreateText("Money", walletPill.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 22, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            Button closeBtn = CreateButton("CloseBtn", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-42f, -44f), new Vector2(54f, 44f), new Color(0.55f, 0.18f, 0.20f, 0.95f),
                "✕", 22, TextLight, out _);
            closeBtn.onClick.AddListener(Close);

            string[] tabs = { "🏆 Ligler & Sahalar", "💪 Antrenman", "👟 Pro Ekipman & Sponsor" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button tb = CreateButton($"Tab_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f + i * 336f, -110f), new Vector2(322f, 48f), CardBg,
                    tabs[i], 19, TextLight, out Text tl, out Image tbg);
                _tabBgs[i] = tbg; _tabLabels[i] = tl;
                tb.onClick.AddListener(() => SelectTab(idx));
            }

            for (int i = 0; i < 3; i++)
            {
                _tabBodies[i] = CreateRect($"TabBody_{i}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(34f, -148f), new Vector2(1332f, 656f), Color.clear, null, pivotTopLeft: true);
            }

            BuildLeaguesTab(_tabBodies[0].transform);
            BuildTrainingTab(_tabBodies[1].transform);
            BuildGearAndSponsorTab(_tabBodies[2].transform);

            _footerText = CreateText("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 14f), new Vector2(-68f, 34f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            _footerText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footerText.rectTransform.anchoredPosition = new Vector2(0f, 14f);

            _panelRoot.SetActive(false);
        }

        private void BuildLeaguesTab(Transform parent)
        {
            // Live Kuzeyyaka Cup 3-Stage Tournament Bracket Banner
            GameObject cupBar = CreateRect("CupBracketBanner", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(1332f, 68f), new Color(0.16f, 0.24f, 0.14f, 0.96f), OurWorldUiKit.PillSprite, pivotTopLeft: true);
            OurWorldUiKit.AddHairlineBorder(cupBar.transform, OurWorldUiKit.PillOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.45f));
            _cupBannerTxt = CreateText("CupTxt", cupBar.transform, new Vector2(0f, 0f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(-32f, 0f), 18, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                GameObject row = CreateRect($"SportRow_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, -80f - i * 108f), new Vector2(1332f, 96f), CardBg, OurWorldUiKit.CardSprite, pivotTopLeft: true);

                _sportRowLabels[i] = CreateText("Lbl", row.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(26f, 0f), new Vector2(960f, 0f), 19, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
                _sportRowLabels[i].rectTransform.pivot = new Vector2(0f, 0.5f);

                Button gpsBtn = CreateButton("GpsBtn", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-150f, 0f), new Vector2(250f, 54f), AccentGreen,
                    "📍 Sahaya Git (GPS)", 18, new Color(0.04f, 0.08f, 0.10f, 1f), out _);
                gpsBtn.onClick.AddListener(() =>
                {
                    PhonePanelController.Instance?.SetCustomWaypoint(SportCoords[idx]);
                    Close();
                });
            }
        }

        private void BuildTrainingTab(Transform parent)
        {
            float cardW = 654f; float cardH = 220f;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                int row = i / 2; int col = i % 2;
                Button b = CreateButton($"TrainStat_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(col * (cardW + 24f), -row * (cardH + 24f)), new Vector2(cardW, cardH),
                    new Color(0.108f, 0.274f, 0.407f, 0.96f), string.Empty, 20, TextLight, out _statBtnLabels[i], pivotTopLeft: true);
                b.onClick.AddListener(() =>
                {
                    SportsCareerSimulation.TryTrainStat((AthleteStatKind)idx, out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                });
            }
        }

        private void BuildGearAndSponsorTab(Transform parent)
        {
            GameObject spBanner = CreateRect("SponsorBanner", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(1332f, 124f), new Color(0.14f, 0.22f, 0.14f, 0.96f), OurWorldUiKit.CardSprite, pivotTopLeft: true);
            OurWorldUiKit.AddHairlineBorder(spBanner.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.45f));

            _sponsorInfoTxt = CreateText("SponsorInfo", spBanner.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(880f, 92f), 20, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _sponsorInfoTxt.rectTransform.pivot = new Vector2(0f, 0.5f);

            Button spBtn = CreateButton("SignSponsorBtn", spBanner.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-190f, 0f), new Vector2(320f, 62f), AccentGold,
                string.Empty, 19, new Color(0.06f, 0.08f, 0.10f, 1f), out _sponsorBtnTxt);
            spBtn.onClick.AddListener(() =>
            {
                SportsCareerSimulation.TrySignNextSponsor(out string fb);
                ShowFooter(fb);
                RefreshAll();
            });

            float gW = 654f; float gH = 152f;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                int row = i / 2; int col = i % 2;
                Button gb = CreateButton($"Gear_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(col * (gW + 24f), -144f - row * (gH + 16f)), new Vector2(gW, gH), CardBg,
                    string.Empty, 18, TextLight, out _gearBtnLabels[i], pivotTopLeft: true);
                gb.onClick.AddListener(() =>
                {
                    SportsCareerSimulation.TryBuyProGear(idx, out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                });
            }

            // Purely Cosmetic Real-Money Micro-IAP (₺9,99 Neon Gold Cleats — ZERO pay-to-win!)
            Button iapCleats = CreateButton("IapNeonCleats", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -490f), new Vector2(1332f, 112f), new Color(0.42f, 0.30f, 0.08f, 0.96f),
                string.Empty, 19, AccentGold, out _iapNeonCleatsTxt, pivotTopLeft: true);
            iapCleats.onClick.AddListener(() => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.SportNeonCleatsId));
        }

        private void RefreshAll()
        {
            if (!IsOpen || _panelRoot == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int money = d != null ? d.money : 0;

            SportsCareerSimulation.GetCareerLevel(out int lv, out int cxp, out int nxp);
            int spTier = SportsCareerSimulation.SponsorTier;
            string spName = en ? SportsCareerSimulation.SponsorNamesEn[spTier] : SportsCareerSimulation.SponsorNamesTr[spTier];

            _titleText.text = en ? "🏆 Kuzeyyaka Pro Sports Career & Training Center" : "🏆 Kuzeyyaka Spor Kariyeri, Antrenman & Turnuva Merkezi";
            _subText.text = en
                ? $"Athlete Career Lv.{lv} ({cxp}/{nxp} XP) · Sponsor: {spName} · Matches: {(d != null ? d.sportsTotalMatchesPlayed : 0)} · Prizes: {(d != null ? d.sportsTotalPrizeMoney : 0)} ₺"
                : $"Sporcu Kariyeri Sv.{lv} ({cxp}/{nxp} XP) · Sponsor: {spName} · Maç: {(d != null ? d.sportsTotalMatchesPlayed : 0)} · Ödül: {(d != null ? d.sportsTotalPrizeMoney : 0)} ₺";
            _moneyText.text = $"{money} ₺";

            if (_activeTab == 0) RefreshLeagues(d, en);
            else if (_activeTab == 1) RefreshTraining(en);
            else RefreshGearAndSponsor(d, lv, spTier, en);
        }

        private void RefreshLeagues(SaveData d, bool en)
        {
            if (_cupBannerTxt != null)
            {
                SportsCareerSimulation.GetCupProgress(out int cupsWon, out int stage);
                string s0 = stage == 0 ? (en ? "▶ Quarterfinal (+250 ₺)" : "▶ Çeyrek Final (+250 ₺)") : (en ? "✓ Quarterfinal" : "✓ Çeyrek Final");
                string s1 = stage == 1 ? (en ? "▶ Semifinal (+450 ₺)" : "▶ Yarı Final (+450 ₺)") : (stage > 1 ? (en ? "✓ Semifinal" : "✓ Yarı Final") : (en ? "🔒 Semifinal" : "🔒 Yarı Final"));
                string s2 = stage == 2 ? (en ? "▶ FINAL (+900 ₺ 🏆)" : "▶ ŞAMPİYONLUK FİNALİ (+900 ₺ 🏆)") : (en ? "🔒 Final (+900 ₺)" : "🔒 Final (+900 ₺)");
                _cupBannerTxt.text = en
                    ? $"🏆 KUZEYYAKA CUP (Cups Won: {cupsWon})   |   {s0}   →   {s1}   →   {s2}"
                    : $"🏆 KUZEYYAKA KUPASI (Kazanılan Kupa: {cupsWon})   |   {s0}   →   {s1}   →   {s2}";
            }

            int fw = d != null ? d.footballWins : 0; int fl = d != null ? d.footballLeagueTier : 0;
            int fd = d != null ? d.footballDraws : 0; int floss = d != null ? d.footballLosses : 0;
            int fpts = d != null ? d.footballLeaguePoints : 0;
            float fbest = d != null ? d.footballBestRating : 0f;
            FootballDifficultyProfile fDiff = FootballDifficultyProfile.GetProfile(SportsCareerSimulation.GetFootballDifficultyTier());
            string fNextClub = en ? fDiff.ClubNameEn : fDiff.ClubNameTr;
            string fBestStr = fbest > 0.1f ? $"{fbest:0.0}/10" : "—";
            int bw = d != null ? d.basketballWins : 0; int bl = d != null ? d.basketballLeagueTier : 0;
            int bloss = d != null ? d.basketballLosses : 0;
            int bpts = d != null ? d.basketballLeaguePoints : 0;
            int bBestPts = d != null ? d.basketballBestGamePoints : 0;
            float bBestEff = d != null ? d.basketballBestEfficiency : 0f;
            BasketballDifficultyProfile bDiff = BasketballDifficultyProfile.GetProfile(SportsCareerSimulation.GetBasketballDifficultyTier());
            string bNextClub = en ? bDiff.ClubNameEn : bDiff.ClubNameTr;
            string bBestStr = bBestPts > 0 ? $"{bBestPts} {(en ? "PTS" : "Sayı")} / EFF {bBestEff:0.0}" : "—";
            int vw = d != null ? d.volleyballWins : 0; int vl = d != null ? d.volleyballLeagueTier : 0;
            int vloss = d != null ? d.volleyballLosses : 0;
            int vpts = d != null ? d.volleyballLeaguePoints : 0;
            int vKills = d != null ? d.volleyballCareerKills : 0;
            int vAces = d != null ? d.volleyballCareerAces : 0;
            int vBlocks = d != null ? d.volleyballCareerBlocks : 0;
            float vBestSpd = d != null ? d.volleyballBestSpikeKmh : 0f;
            VolleyballDifficultyProfile vDiff = VolleyballDifficultyProfile.GetProfile(SportsCareerSimulation.GetVolleyballDifficultyTier());
            string vNextClub = en ? vDiff.ClubNameEn : vDiff.ClubNameTr;
            string vBestStr = vBestSpd > 10f ? $"{vBestSpd:0} km/s" : "—";
            int tw = d != null ? d.tennisWins : 0; int tl = d != null ? d.tennisLeagueTier : 0;
            int tloss = d != null ? d.tennisLosses : 0;
            int tpts = d != null ? d.tennisLeaguePoints : 0;
            int tAces = d != null ? d.tennisCareerAces : 0;
            int tWin = d != null ? d.tennisCareerWinners : 0;
            int ttW = d != null ? d.tableTennisWins : 0;
            int ttL = d != null ? d.tableTennisLosses : 0;
            TennisDifficultyProfile tDiff = TennisDifficultyProfile.GetProfile(SportsCareerSimulation.GetTennisDifficultyTier());
            string tNextOpp = en ? tDiff.OpponentNameEn : tDiff.OpponentNameTr;
            int sw = d != null ? d.swimWins : 0;
            int sl = d != null ? d.swimLeagueTier : 0;
            int sGold = d != null ? d.swimGoldMedals : 0;
            int sSilv = d != null ? d.swimSilverMedals : 0;
            int sBrz = d != null ? d.swimBronzeMedals : 0;
            float pb50 = d != null && d.bestSwim50mSeconds >= SportsCareerSimulation.MinValidSwim50mSeconds ? d.bestSwim50mSeconds : 0f;
            int shLic = d != null ? d.shootingLicenceTier : 0;
            float shPb = d != null ? d.bestShooting25mPrecisionDecimal : 0f;
            string shLicStr = ShootingRangeScoring.GetLicenceLabel(shLic, en);

            _sportRowLabels[0].text = $"⚽ {(en ? "3v3 Football League (90' Match · Next: " : "3v3 Halı Saha Futbol Ligi (90' Maç · Rakip: ")}{fNextClub})\n" +
                                      $"   {SportsCareerSimulation.LeagueTierName(fl, en)} · {(en ? "Record" : "Skor")}: {fw}G-{fd}B-{floss}M ({fpts} {(en ? "pts" : "p")}) · {(en ? "Best Rating" : "En İyi Puan")}: {fBestStr}";
            _sportRowLabels[1].text = $"🏀 {(en ? "2v2 Basketball League (4Q · 24s Shot Clock · Next: " : "2v2 Basketbol Ligi (4Ç · 24sn Hücum · Rakip: ")}{bNextClub})\n" +
                                      $"   {SportsCareerSimulation.LeagueTierName(bl, en)} · {(en ? "Record" : "Skor")}: {bw}G-{bloss}M ({bpts} {(en ? "pts" : "p")}) · {(en ? "Best" : "Rekor")}: {bBestStr}";
            _sportRowLabels[2].text = $"🏐 {(en ? "2v2 Volleyball League (Bo3/Bo5 · 25pt Rally · Next: " : "2v2 Voleybol Ligi (Bo3/Bo5 · 25 Sayı · Rakip: ")}{vNextClub})\n" +
                                      $"   {SportsCareerSimulation.LeagueTierName(vl, en)} · {(en ? "Record" : "Skor")}: {vw}G-{vloss}M ({vpts} {(en ? "pts" : "p")}) · {(en ? "Stats" : "İst.")}: {vKills}K/{vAces}A/{vBlocks}B · {(en ? "Peak" : "Rekor")}: {vBestStr}";
            _sportRowLabels[3].text = $"🎾 {(en ? "1v1 Tennis Open & Ping-Pong (Next: " : "1v1 Tenis Açık & Masa Tenisi (Rakip: ")}{tNextOpp})\n" +
                                      $"   {SportsCareerSimulation.LeagueTierName(tl, en)} · {tw}G-{tloss}M ({tpts}p) · {tAces}A/{tWin}W · {(en ? "Serve" : "Servis")}: {(d != null ? d.bestTennisServeKmh : 0f):0} km/s · 🏓 {ttW}G-{ttL}M";
            _sportRowLabels[4].text = $"🏊 {(en ? "Swimming (50/100/200m) & 🎯 Shooting Range" : "Yüzme (50/100/200m) & 🎯 Atış Poligonu")}\n" +
                                      $"   {SportsCareerSimulation.LeagueTierName(sl, en)} · {sw}W ({sGold}🥇/{sSilv}🥈/{sBrz}🥉) · 50m PB: {(pb50 > 0.1f ? $"{pb50:F2}s" : "—")} · 🎯 {shLicStr} (PB: {(shPb > 0.1f ? $"{shPb:F1}" : "—")})";
        }

        private void RefreshTraining(bool en)
        {
            string[] titlesTr = { "⚡ Hız & Çeviklik", "💥 Şut & Smaç Gücü", "🎯 Teknik & Falso", "❤️ Dayanıklılık" };
            string[] titlesEn = { "⚡ Speed & Agility", "💥 Shot & Spike Power", "🎯 Technique & Curve", "❤️ Stamina" };
            string[] descTr =
            {
                "Futbol, basketbol ve yüzmede daha yüksek koşu/yüzme hızı.",
                "Futbolda 130 km/s'ye kadar şut hızı, güçlü smaç ve servisler.",
                "Daha geniş altın şut/servis zamanlama bölgesi ve yüksek falso.",
                "Sprint, bilek çalımı ve kayarak müdahale için hızlı enerji dolumu."
            };
            string[] descEn =
            {
                "Higher sprint & swim velocity across every arena.",
                "Harder football shots (up to 130 km/h), spikes & serves.",
                "Wider golden sweet-spot windows & sharper curve physics.",
                "Faster stamina recovery for sprints, feints & dives."
            };

            for (int i = 0; i < 4; i++)
            {
                var st = (AthleteStatKind)i;
                int lv = SportsCareerSimulation.GetStatLevel(st);
                int cost = SportsCareerSimulation.GetTrainingCost(st);
                string t = en ? titlesEn[i] : titlesTr[i];
                string d = en ? descEn[i] : descTr[i];
                _statBtnLabels[i].text = lv >= SportsCareerSimulation.MaxStatLevel
                    ? $"{t}  [MAX Sv.10]\n{d}"
                    : $"{t}  [Sv.{lv} / 10]\n{d}\n\nAntrenman Yap → {cost} ₺";
            }
        }

        private void RefreshGearAndSponsor(SaveData d, int careerLv, int spTier, bool en)
        {
            if (spTier < SportsCareerSimulation.MaxSponsorTier)
            {
                int next = spTier + 1;
                string nextNm = en ? SportsCareerSimulation.SponsorNamesEn[next] : SportsCareerSimulation.SponsorNamesTr[next];
                int req = SportsCareerSimulation.SponsorRequiredCareerLv[next];
                _sponsorInfoTxt.text = en
                    ? $"🤝 Current Sponsor: {SportsCareerSimulation.SponsorNamesEn[spTier]}\nNext Contract: {nextNm} (Requires Career Lv.{req})"
                    : $"🤝 Aktif Sponsor: {SportsCareerSimulation.SponsorNamesTr[spTier]}\nSıradaki Anlaşma: {nextNm} (Kariyer Sv.{req} gerekir)";
                _sponsorBtnTxt.text = careerLv >= req ? (en ? "Sign Contract!" : "Anlaşmayı İmzala!") : $"Kariyer Sv.{req} Gerekir";
            }
            else
            {
                _sponsorInfoTxt.text = en
                    ? "🏆 Top Champions Gold Sponsor Active!\nAll sports match prizes are multiplied by 2.3x!"
                    : "🏆 En Üst Şampiyonlar Altın Sponsoru Aktif!\nTüm spor maç ödüllerin 2.3 katı ödeniyor!";
                _sponsorBtnTxt.text = "✓ MAX Sponsor";
            }

            bool g0 = d != null && d.ownsProCleats;
            bool g1 = d != null && d.ownsProHoopsShoes;
            bool g2 = d != null && d.ownsCarbonRacket;
            bool g3 = d != null && d.ownsProSwimSuit;

            _gearBtnLabels[0].text = g0
                ? "⚽ Pro Karbon Krampon\n✓ KUŞANILDI (+%8 Hız, +%10 Şut Gücü)"
                : $"⚽ Pro Karbon Krampon ({SportsCareerSimulation.ProCleatsCost} ₺)\nFutbolda kalıcı +%8 koşu hızı & +%10 şut gücü!";
            _gearBtnLabels[1].text = g1
                ? "🏀 Pro Basketbol Ayakkabısı\n✓ KUŞANILDI (+%8 Hız, Geniş Yeşil Şut)"
                : $"🏀 Pro Basketbol Ayakkabısı ({SportsCareerSimulation.ProHoopsShoesCost} ₺)\nBasketbolda daha geniş yeşil 3'lük penceresi & hız!";
            _gearBtnLabels[2].text = g2
                ? "🎾 Karbon Tenis Raketi\n✓ KUŞANILDI (+%12 Servis Gücü & Kontrol)"
                : $"🎾 Karbon Tenis Raketi ({SportsCareerSimulation.CarbonRacketCost} ₺)\nTeniste kalıcı +%12 servis hızı & keskin kontrol!";
            _gearBtnLabels[3].text = g3
                ? "🏊 Hidrodinamik Yarış Mayosu\n✓ KUŞANILDI (+%12 Yüzme Hızı)"
                : $"🏊 Hidrodinamik Yarış Mayosu ({SportsCareerSimulation.ProSwimSuitCost} ₺)\nYüzme yarışlarında kalıcı +%12 kulaç hızı!";

            var iap = OurWorldIapManager.Instance;
            string pCleats = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.SportNeonCleatsId) : "₺9,99";
            bool ownsCleats = OurWorldIapManager.IsOwned(OurWorldIapCatalog.SportNeonCleatsId);
            if (_iapNeonCleatsTxt != null)
                _iapNeonCleatsTxt.text = ownsCleats
                    ? (en ? "✨ Neon Gold Cleats & Star Trail (Cosmetic Only)\n✓ OWNED & SHINING ON EVERY PITCH" : "✨ Neon Altın Krampon & Yıldız İzi (Sadece Görünüş)\n✓ SAHİPSİN & SAHALARDA PARLIYOR")
                    : (en ? $"✨ Neon Gold Cleats & Star Trail (Purely Cosmetic · Zero Stat Boost!) · {pCleats}\nStand out on the football pitch & courts with gleaming neon gold style!"
                          : $"✨ Neon Altın Krampon & Yıldız İzi (Sadece Görünüş · Ek Güç Vermez!) · {pCleats}\nFutbol ve spor sahalarında dikkat çekici neon altın görünümle fark yarat!");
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
