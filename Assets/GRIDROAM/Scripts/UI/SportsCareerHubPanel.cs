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
        private UiShell _shell;

        private static readonly Color Green = new Color(.30f, .80f, .50f);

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
            if (_shell == null) BuildUi();
            IsOpen = true;
            _shell.Root.SetActive(true);
            _shell.Say("");
            PlayerModeController.Instance?.SetModalLock(this, true);
            SelectTab(Mathf.Clamp(tab, 0, 2));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _shell?.Root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void SelectTab(int tab)
        {
            _activeTab = tab;
            Fill(true);
        }

        private void BuildUi() => _shell = UiShell.Create(transform, "SportsCareer", 195, new Vector2(1400f, 860f), OurWorldIconId.TrophyStar, Green, Close, 3, 312f,
            new[] { OurWorldIconId.SportFootball, OurWorldIconId.UiEnergy, OurWorldIconId.StyleShoes }, SelectTab);

        private void RefreshAll() => Fill(false);

        private void Fill(bool toTop)
        {
            if (!IsOpen || _shell == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            SportsCareerSimulation.GetCareerLevel(out int lv, out int cxp, out int nxp);
            _shell.Title.text = en ? "Sports Career" : "Spor Kariyeri";
            _shell.Sub.text = en ? $"Level {lv}   {cxp}/{nxp} XP   {(d != null ? d.sportsTotalMatchesPlayed : 0)} matches" : $"Seviye {lv}   {cxp}/{nxp} XP   {(d != null ? d.sportsTotalMatchesPlayed : 0)} maç";
            _shell.SetMoney(d != null ? d.money : 0);
            _shell.SetTabs(_activeTab, en ? "Leagues" : "Ligler", en ? "Training" : "Antrenman", en ? "Gear" : "Ekipman");
            _shell.Clear(toTop);
            if (_activeTab == 0) FillLeagues(d, en);
            else if (_activeTab == 1) FillTraining(en);
            else FillGear(d, lv, en);
        }

        private void FillLeagues(SaveData d, bool en)
        {
            SportsCareerSimulation.GetCupProgress(out int cups, out int stage);
            string[] stages = en ? new[] { "Quarterfinal", "Semifinal", "Final" } : new[] { "Çeyrek final", "Yarı final", "Final" };
            int[] prizes = { 250, 450, 900 };
            stage = Mathf.Clamp(stage, 0, 2);
            _shell.Add(new UiArt.Tile
            {
                Icon = OurWorldIconId.TrophyStar, Accent = OurWorldUiKit.AccentGold, Highlight = true, PictureHeight = 150f, Title = en ? "Kuzeyyaka Cup" : "Kuzeyyaka Kupası", Line = en ? $"Next: {stages[stage]}" : $"Sırada: {stages[stage]}",
                Progress = stage / 3f, Status = cups > 0 ? new UiArt.Chip(en ? $"{cups} won" : $"{cups} kupa") : (UiArt.Chip?)null, Value = new UiArt.Chip($"+{prizes[stage]} ₺", OurWorldIconId.UiCoins),
                Button = en ? "Go to the Pitch" : "Sahaya Git", ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => GoTo(0)
            });
            FootballDifficultyProfile f = FootballDifficultyProfile.GetProfile(SportsCareerSimulation.GetFootballDifficultyTier());
            BasketballDifficultyProfile b = BasketballDifficultyProfile.GetProfile(SportsCareerSimulation.GetBasketballDifficultyTier());
            VolleyballDifficultyProfile v = VolleyballDifficultyProfile.GetProfile(SportsCareerSimulation.GetVolleyballDifficultyTier());
            TennisDifficultyProfile t = TennisDifficultyProfile.GetProfile(SportsCareerSimulation.GetTennisDifficultyTier());
            string Versus(string enName, string trName) => en ? $"Next: {enName}" : $"Rakip: {trName}";
            League(0, "football", OurWorldIconId.SportFootball, en ? "Football 3v3" : "Futbol 3'e 3", Versus(f.ClubNameEn, f.ClubNameTr), d != null ? d.footballLeagueTier : 0, d != null ? d.footballWins : 0, en);
            League(1, "basketball", OurWorldIconId.SportBasketball, en ? "Basketball 2v2" : "Basketbol 2'ye 2", Versus(b.ClubNameEn, b.ClubNameTr), d != null ? d.basketballLeagueTier : 0, d != null ? d.basketballWins : 0, en);
            League(2, "volleyball", OurWorldIconId.SportVolleyball, en ? "Beach Volleyball" : "Plaj Voleybolu", Versus(v.ClubNameEn, v.ClubNameTr), d != null ? d.volleyballLeagueTier : 0, d != null ? d.volleyballWins : 0, en);
            League(3, "tennis", OurWorldIconId.SportTennis, en ? "Tennis" : "Tenis", Versus(t.OpponentNameEn, t.OpponentNameTr), d != null ? d.tennisLeagueTier : 0, d != null ? d.tennisWins : 0, en);
            float pb = d != null && d.bestSwim50mSeconds >= SportsCareerSimulation.MinValidSwim50mSeconds ? d.bestSwim50mSeconds : 0f;
            League(4, "pool", OurWorldIconId.SportSwimming, en ? "Swimming" : "Yüzme", pb > .1f ? (en ? $"Best 50 m: {pb:F2} s" : $"En iyi 50 m: {pb:F2} sn") : (en ? "50, 100 and 200 metres" : "50, 100 ve 200 metre"), d != null ? d.swimLeagueTier : 0, d != null ? d.swimWins : 0, en);
        }

        private void League(int sport, string photo, OurWorldIconId icon, string title, string line, int tier, int wins, bool en) => _shell.Add(new UiArt.Tile
        {
            Name = "SportRow_" + sport, Photo = photo, Icon = icon, Accent = Green, PictureHeight = 158f, Title = title, Line = line, Status = new UiArt.Chip(SportsCareerSimulation.LeagueTierName(tier, en)),
            Value = wins > 0 ? new UiArt.Chip(en ? $"{wins} wins" : $"{wins} galibiyet", OurWorldIconId.TrophyStar) : (UiArt.Chip?)null, Button = en ? "Go to the Court" : "Sahaya Git", ButtonColor = Green, OnButton = () => GoTo(sport)
        });

        private void GoTo(int sport)
        {
            PhonePanelController.Instance?.SetCustomWaypoint(SportCoords[sport]);
            Close();
        }

        private void FillTraining(bool en)
        {
            AddSportsProTile(en);
            string[] tr = { "Hız", "Güç", "Teknik", "Dayanıklılık" }, eng = { "Speed", "Power", "Technique", "Stamina" };
            string[] lineTr = { "Daha hızlı koş ve yüz", "Daha sert şut ve smaç", "Daha kolay isabet ve falso", "Enerjin daha çabuk dolar" };
            string[] lineEn = { "Run and swim faster", "Harder shots and spikes", "Easier aim and curve", "Energy refills faster" };
            OurWorldIconId[] icons = { OurWorldIconId.StyleShoes, OurWorldIconId.UiEnergy, OurWorldIconId.UiTarget, OurWorldIconId.UiHealth };
            Color[] tints = { OurWorldUiKit.AccentSky, OurWorldUiKit.AccentGold, OurWorldUiKit.AccentTeal, OurWorldUiKit.AccentCoral };
            for (int i = 0; i < 4; i++)
            {
                var stat = (AthleteStatKind)i;
                int lv = SportsCareerSimulation.GetStatLevel(stat);
                bool max = lv >= SportsCareerSimulation.MaxStatLevel;
                _shell.Add(new UiArt.Tile
                {
                    Name = "TrainStat_" + i, Icon = icons[i], Accent = tints[i], PictureHeight = 146f, Title = en ? eng[i] : tr[i], Line = en ? lineEn[i] : lineTr[i], Progress = lv / (float)SportsCareerSimulation.MaxStatLevel, Done = max,
                    Status = new UiArt.Chip($"{lv}/{SportsCareerSimulation.MaxStatLevel}"), Value = max ? (UiArt.Chip?)null : new UiArt.Chip($"{SportsCareerSimulation.GetTrainingCost(stat)} ₺", OurWorldIconId.UiCoins),
                    Button = max ? (en ? "Complete" : "Tamamlandı") : (en ? "Train" : "Çalış"), ButtonOn = !max, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () =>
                    {
                        SportsCareerSimulation.TryTrainStat(stat, out string fb);
                        _shell.Say(fb);
                        RefreshAll();
                    }
                });
            }
        }

        private void AddSportsProTile(bool en)
        {
            OurWorldIapManager iap = OurWorldIapManager.Instance;
            bool proOwned = OurWorldIapManager.HasSimSportsPro;
            OurWorldIapProductSpec spec = OurWorldIapCatalog.Find(OurWorldIapCatalog.SimSportsProId);
            if (spec == null) return;
            string price = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.SimSportsProId) : (en ? spec.FallbackPriceEn : spec.FallbackPriceTr);
            _shell.Add(new UiArt.Tile
            {
                Name = "SimSportsPro", Icon = OurWorldIconId.UiCrown, Accent = OurWorldUiKit.AccentGold, PictureHeight = 150f,
                Title = en ? spec.TitleEn : spec.TitleTr, Line = en ? spec.DetailEn : spec.DetailTr, Highlight = !proOwned, Done = proOwned,
                Status = new UiArt.Chip(en ? "SPECIAL · STORE" : "ÖZEL · MAĞAZA", OurWorldIconId.UiCrown, OurWorldUiKit.AccentGold),
                Value = proOwned ? (UiArt.Chip?)null : new UiArt.Chip(price, OurWorldIconId.UiCrown),
                Button = proOwned ? (en ? "Active" : "Aktif") : (en ? $"Buy · {price}" : $"Satın Al · {price}"),
                ButtonOn = !proOwned, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () =>
                {
                    OurWorldIapManager mgr = OurWorldIapManager.EnsureInstance();
                    mgr.Buy(OurWorldIapCatalog.SimSportsProId);
                    if (!string.IsNullOrEmpty(mgr.LastStatusMessage)) _shell.Say(mgr.LastStatusMessage);
                    RefreshAll();
                }
            });
        }

        private void FillGear(SaveData d, int careerLv, bool en)
        {
            AddSportsProTile(en);
            int tier = SportsCareerSimulation.SponsorTier;
            bool top = tier >= SportsCareerSimulation.MaxSponsorTier;
            int next = Mathf.Min(tier + 1, SportsCareerSimulation.MaxSponsorTier), need = SportsCareerSimulation.SponsorRequiredCareerLv[next];
            string[] names = en ? SportsCareerSimulation.SponsorNamesEn : SportsCareerSimulation.SponsorNamesTr;
            _shell.Add(new UiArt.Tile
            {
                Icon = OurWorldIconId.UiCrown, Accent = OurWorldUiKit.AccentGold, Highlight = true, PictureHeight = 150f, Title = "Sponsor", Line = top ? names[tier] : (en ? $"Next: {names[next]}" : $"Sırada: {names[next]}"), Done = top,
                Button = top ? (en ? "Best Sponsor" : "En İyi Sponsor") : careerLv >= need ? (en ? "Sign" : "İmzala") : (en ? $"Needs level {need}" : $"Seviye {need} gerekir"), ButtonOn = !top && careerLv >= need, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () =>
                {
                    SportsCareerSimulation.TrySignNextSponsor(out string fb);
                    _shell.Say(fb);
                    RefreshAll();
                }
            });
            Gear(0, OurWorldIconId.StyleShoes, "Pro Krampon", "Pro Cleats", "Hız +%8, şut gücü +%10", "Speed +8%, shot power +10%", SportsCareerSimulation.ProCleatsCost, d != null && d.ownsProCleats, en);
            Gear(1, OurWorldIconId.SportBasketball, "Pro Basketbol Ayakkabısı", "Pro Hoops Shoes", "Hız +%8, daha kolay şut", "Speed +8%, easier shots", SportsCareerSimulation.ProHoopsShoesCost, d != null && d.ownsProHoopsShoes, en);
            Gear(2, OurWorldIconId.SportTennis, "Karbon Raket", "Carbon Racket", "Servis gücü +%12", "Serve power +12%", SportsCareerSimulation.CarbonRacketCost, d != null && d.ownsCarbonRacket, en);
            Gear(3, OurWorldIconId.SportSwimming, "Yarış Mayosu", "Race Swimsuit", "Yüzme hızı +%12", "Swim speed +12%", SportsCareerSimulation.ProSwimSuitCost, d != null && d.ownsProSwimSuit, en);

            OurWorldIapManager iap = OurWorldIapManager.Instance;
            bool owned = OurWorldIapManager.IsOwned(OurWorldIapCatalog.SportNeonCleatsId);
            if (OurWorldIapManager.IsVisibleInMenus(OurWorldIapCatalog.SportNeonCleatsId)) _shell.Add(new UiArt.Tile
            {
                Name = "IapCleats", Icon = OurWorldIconId.StyleShoes, IconTint = new Color(1f, .86f, .42f), Accent = OurWorldUiKit.AccentGold, PictureHeight = 150f, Title = en ? "Neon Gold Cleats" : "Neon Altın Krampon", Line = en ? "Look only, no extra power" : "Sadece görünüş, ek güç vermez", Done = owned,
                Status = new UiArt.Chip(en ? "Special" : "Özel", OurWorldIconId.UiCrown), Button = owned ? (en ? "Owned" : "Sahipsin") : iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.SportNeonCleatsId) : "₺9,99", ButtonOn = !owned,
                ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.SportNeonCleatsId)
            });
        }

        private void Gear(int idx, OurWorldIconId icon, string tr, string eng, string lineTr, string lineEn, int price, bool owned, bool en) => _shell.Add(new UiArt.Tile
        {
            Name = "Gear_" + idx, Icon = icon, Accent = OurWorldUiKit.AccentSky, PictureHeight = 150f, Title = en ? eng : tr, Line = en ? lineEn : lineTr, Done = owned, Value = owned ? (UiArt.Chip?)null : new UiArt.Chip($"{price:N0} ₺", OurWorldIconId.UiCoins),
            Button = owned ? (en ? "Equipped" : "Kuşanıldı") : (en ? "Buy" : "Satın Al"), ButtonOn = !owned, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () =>
            {
                SportsCareerSimulation.TryBuyProGear(idx, out string fb);
                _shell.Say(fb);
                RefreshAll();
            }
        });
    }
}
