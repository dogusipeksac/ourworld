using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// 3-Tab Fishing, Scuba Spearfishing &amp; Live Fish Market Hub:
    /// 1. Balık Pazarı: Live fluctuating fish prices (3-min cycle, ★ Fish of the Day +65%), per-species Sell (1 / All) &amp; Sell All!
    /// 2. Ekipman &amp; Yem: Upgrade Fishing Rod (Lv.1–5), Harpoon (Lv.1–4), Scuba Tank (Lv.1–4) &amp; buy/equip 4 Bait tiers!
    /// 3. Ansiklopedi: 14-species Trophy Log with personal best weights (kg), habitats &amp; Fishing Mastery level!
    /// </summary>
    public sealed class FishMarketPanelController : MonoBehaviour
    {
        public static FishMarketPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private enum FishTab { Market = 0, Gear = 1, Encyclopedia = 2 }
        private FishTab _activeTab = FishTab.Market;

        private UiShell _shell;
        private string _drawn;
        private float _refreshTimer;
        private static readonly Color AccentAqua = new Color(.18f, .78f, .88f);

        /// <summary>Picture of each species, in catalogue order.</summary>
        private static readonly OurWorldIconId[] FishIcons =
        {
            OurWorldIconId.FishSilver, OurWorldIconId.FishBlue, OurWorldIconId.FishTrout, OurWorldIconId.FishBonito, OurWorldIconId.FishGreen, OurWorldIconId.FishGold, OurWorldIconId.FishCatfish,
            OurWorldIconId.FishOctopus, OurWorldIconId.FishBonito, OurWorldIconId.FishSword, OurWorldIconId.FishLobster, OurWorldIconId.FishRed, OurWorldIconId.FishLegend, OurWorldIconId.FishBlue,
            OurWorldIconId.FishGarfish, OurWorldIconId.FishPorgy, OurWorldIconId.FishBarracuda, OurWorldIconId.FishMahi, OurWorldIconId.FishTurbot, OurWorldIconId.FishScorpion, OurWorldIconId.FishMoray, OurWorldIconId.FishLion,
            OurWorldIconId.FishAmberjack, OurWorldIconId.FishDentex, OurWorldIconId.FishSailfish
        };

        private static bool IsEn => LocalizationService.IsEnglish;

        public static FishMarketPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_FishMarketPanel");
            return go.AddComponent<FishMarketPanelController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        private void OnEnable() => FishingSimulationEconomy.OnFishingDataChanged += RefreshAll;

        private void OnDisable()
        {
            FishingSimulationEconomy.OnFishingDataChanged -= RefreshAll;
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
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 1f)
            {
                _refreshTimer = 0f;
                RefreshAll();
            }
        }

        public void Open(int initialTab = 0)
        {
            if (_shell == null) BuildUi();
            IsOpen = true;
            _refreshTimer = 0f;
            _shell.Root.SetActive(true);
            _shell.Say("");
            if (PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, true);
            SelectTab((FishTab)Mathf.Clamp(initialTab, 0, 2));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _shell?.Root.SetActive(false);
            if (PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void SelectTab(FishTab tab)
        {
            _activeTab = tab;
            _drawn = null;
            _shell.Content.anchoredPosition = Vector2.zero;
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        private void BuildUi() => _shell = UiShell.Create(transform, "FishMarket", 192, new Vector2(1400f, 870f), OurWorldIconId.UiFish, AccentAqua, Close, 4, 306f,
            new[] { OurWorldIconId.UiCoins, OurWorldIconId.UiDive, OurWorldIconId.ShopBook }, tab => SelectTab((FishTab)tab));

        private static Vector3 At => PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
        private static int Have(SaveData d, int i) => d != null && d.fishSpeciesCounts != null && i < d.fishSpeciesCounts.Length ? d.fishSpeciesCounts[i] : 0;
        private static float Best(SaveData d, int i) => d != null && d.fishBestWeights != null && i < d.fishBestWeights.Length ? d.fishBestWeights[i] : 0f;

        private void RefreshAll()
        {
            if (!IsOpen || _shell == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            FishingSimulationEconomy.GetFishingLevelProgress(out int lv, out int cxp, out int nxp);
            _shell.Title.text = en ? "Fish Market" : "Balık Pazarı";
            string next = FarmEconomyManager.FormatDuration(FishingSimulationEconomy.GetMarketSecondsRemaining(), en);
            _shell.Sub.text = en ? $"Angler level {lv}  ·  {cxp}/{nxp} XP  ·  new prices in {next}" : $"Balıkçı seviyesi {lv}  ·  {cxp}/{nxp} XP  ·  yeni fiyatlara {next}";
            _shell.SetMoney(d != null ? d.money : 0);
            _shell.SetTabs((int)_activeTab, en ? "Market" : "Pazar", en ? "Gear" : "Ekipman", en ? "Fish Book" : "Balık Defteri");

            // Redraw only when something on the cards changed: a rebuild under the finger would eat the tap.
            string state = State(d, en);
            if (state == _drawn) return;
            _drawn = state;
            _shell.Clear();
            if (_activeTab == FishTab.Market) FillMarket(d, en); else if (_activeTab == FishTab.Gear) FillGear(en); else FillBook(d, en);
        }

        private string State(SaveData d, bool en)
        {
            var sb = new System.Text.StringBuilder().Append((int)_activeTab).Append(en).Append(d != null ? d.money : 0);
            FishingSimulationEconomy.GetActiveRestaurantOrder(out int sp, out int req, out int reward);
            sb.Append('|').Append(sp).Append(',').Append(req).Append(',').Append(reward).Append(FishingSimulationEconomy.HarpoonLevel).Append(FishingSimulationEconomy.ScubaLevel).Append(FishingSimulationEconomy.HasSpecialTank);
            for (int i = 0; i < FishingSimulationEconomy.SpeciesCount; i++) sb.Append('|').Append(Have(d, i)).Append(',').Append(FishingSimulationEconomy.GetLiveUnitPrice(i)).Append(',').Append(Best(d, i));
            if (_activeTab == FishTab.Gear) sb.Append(OurWorld.Fishing.FishingProgress.CarriedCount).Append(OurWorldIapManager.HasSimFishingSonar).Append(OurWorldIapManager.IsOwned(OurWorldIapCatalog.FishingCaptainRodId));
            return sb.ToString();
        }

        private static UiArt.Chip? Trend(int trend, bool hot, bool en) => hot ? new UiArt.Chip(en ? "Hot" : "Fırsat", OurWorldIconId.TrophyStar, OurWorldUiKit.AccentGold)
            : trend == 0 ? (UiArt.Chip?)null : new UiArt.Chip(trend >= 0 ? $"▲ %{trend}" : $"▼ %{Mathf.Abs(trend)}", null, trend >= 0 ? OurWorldUiKit.AccentGreen : OurWorldUiKit.AccentCoral);

        private void FillMarket(SaveData d, bool en)
        {
            int count = FishingSimulationEconomy.GetCoolerFishCount(), val = FishingSimulationEconomy.GetCoolerTotalValue();
            _shell.Add(new UiArt.Tile
            {
                Name = "Cooler", Photo = "fishing", Icon = OurWorldIconId.FarmBasket, Accent = AccentAqua, PictureHeight = 150f, Title = en ? "Your Cooler" : "Buzlu Kasan", Highlight = count > 0,
                Line = en ? $"{count} of {FishingSimulationEconomy.CoolerCapacity} fish" : $"{count} / {FishingSimulationEconomy.CoolerCapacity} balık", Value = new UiArt.Chip($"{val} ₺", OurWorldIconId.UiCoins),
                Button = en ? "Sell All" : "Hepsini Sat", ButtonColor = OurWorldUiKit.AccentGold, ButtonOn = count > 0, OnButton = () =>
                {
                    int earned = FishingSimulationEconomy.SellAllCoolerFish(At);
                    ShowFooter(IsEn ? $"All fish sold: +{earned} ₺" : $"Tüm balıklar satıldı: +{earned} ₺");
                    RefreshAll();
                }
            });
            FishingSimulationEconomy.GetActiveRestaurantOrder(out int spIdx, out int req, out int reward);
            FishSpeciesSpec want = FishingSimulationEconomy.Catalog[spIdx];
            int have = Have(d, spIdx);
            _shell.Add(new UiArt.Tile
            {
                Name = "Order", Icon = FishIcons[spIdx], Accent = OurWorldUiKit.AccentCoral, PictureHeight = 150f, Title = en ? "Restaurant Order" : "Restoran Siparişi", Highlight = have >= req,
                Line = $"{req} × {(en ? want.NameEn : want.NameTr)}", Status = new UiArt.Chip($"{Mathf.Min(have, req)}/{req}", OurWorldIconId.UiFish), Value = reward > 0 ? new UiArt.Chip($"+{reward} ₺", OurWorldIconId.UiCoins) : (UiArt.Chip?)null,
                Button = have >= req ? (en ? "Deliver" : "Teslim Et") : (en ? $"{req - have} more to catch" : $"{req - have} balık daha tut"), ButtonOn = have >= req, OnButton = () =>
                {
                    FishingSimulationEconomy.TryFulfillRestaurantOrder(out string fb);
                    ShowFooter(fb);
                    RefreshAll();
                }
            });

            var order = new List<int>(FishingSimulationEconomy.SpeciesCount);
            for (int i = 0; i < FishingSimulationEconomy.SpeciesCount; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                bool ha = Have(d, a) > 0, hb = Have(d, b) > 0;
                if (ha != hb) return ha ? -1 : 1;
                int t = FishingSimulationEconomy.GetMarketTrendPercent(b).CompareTo(FishingSimulationEconomy.GetMarketTrendPercent(a));
                return t != 0 ? t : a.CompareTo(b);
            });
            int hot = FishingSimulationEconomy.GetHotFishIndex();
            foreach (int id in order)
            {
                int i = id, n = Have(d, i);
                FishSpeciesSpec sp = FishingSimulationEconomy.Catalog[i];
                Color rarity = FishingSimulationEconomy.RarityColor(sp.Rarity);
                _shell.Add(new UiArt.Tile
                {
                    Name = "Fish_" + i, Icon = FishIcons[i % FishIcons.Length], Accent = rarity, PictureHeight = 150f, Title = en ? sp.NameEn : sp.NameTr, TitleSize = 21, Highlight = n > 0,
                    Line = $"{FishingSimulationEconomy.GetLiveUnitPrice(i)} ₺/kg  ·  {FishingSimulationEconomy.RarityLabel(sp.Rarity, en)}", Status = n > 0 ? new UiArt.Chip("×" + n) : (UiArt.Chip?)null, Value = Trend(FishingSimulationEconomy.GetMarketTrendPercent(i), i == hot, en),
                    Button = n > 0 ? (en ? "Sell 1" : "1 Sat") : (en ? "None caught" : "Sende yok"), ButtonOn = n > 0, OnButton = () => { FishingSimulationEconomy.SellSingleSpecies(i, 1, At); RefreshAll(); },
                    Button2 = n > 0 ? $"+{FishingSimulationEconomy.QuoteSpecies(i, n)} ₺" : null, OnButton2 = () => { int all = Have(FishingSimulationEconomy.Data, i); if (all > 0) FishingSimulationEconomy.SellSingleSpecies(i, all, At); RefreshAll(); }
                });
            }
        }

        private void FillGear(bool en)
        {
            OurWorld.Fishing.FishingRig rig = OurWorld.Fishing.FishingProgress.Rig;
            void Link(string name, OurWorldIconId icon, string photo, Color accent, string title, string line, string button, System.Action go, UiArt.Chip? value = null) =>
                _shell.Add(new UiArt.Tile { Name = name, Icon = icon, Photo = photo, Accent = accent, PictureHeight = 150f, Title = title, Line = line, Value = value, Button = button, OnButton = go, OnTap = go });
            string open = en ? "Open" : "Aç";
            var iap = OurWorldIapManager.Instance;
            bool hasSpecialTank = FishingSimulationEconomy.HasSpecialTank;
            OurWorldIapProductSpec diveSpec = OurWorldIapCatalog.Find(OurWorldIapCatalog.SimDivingScubaId);
            string divePrice = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.SimDivingScubaId) : (en ? diveSpec.FallbackPriceEn : diveSpec.FallbackPriceTr);
            _shell.Add(new UiArt.Tile
            {
                Name = "SpecialScubaTank", Icon = OurWorldIconId.DiveSpecialTank, Accent = OurWorldUiKit.AccentGold, PictureHeight = 150f,
                Title = en ? diveSpec.TitleEn : diveSpec.TitleTr, TitleSize = 21, Highlight = !hasSpecialTank, Done = hasSpecialTank,
                Line = en ? diveSpec.DescEn : diveSpec.DescTr,
                Status = new UiArt.Chip(en ? "SPECIAL · STORE" : "ÖZEL · MAĞAZA", OurWorldIconId.UiCrown, OurWorldUiKit.AccentGold),
                Value = hasSpecialTank ? (UiArt.Chip?)null : new UiArt.Chip(divePrice, OurWorldIconId.UiCrown),
                Button = hasSpecialTank ? (en ? "Active (60:00)" : "Aktif (1 Saat)") : (en ? $"Buy · {divePrice}" : $"Satın Al · {divePrice}"),
                ButtonOn = !hasSpecialTank, ButtonColor = OurWorldUiKit.AccentGold,
                OnButton = () =>
                {
                    OurWorldIapManager mgr = OurWorldIapManager.EnsureInstance();
                    mgr.Buy(OurWorldIapCatalog.SimDivingScubaId);
                    if (!string.IsNullOrEmpty(mgr.LastStatusMessage)) ShowFooter(mgr.LastStatusMessage);
                    RefreshAll();
                }
            });
            bool hasFishingSonar = OurWorldIapManager.HasSimFishingSonar;
            OurWorldIapProductSpec fishSpec = OurWorldIapCatalog.Find(OurWorldIapCatalog.SimFishingSonarId);
            string fishPrice = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.SimFishingSonarId) : (en ? fishSpec.FallbackPriceEn : fishSpec.FallbackPriceTr);
            _shell.Add(new UiArt.Tile
            {
                Name = "SimFishingSonar", Icon = OurWorldIconId.TackleRod, Accent = AccentAqua, PictureHeight = 150f,
                Title = en ? fishSpec.TitleEn : fishSpec.TitleTr, TitleSize = 21, Highlight = !hasFishingSonar, Done = hasFishingSonar,
                Line = en ? fishSpec.DescEn : fishSpec.DescTr,
                Status = new UiArt.Chip(en ? "SPECIAL · STORE" : "ÖZEL · MAĞAZA", OurWorldIconId.UiCrown, OurWorldUiKit.AccentGold),
                Value = hasFishingSonar ? (UiArt.Chip?)null : new UiArt.Chip(fishPrice, OurWorldIconId.UiCrown),
                Button = hasFishingSonar ? (en ? "Active" : "Aktif") : (en ? $"Buy · {fishPrice}" : $"Satın Al · {fishPrice}"),
                ButtonOn = !hasFishingSonar, ButtonColor = OurWorldUiKit.AccentGold,
                OnButton = () =>
                {
                    OurWorldIapManager mgr = OurWorldIapManager.EnsureInstance();
                    mgr.Buy(OurWorldIapCatalog.SimFishingSonarId);
                    if (!string.IsNullOrEmpty(mgr.LastStatusMessage)) ShowFooter(mgr.LastStatusMessage);
                    RefreshAll();
                }
            });
            Link("OpenTackle", OurWorldIconId.TackleRod, "fishing", AccentAqua, en ? "Tackle Shop" : "Olta Takımı", $"{rig.Rod.Name} · {rig.Reel.Name}", open, () => OpenFishingPanel(OurWorld.Fishing.FishingPanel.Tab.Tackle));

            int h = FishingSimulationEconomy.HarpoonLevel; bool hMax = h >= 4;
            _shell.Add(new UiArt.Tile
            {
                Name = "Harpoon", Icon = OurWorldIconId.UiTarget, Accent = OurWorldUiKit.AccentCoral, PictureHeight = 150f, Title = en ? "Harpoon" : "Zıpkın", Progress = h / 4f, Done = hMax,
                Line = en ? $"{FishingSimulationEconomy.HarpoonNamesEn[h - 1]} · {FishingSimulationEconomy.HarpoonRanges[h - 1]:0} m" : $"{FishingSimulationEconomy.HarpoonNamesTr[h - 1]} · {FishingSimulationEconomy.HarpoonRanges[h - 1]:0} m", Status = new UiArt.Chip($"{h}/4"),
                Button = hMax ? (en ? "Best level" : "En iyi seviye") : (en ? $"Upgrade · {FishingSimulationEconomy.HarpoonUpgradeCosts[h]} ₺" : $"Yükselt · {FishingSimulationEconomy.HarpoonUpgradeCosts[h]} ₺"), ButtonOn = !hMax, ButtonColor = OurWorldUiKit.AccentGold,
                OnButton = () => { FishingSimulationEconomy.TryUpgradeHarpoon(out string fb); ShowFooter(fb); RefreshAll(); }
            });
            int s = FishingSimulationEconomy.ScubaLevel; bool sMax = s >= 4;
            _shell.Add(new UiArt.Tile
            {
                Name = "Scuba", Icon = OurWorldIconId.UiDive, Accent = OurWorldUiKit.AccentSky, PictureHeight = 150f, Title = en ? "Diving Gear" : "Dalış Takımı", Progress = s / 4f, Done = sMax,
                Line = en ? $"{FishingSimulationEconomy.ScubaNamesEn[s - 1]} · {FishingSimulationEconomy.ScubaOxygenSecs[s - 1]:0} s of air" : $"{FishingSimulationEconomy.ScubaNamesTr[s - 1]} · {FishingSimulationEconomy.ScubaOxygenSecs[s - 1]:0} sn hava", Status = new UiArt.Chip($"{s}/4"),
                Button = sMax ? (en ? "Best level" : "En iyi seviye") : (en ? $"Upgrade · {FishingSimulationEconomy.ScubaUpgradeCosts[s]} ₺" : $"Yükselt · {FishingSimulationEconomy.ScubaUpgradeCosts[s]} ₺"), ButtonOn = !sMax, ButtonColor = OurWorldUiKit.AccentGold,
                OnButton = () => { FishingSimulationEconomy.TryUpgradeScuba(out string fb); ShowFooter(fb); RefreshAll(); }
            });
            Link("Cooler", OurWorldIconId.FarmBasket, null, OurWorldUiKit.AccentTeal, en ? "Bigger Cooler" : "Daha Büyük Kasa", en ? $"Holds {FishingSimulationEconomy.CoolerCapacity} fish" : $"{FishingSimulationEconomy.CoolerCapacity} balık alır", en ? "Upgrade" : "Yükselt", () =>
            {
                bool ok = FishingSimulationEconomy.UpgradeAccessory(0);
                ShowFooter(ok ? (IsEn ? "Upgraded" : "Yükseltildi") : (IsEn ? "Best level reached or not enough money" : "En iyi seviyede ya da paran yetmiyor"));
                RefreshAll();
            });
            Link("FishingTab_Bait", OurWorldIconId.TackleWorm, null, OurWorldUiKit.AccentGreen, en ? "Bait" : "Yem", $"{rig.Bait.Name} ×{OurWorld.Fishing.FishingProgress.BaitCount(rig.Bait.id)}", open, () => OpenFishingPanel(OurWorld.Fishing.FishingPanel.Tab.Bait));
            Link("FishingTab_Bag", OurWorldIconId.GenericBag, null, OurWorldUiKit.AccentGold, en ? "Fish Bag" : "Balık Çantası", $"{OurWorld.Fishing.FishingProgress.CarriedCount}/{OurWorld.Fishing.FishingProgress.BagCapacity}  ·  {OurWorld.Fishing.FishingProgress.CarriedValue()} ₺", open, () => OpenFishingPanel(OurWorld.Fishing.FishingPanel.Tab.Bag));
            Link("FishingTab_Species", OurWorldIconId.TrophyStar, null, OurWorldUiKit.AccentGold, en ? "Records" : "Rekorlar", en ? $"{OurWorld.Fishing.FishingProgress.Save.records.Count} of {OurWorld.Fishing.FishingCatalog.AllSpecies.Length} species" : $"{OurWorld.Fishing.FishingProgress.Save.records.Count} / {OurWorld.Fishing.FishingCatalog.AllSpecies.Length} tür", open, () => OpenFishingPanel(OurWorld.Fishing.FishingPanel.Tab.Species));
            Link("FishingTab_Goals", OurWorldIconId.UiCalendar, null, OurWorldUiKit.AccentCoral, en ? "Goals" : "Hedefler", en ? "Daily and weekly" : "Günlük ve haftalık", open, () => OpenFishingPanel(OurWorld.Fishing.FishingPanel.Tab.Goals));
            Link("Tournament", OurWorldIconId.RaceFlag, "sea", OurWorldUiKit.AccentSky, en ? "Tournament" : "Turnuva", en ? "Collect your prize" : "Ödülünü al", en ? "Claim" : "Ödülü Al", () => { ShowFooter((IsEn ? "Tournament prize: " : "Turnuva ödülü: ") + FishingSimulationEconomy.ClaimTournament() + " ₺"); RefreshAll(); });

            bool owns = OurWorldIapManager.IsOwned(OurWorldIapCatalog.FishingCaptainRodId);
            if (OurWorldIapManager.IsVisibleInMenus(OurWorldIapCatalog.FishingCaptainRodId)) _shell.Add(new UiArt.Tile
            {
                Name = "IapRod", Icon = OurWorldIconId.UiCrown, Accent = OurWorldUiKit.AccentGold, PictureHeight = 150f, Title = en ? "Golden Captain Rod" : "Altın Kaptan Oltası", TitleSize = 21, Line = en ? "With a neon harpoon, looks only" : "Neon zıpkınla, yalnız görünüm", Done = owns,
                Button = owns ? (en ? "Owned" : "Sahipsin") : iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.FishingCaptainRodId) : "₺14,99", ButtonOn = !owns, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.FishingCaptainRodId)
            });
            if (OurWorldIapManager.IsVisibleInMenus(OurWorldIapCatalog.FishingLegendaryBaitId)) _shell.Add(new UiArt.Tile
            {
                Name = "IapBait", Icon = OurWorldIconId.UiGift, Accent = OurWorldUiKit.AccentGold, PictureHeight = 150f, Title = en ? "Legendary Bait Chest" : "Efsanevi Yem Sandığı", TitleSize = 21, Line = en ? "10 shrimp, 10 live garfish" : "10 karides, 10 canlı zargana",
                Button = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.FishingLegendaryBaitId) : "₺9,99", ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.FishingLegendaryBaitId)
            });
        }

        private void FillBook(SaveData d, bool en)
        {
            for (int i = 0; i < FishingSimulationEconomy.SpeciesCount; i++)
            {
                FishSpeciesSpec sp = FishingSimulationEconomy.Catalog[i];
                float best = Best(d, i);
                bool found = best > .01f;
                string where = sp.Habitat == FishHabitat.Lake ? (en ? "Emerald Lake" : "Zümrüt Göleti") : sp.Habitat == FishHabitat.StraitAndCoast ? (en ? "Göksu Strait" : "Göksu Boğazı") : (en ? "Open sea, diving" : "Açık deniz, dalış");
                Color rarity = FishingSimulationEconomy.RarityColor(sp.Rarity);
                _shell.Add(new UiArt.Tile
                {
                    Name = "Species_" + i, Icon = FishIcons[i % FishIcons.Length], IconTint = found ? (Color?)null : new Color(.02f, .06f, .1f, .8f), Accent = found ? rarity : new Color(.4f, .5f, .58f), PictureHeight = 188f, TitleSize = 21,
                    Title = found ? (en ? sp.NameEn : sp.NameTr) : "???", Line = found ? $"{where}\n{(en ? "at least" : "en az")} {FishingSimulationEconomy.MinimumSizes[i]} cm  ·  {sp.BasePrice} ₺/kg" : $"{where}\n{sp.MinWeightKg:0.0}-{sp.MaxWeightKg:0.0} kg",
                    Status = new UiArt.Chip(FishingSimulationEconomy.RarityLabel(sp.Rarity, en), null, rarity), Value = found ? new UiArt.Chip($"{best:0.0} kg", OurWorldIconId.TrophyStar) : (UiArt.Chip?)null, Locked = !found
                });
            }
        }

        private void ShowFooter(string msg) => _shell?.Say(msg);

        private void OpenFishingPanel(OurWorld.Fishing.FishingPanel.Tab tab)
        {
            Close();
            OurWorld.Fishing.FishingPanel.Open(tab);
        }
    }
}
