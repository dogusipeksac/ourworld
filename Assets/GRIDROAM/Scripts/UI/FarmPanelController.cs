using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// FarmVille-style Interactive Farm &amp; Live Commodity Trading Hub (3 Tabs):
    /// 1. Tarlalarım: 10-crop seed selector, FarmVille bulk tools (Plant All / Water All / Fertilize / Harvest All)
    ///    and an interactive live grid of every unlocked 3D plot!
    /// 2. Tarım Borsası: Live fluctuating market prices (updates every 3 min) with per-item Sell (1 / All),
    ///    trend badges (▲/▼/★), Net Profit tracker, Sell All &amp; Workshop shortcut!
    /// 3. Genişlet &amp; Hayvanlar: Buy expandable 3D land parcels (+6 plots each), livestock, sprinklers &amp; supplies.
    /// </summary>
    public sealed class FarmPanelController : MonoBehaviour
    {
        public static FarmPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private enum FarmTab { Plots = 0, Seeds = 1, Market = 2, Upgrades = 3 }
        private FarmTab _activeTab = FarmTab.Plots;

        private UiShell _shell;
        private string _drawn;
        private float _liveRefreshTimer;

        private static readonly Color AccentTeal   = new Color(0.14f,  0.74f,  0.66f,  1f);
        private static readonly Color AccentGold   = new Color(0.98f,  0.78f,  0.28f,  1f);
        private static readonly Color AccentGreen  = new Color(0.22f,  0.80f,  0.46f,  1f);

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        public static FarmPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_FarmPanelController");
            return go.AddComponent<FarmPanelController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUi();
        }

        private void OnEnable()
        {
            FarmEconomyManager.OnFarmDataChanged += RefreshAll;
        }

        private void OnDisable()
        {
            FarmEconomyManager.OnFarmDataChanged -= RefreshAll;
            if (IsOpen && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen) return;
            _liveRefreshTimer += Time.unscaledDeltaTime;
            if (_liveRefreshTimer >= 1.0f)
            {
                _liveRefreshTimer = 0f;
                RefreshAll();
            }
        }

        public void Open()
        {
            if (_shell == null) BuildUi();
            IsOpen = true;
            _liveRefreshTimer = 0f;
            _shell.Root.SetActive(true);
            _shell.Say("");
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, true);
            }
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _shell?.Root.SetActive(false);
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
            GameFeelAudio.PlayUiClick();
        }

        private void SelectTab(FarmTab tab)
        {
            _activeTab = tab;
            _drawn = null;
            _shell.Content.anchoredPosition = Vector2.zero;
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        private void BuildUi() => _shell = UiShell.Create(transform, "Farm", 190, new Vector2(1400f, 870f), OurWorldIconId.FarmBasket, OurWorldUiKit.AccentGreen, Close, 5, 282f,
            new[] { OurWorldIconId.FarmTomato, OurWorldIconId.ShopSeeds, OurWorldIconId.UiCoins, OurWorldIconId.FarmSprinkler }, tab => SelectTab((FarmTab)tab));

        private List<FarmPlotInteractable> GetActivePlots()
        {
            var list = new List<FarmPlotInteractable>(FarmPlotInteractable.AllPlots.Count);
            for (int i = 0; i < FarmPlotInteractable.AllPlots.Count; i++)
            {
                FarmPlotInteractable p = FarmPlotInteractable.AllPlots[i];
                if (p != null && p.gameObject.activeInHierarchy) list.Add(p);
            }
            return list;
        }

        private void HandlePlotCardClick(FarmPlotInteractable plot)
        {
            if (plot == null || !plot.gameObject.activeInHierarchy) return;
            bool en = IsEn;
            FarmCropSpec spec = FarmEconomyManager.SelectedCropSpec;

            // Validate pre-conditions before walking Deniz over in 3D!
            if (plot.CurrentCrop == FarmCropType.None)
            {
                if (!FarmRealism.CanPlant(spec.Type))
                {
                    ShowFooter(en ? $"{spec.NameEn} is out of season ({FarmRealism.SeasonName(true)})." : $"{spec.NameTr} şu an mevsim dışı ({FarmRealism.SeasonName(false)}).");
                    return;
                }
                if (SaveManager.Instance == null || SaveManager.Instance.Data.money < spec.SeedCost)
                {
                    ShowFooter(en ? $"Need {spec.SeedCost} ₺ for {spec.NameEn} seeds." : $"{spec.NameTr} tohumu için {spec.SeedCost} ₺ gerekli.");
                    return;
                }
            }

            // When near the farm/garden, walk Deniz to the actual 3D plot so the player watches the real action!
            if (FarmLiveActionRunner.CanRunLiveAt(plot.transform))
            {
                var runner = FarmLiveActionRunner.EnsureInstance();
                if (runner.IsRunning) return;

                FarmToolKind tool;
                string label;
                Color col;
                if (plot.IsRipe)
                {
                    string nm = FarmEconomyManager.GetCropName(plot.CurrentCrop);
                    tool = FarmToolKind.HarvestBasket;
                    label = en ? $"🌾 Harvesting {nm}" : $"🌾 {nm} Hasat Ediliyor";
                    col = AccentGold;
                }
                else if (plot.CurrentCrop == FarmCropType.None)
                {
                    string nm = en ? spec.NameEn : spec.NameTr;
                    tool = FarmToolKind.Trowel;
                    label = en ? $"🌱 Planting {nm}" : $"🌱 {nm} Ekiliyor";
                    col = AccentGreen;
                }
                else if (!plot.IsWatered)
                {
                    string nm = FarmEconomyManager.GetCropName(plot.CurrentCrop);
                    tool = FarmToolKind.WateringCan;
                    label = en ? $"💧 Watering {nm}" : $"💧 {nm} Sulanıyor";
                    col = new Color(0.28f, 0.78f, 0.98f, 1f);
                }
                else if (!plot.IsFertilized && FarmEconomyManager.Data != null && FarmEconomyManager.Data.invFertilizer > 0)
                {
                    string nm = FarmEconomyManager.GetCropName(plot.CurrentCrop);
                    tool = FarmToolKind.SeedSack;
                    label = en ? $"✨ Fertilizing {nm}" : $"✨ {nm} Gübreleniyor";
                    col = AccentGold;
                }
                else if (plot.Pests >= 0.05f || plot.Weeds >= 0.05f || plot.GrowthProgress < 0.99f)
                {
                    string nm = FarmEconomyManager.GetCropName(plot.CurrentCrop);
                    tool = FarmToolKind.Trowel;
                    label = en ? $"🌿 Tending {nm}" : $"🌿 {nm} Çapalanıyor";
                    col = AccentTeal;
                }
                else
                {
                    string left = FarmEconomyManager.FormatDuration(plot.RemainingSeconds, en);
                    ShowFooter(en ? $"Growing... ready in {left}." : $"Büyüyor... hasada {left} kaldı.");
                    return;
                }

                runner.RunPlotAction(plot, tool, label, col, 1.55f, reopenPanelAfter: true, onClimax: () => ExecuteSinglePlotStep(plot, en));
                return;
            }

            ExecuteSinglePlotStep(plot, en);
            RefreshAll();
        }

        private void ExecuteSinglePlotStep(FarmPlotInteractable plot, bool en)
        {
            if (plot == null || !plot.gameObject.activeInHierarchy) return;
            if (plot.IsRipe)
            {
                if (plot.TryHarvestQuick(out int qty, out bool golden))
                {
                    GameFeelAudio.PlayCoinChime();
                    string msg = en
                        ? (golden ? $"✨ Grade {plot.LastHarvestGrade}: +{qty} crops stored!" : $"🌾 Grade {plot.LastHarvestGrade}: +{qty} crops!")
                        : (golden ? $"✨ Kalite {plot.LastHarvestGrade}: +{qty} ürün ambara alındı!" : $"🌾 Kalite {plot.LastHarvestGrade}: +{qty} ürün!");
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
            }
            else if (plot.CurrentCrop == FarmCropType.None)
            {
                FarmCropSpec spec = FarmEconomyManager.SelectedCropSpec;
                if (plot.TryPlantQuick(spec.Type))
                {
                    GameFeelAudio.PlayEggPickup();
                    string msg = en ? $"🌱 Planted {spec.NameEn} (-{spec.SeedCost} ₺)" : $"🌱 {spec.NameTr} ekildi (-{spec.SeedCost} ₺)";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
            }
            else if (!plot.IsWatered)
            {
                if (plot.TryWaterQuick())
                {
                    GameFeelAudio.PlayWaterSplash();
                    string msg = en ? "💧 Plot watered — growing faster!" : "💧 Tarla sulandı — hızla büyüyor!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
            }
            else if (!plot.IsFertilized && FarmEconomyManager.Data != null && FarmEconomyManager.Data.invFertilizer > 0 && plot.TryFertilizeQuick())
            {
                GameFeelAudio.PlayCoinChime();
                string msg = en ? "✨ Fertilizer: fertility +28%, growth +12%." : "✨ Gübre serpildi: verimlilik +%28, büyüme +%12.";
                ShowFooter(msg);
                PlayerModeController.Instance?.RaiseStatusMessage(msg);
            }
            else if (plot.TryTendQuick())
            {
                string msg = en ? "🌿 Weeds cleared & soil aerated (+16% growth)!" : "🌿 Otlar temizlendi & toprak çapalandı (+%16 büyüme)!";
                ShowFooter(msg);
                PlayerModeController.Instance?.RaiseStatusMessage(msg);
            }
            else if (plot.TryCompostQuick())
            {
                ShowFooter(en ? "Compost applied (2 residues)." : "Kompost uygulandı (2 artık).");
            }
            else
            {
                string left = FarmEconomyManager.FormatDuration(plot.RemainingSeconds, en);
                ShowFooter(en ? $"Growing... ready in {left}." : $"Büyüyor... hasada {left} kaldı.");
            }
        }

        private void HandleBulkPlant()
        {
            FarmCropSpec spec = FarmEconomyManager.SelectedCropSpec;
            if (!FarmRealism.CanPlant(spec.Type))
            {
                ShowFooter(IsEn ? $"{spec.NameEn} is out of season." : $"{spec.NameTr} şu an mevsim dışı.");
                return;
            }
            var plots = GetActivePlots();
            FarmPlotInteractable firstTarget = null;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].CurrentCrop == FarmCropType.None) { firstTarget = plots[i]; break; }
            }
            if (firstTarget == null)
            {
                ShowFooter(IsEn ? "No empty plots available." : "Boş tarla kalmadı.");
                return;
            }

            Action doBulk = () =>
            {
                int planted = 0;
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i].CurrentCrop == FarmCropType.None && plots[i].TryPlantQuick(spec.Type))
                    {
                        planted++;
                        GameFeelAudio.SpawnBurst(plots[i].transform.position + Vector3.up * 0.3f, AccentGreen, count: 6, spread: 0.35f);
                    }
                }
                if (planted > 0)
                {
                    GameFeelAudio.PlayEggPickup();
                    string msg = IsEn
                        ? $"🌱 Planted {planted} plots with {spec.NameEn} (-{planted * spec.SeedCost} ₺)!"
                        : $"🌱 {planted} tarlaya {spec.NameTr} ekildi (-{planted * spec.SeedCost} ₺)!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
                RefreshAll();
            };

            if (FarmLiveActionRunner.CanRunLiveAt(firstTarget.transform))
            {
                string nm = IsEn ? spec.NameEn : spec.NameTr;
                FarmLiveActionRunner.EnsureInstance().RunPlotAction(
                    firstTarget, FarmToolKind.Trowel,
                    IsEn ? $"🚜 Planting Field ({nm})" : $"🚜 Tarlalara {nm} Ekiliyor",
                    AccentGreen, 1.75f, reopenPanelAfter: true, onClimax: doBulk);
                return;
            }
            doBulk();
        }

        private void HandleBulkWater()
        {
            var plots = GetActivePlots();
            FarmPlotInteractable firstTarget = null;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].CurrentCrop != FarmCropType.None && !plots[i].IsWatered && !plots[i].IsRipe)
                {
                    firstTarget = plots[i];
                    break;
                }
            }
            if (firstTarget == null)
            {
                ShowFooter(IsEn ? "All planted plots are already watered." : "Ekili tüm tarlalar zaten sulanmış.");
                return;
            }

            Action doBulk = () =>
            {
                int watered = 0;
                Color wCol = new Color(0.32f, 0.82f, 1f);
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i].TryWaterQuick())
                    {
                        watered++;
                        GameFeelAudio.SpawnBurst(plots[i].transform.position + Vector3.up * 0.35f, wCol, count: 7, spread: 0.4f);
                    }
                }
                if (watered > 0)
                {
                    GameFeelAudio.PlayWaterSplash();
                    string msg = IsEn ? $"💧 Watered {watered} plots!" : $"💧 {watered} tarla sulandı!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
                RefreshAll();
            };

            if (FarmLiveActionRunner.CanRunLiveAt(firstTarget.transform))
            {
                FarmLiveActionRunner.EnsureInstance().RunPlotAction(
                    firstTarget, FarmToolKind.WateringCan,
                    IsEn ? "💧 Watering Farm Plots" : "💧 Tarlalar Sulanıyor",
                    new Color(0.28f, 0.78f, 0.98f, 1f), 1.70f, reopenPanelAfter: true, onClimax: doBulk);
                return;
            }
            doBulk();
        }

        private void HandleBulkFertilize()
        {
            var plots = GetActivePlots();
            if (FarmEconomyManager.Data == null || FarmEconomyManager.Data.invFertilizer <= 0)
            {
                ShowFooter(IsEn ? "No organic fertilizer left — buy a pack in Tab 3!" : "Organik gübre kalmadı — 3. sekmeden gübre paketi al!");
                return;
            }
            FarmPlotInteractable firstTarget = null;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].CurrentCrop != FarmCropType.None && !plots[i].IsFertilized && !plots[i].IsRipe)
                {
                    firstTarget = plots[i];
                    break;
                }
            }
            if (firstTarget == null)
            {
                ShowFooter(IsEn ? "No unfertilized growing plots." : "Gübrelenecek büyüyen tarla yok.");
                return;
            }

            Action doBulk = () =>
            {
                int count = 0;
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i].TryFertilizeQuick())
                    {
                        count++;
                        GameFeelAudio.SpawnBurst(plots[i].transform.position + Vector3.up * 0.35f, AccentGold, count: 6, spread: 0.35f);
                    }
                }
                if (count > 0)
                {
                    GameFeelAudio.PlayCoinChime();
                    string msg = IsEn ? $"✨ Fertilized {count} growing plots!" : $"✨ {count} tarla organik gübreyle beslendi!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
                RefreshAll();
            };

            if (FarmLiveActionRunner.CanRunLiveAt(firstTarget.transform))
            {
                FarmLiveActionRunner.EnsureInstance().RunPlotAction(
                    firstTarget, FarmToolKind.SeedSack,
                    IsEn ? "✨ Spreading Organic Fertilizer" : "✨ Organik Gübre Serpiliyor",
                    AccentGold, 1.65f, reopenPanelAfter: true, onClimax: doBulk);
                return;
            }
            doBulk();
        }

        private void HandleBulkHarvest()
        {
            var plots = GetActivePlots();
            FarmPlotInteractable firstTarget = null;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].IsRipe) { firstTarget = plots[i]; break; }
            }
            if (firstTarget == null)
            {
                ShowFooter(IsEn ? "No ripe crops ready to harvest yet." : "Henüz hasada hazır ürün yok.");
                return;
            }

            Action doBulk = () =>
            {
                int plotsHarvested = 0;
                int totalYield = 0;
                int goldenCount = 0;
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i].TryHarvestQuick(out int qty, out bool golden))
                    {
                        plotsHarvested++;
                        totalYield += qty;
                        if (golden) goldenCount++;
                        GameFeelAudio.SpawnBurst(plots[i].transform.position + Vector3.up * 0.4f, AccentGold, count: 9, spread: 0.45f);
                    }
                }
                if (plotsHarvested > 0)
                {
                    GameFeelAudio.PlayCoinChime();
                    string msg = IsEn
                        ? $"🌾 Harvested {plotsHarvested} plots -> +{totalYield} crops{(goldenCount > 0 ? $" ({goldenCount} Grade A!)" : "")}!"
                        : $"🌾 {plotsHarvested} tarla hasat edildi -> +{totalYield} ürün{(goldenCount > 0 ? $" ({goldenCount} A Kalite!)" : "")}!";
                    ShowFooter(msg);
                    PlayerModeController.Instance?.RaiseStatusMessage(msg);
                }
                RefreshAll();
            };

            if (FarmLiveActionRunner.CanRunLiveAt(firstTarget.transform))
            {
                FarmLiveActionRunner.EnsureInstance().RunPlotAction(
                    firstTarget, FarmToolKind.HarvestBasket,
                    IsEn ? "🌾 Harvesting Ripe Crops" : "🌾 Olgun Ürünler Hasat Ediliyor",
                    AccentGold, 1.75f, reopenPanelAfter: true, onClimax: doBulk);
                return;
            }
            doBulk();
        }

        private void HandleSellAll()
        {
            Vector3 fxPos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            int earned = FarmEconomyManager.SellAllProduce(fxPos, IsEn ? "Kuzeyyaka Farm Market" : "Kuzeyyaka Tarım Borsası");
            ShowFooter(earned > 0
                ? (IsEn ? $"💰 Sold entire silo for +{earned} ₺!" : $"💰 Tüm ambar satıldı! +{earned} ₺")
                : (IsEn ? "Nothing to sell yet — harvest crops first!" : "Satılacak ürün yok — önce hasat yap!"));
            RefreshAll();
        }

        // =====================================================================
        // LIVE REFRESH
        // =====================================================================
        private void RefreshAll()
        {
            if (!IsOpen || _shell == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            FarmEconomyManager.GetFarmLevelProgress(out int lv, out int curXp, out int nextXp);
            var plots = GetActivePlots();
            _shell.Title.text = en ? "My Garden" : "Bostanım";
            _shell.Sub.text = en ? $"Level {lv}  ·  {curXp}/{nextXp} XP  ·  {FarmRealism.SeasonName(en)}" : $"Seviye {lv}  ·  {curXp}/{nextXp} XP  ·  {FarmRealism.SeasonName(en)}";
            _shell.SetMoney(d != null ? d.money : 0);
            _shell.SetTabs((int)_activeTab, en ? "Garden" : "Bostan", en ? "Seeds" : "Tohumlar", en ? "Market" : "Pazar", en ? "Supplies" : "Malzemeler");

            // Redraw only when something on the cards changed: a rebuild under the finger would eat the tap.
            string state = State(plots, d, en);
            if (state == _drawn) return;
            _drawn = state;
            _shell.Clear();
            if (_activeTab == FarmTab.Plots) FillPlots(plots, d, en);
            else if (_activeTab == FarmTab.Seeds) FillSeeds(en);
            else if (_activeTab == FarmTab.Market) FillMarket(d, en);
            else FillSupplies(d, en);
        }

        private string State(List<FarmPlotInteractable> plots, SaveData d, bool en)
        {
            var sb = new System.Text.StringBuilder().Append((int)_activeTab).Append(en).Append(d != null ? d.money : 0).Append('|').Append(FarmEconomyManager.SelectedSeedIndex).Append('|').Append(d != null ? d.invFertilizer : 0);
            if (_activeTab == FarmTab.Plots)
                foreach (FarmPlotInteractable p in plots) sb.Append('|').Append((int)p.CurrentCrop).Append(p.IsRipe).Append(p.IsWatered).Append(p.IsFertilized).Append(Mathf.RoundToInt(p.GrowthProgress * 50f));
            else if (_activeTab == FarmTab.Market)
                foreach (FarmItem i in FarmItems.AllSellableItems) sb.Append('|').Append(FarmItems.Count(d, i)).Append(',').Append(FarmEconomyManager.GetEffectiveSellPrice(i));
            else sb.Append(d != null && d.hasAutoSprinkler).Append(OurWorldIapManager.IsOwned(OurWorldIapCatalog.FarmGoldenTractorId));
            return sb.ToString();
        }

        private static OurWorldIconId CropIcon(FarmCropType c) => c switch
        {
            FarmCropType.Pepper => OurWorldIconId.FarmPepper, FarmCropType.Strawberry => OurWorldIconId.FarmStrawberry, FarmCropType.Sunflower => OurWorldIconId.FarmSunflower, FarmCropType.Wheat => OurWorldIconId.CropWheat,
            FarmCropType.Eggplant => OurWorldIconId.CropEggplant, FarmCropType.Corn => OurWorldIconId.CropCorn, FarmCropType.Watermelon => OurWorldIconId.CropWatermelon, FarmCropType.Grape => OurWorldIconId.CropGrape,
            FarmCropType.Olive => OurWorldIconId.CropOlive, _ => OurWorldIconId.FarmTomato
        };

        private static OurWorldIconId ItemIcon(FarmItem i) => i switch
        {
            FarmItem.Pepper => OurWorldIconId.FarmPepper, FarmItem.Strawberry => OurWorldIconId.FarmStrawberry, FarmItem.Sunflower => OurWorldIconId.FarmSunflower, FarmItem.Egg => OurWorldIconId.FarmChicken,
            FarmItem.Milk => OurWorldIconId.FarmDairy, FarmItem.Yogurt => OurWorldIconId.FarmDairy, FarmItem.Butter => OurWorldIconId.FarmDairy, FarmItem.Cheese => OurWorldIconId.FoodCheese, FarmItem.Wool => OurWorldIconId.FarmSheep,
            FarmItem.TomatoPaste => OurWorldIconId.FarmJar, FarmItem.Jam => OurWorldIconId.FarmJar, FarmItem.MenemenSauce => OurWorldIconId.FarmJar, FarmItem.GrapeMolasses => OurWorldIconId.FarmJar,
            FarmItem.Wheat => OurWorldIconId.CropWheat, FarmItem.Eggplant => OurWorldIconId.CropEggplant, FarmItem.RoastedEggplant => OurWorldIconId.CropEggplant, FarmItem.Flour => OurWorldIconId.ShopSeeds, FarmItem.AnimalFeed => OurWorldIconId.ShopSeeds,
            FarmItem.SunflowerOil => OurWorldIconId.FarmOil, FarmItem.OliveOil => OurWorldIconId.FarmOil, FarmItem.WoolSweater => OurWorldIconId.StyleJacket, FarmItem.AnatolianRug => OurWorldIconId.DecorRug,
            FarmItem.Corn => OurWorldIconId.CropCorn, FarmItem.Watermelon => OurWorldIconId.CropWatermelon, FarmItem.Grape => OurWorldIconId.CropGrape, FarmItem.Olive => OurWorldIconId.CropOlive, _ => OurWorldIconId.FarmTomato
        };

        private void FillPlots(List<FarmPlotInteractable> plots, SaveData d, bool en)
        {
            int empty = 0, dry = 0, ripe = 0;
            foreach (FarmPlotInteractable p in plots)
                if (p.CurrentCrop == FarmCropType.None) empty++; else if (p.IsRipe) ripe++; else if (!p.IsWatered) dry++;
            FarmCropSpec seed = FarmEconomyManager.SelectedCropSpec;
            int fert = d != null ? d.invFertilizer : 0;
            _shell.Add(new UiArt.Tile
            {
                Name = "PlantAll", Icon = CropIcon(seed.Type), Accent = OurWorldUiKit.AccentGreen, PictureHeight = 132f, Highlight = empty > 0, Title = en ? seed.NameEn : seed.NameTr, Line = en ? "Chosen seed" : "Seçili tohum", Value = new UiArt.Chip($"{seed.SeedCost} ₺"),
                Button = en ? "Change" : "Değiştir", ButtonColor = OurWorldUiKit.SurfaceActive, OnButton = () => SelectTab(FarmTab.Seeds), Button2 = en ? $"Plant {empty}" : $"Ek ({empty})", Button2Color = OurWorldUiKit.AccentGold, OnButton2 = HandleBulkPlant
            });
            _shell.Add(new UiArt.Tile
            {
                Name = "Water", Icon = OurWorldIconId.FarmSprinkler, Accent = OurWorldUiKit.AccentSky, PictureHeight = 132f, Highlight = dry > 0, Title = en ? "Water" : "Sulama", Line = dry > 0 ? (en ? $"{dry} plots are dry" : $"{dry} tarla kurudu") : (en ? "Soil is moist" : "Toprak nemli"),
                Button = en ? "Water All" : "Hepsini Sula", ButtonOn = dry > 0, ButtonColor = OurWorldUiKit.AccentSky, OnButton = HandleBulkWater
            });
            _shell.Add(new UiArt.Tile
            {
                Name = "Fertilize", Icon = OurWorldIconId.ShopSeeds, Accent = new Color(.78f, .55f, .28f), PictureHeight = 132f, Title = en ? "Fertilizer" : "Gübre", Line = en ? "Grows faster" : "Daha hızlı büyür", Value = new UiArt.Chip("×" + fert),
                Button = en ? "Spread" : "Serp", ButtonOn = fert > 0, OnButton = HandleBulkFertilize
            });
            _shell.Add(new UiArt.Tile
            {
                Name = "Harvest", Icon = OurWorldIconId.FarmBasket, Accent = OurWorldUiKit.AccentGold, PictureHeight = 132f, Highlight = ripe > 0, Title = en ? "Harvest" : "Hasat", Line = ripe > 0 ? (en ? $"{ripe} plots are ready" : $"{ripe} tarla hazır") : (en ? "Nothing ripe yet" : "Henüz olgun yok"),
                Button = en ? "Pick All" : "Hepsini Topla", ButtonOn = ripe > 0, ButtonColor = OurWorldUiKit.AccentGold, OnButton = HandleBulkHarvest
            });
            for (int i = 0; i < plots.Count; i++)
            {
                FarmPlotInteractable p = plots[i];
                bool bare = p.CurrentCrop == FarmCropType.None, thirsty = !bare && !p.IsRipe && !p.IsWatered;
                string left = bare || p.IsRipe ? "" : FarmEconomyManager.FormatDuration(p.RemainingSeconds, en);
                _shell.Add(new UiArt.Tile
                {
                    Name = "Plot_" + i, Icon = bare ? OurWorldIconId.ShopSeeds : CropIcon(p.CurrentCrop), IconTint = bare ? new Color(1f, 1f, 1f, .35f) : (Color?)null, PictureHeight = 132f, Highlight = p.IsRipe,
                    Accent = bare ? new Color(.58f, .42f, .28f) : p.IsRipe ? OurWorldUiKit.AccentGold : thirsty ? OurWorldUiKit.AccentSky : OurWorldUiKit.AccentGreen,
                    Title = bare ? (en ? "Empty Plot" : "Boş Tarla") : FarmEconomyManager.GetCropName(p.CurrentCrop), Progress = bare ? -1f : Mathf.Clamp01(p.GrowthProgress), Status = new UiArt.Chip((i + 1).ToString()),
                    Value = bare ? (UiArt.Chip?)null : p.IsRipe ? new UiArt.Chip(p.HarvestGrade, OurWorldIconId.TrophyStar) : new UiArt.Chip($"%{Mathf.RoundToInt(p.GrowthProgress * 100f)}"),
                    Line = bare ? null : p.IsRipe ? (en ? "Ready" : "Hazır") : thirsty ? (en ? "Needs water" : "Su istiyor") : (en ? $"{left} left" : $"{left} kaldı"),
                    Button = bare ? (en ? "Plant" : "Ek") : p.IsRipe ? (en ? "Harvest" : "Topla") : thirsty ? (en ? "Water" : "Sula") : (en ? "Tend" : "Bakım Yap"),
                    ButtonColor = p.IsRipe ? OurWorldUiKit.AccentGold : thirsty ? OurWorldUiKit.AccentSky : OurWorldUiKit.AccentTeal, OnButton = () => HandlePlotCardClick(p)
                });
            }
        }

        private void FillSeeds(bool en)
        {
            FarmCropSpec[] crops = FarmEconomyManager.Crops;
            for (int i = 0; i < crops.Length; i++)
            {
                int idx = i;
                FarmCropSpec sp = crops[i];
                bool on = i == FarmEconomyManager.SelectedSeedIndex, season = FarmRealism.CanPlant(sp.Type);
                FarmItem item = CropToFarmItem(sp.Type);
                int trend = FarmEconomyManager.GetMarketTrendPercent(item);
                _shell.Add(new UiArt.Tile
                {
                    Name = "Seed_" + i, Icon = CropIcon(sp.Type), Accent = season ? OurWorldUiKit.AccentGreen : new Color(.45f, .55f, .62f), PictureHeight = 132f, Highlight = on, Done = on, Locked = !season, Title = en ? sp.NameEn : sp.NameTr,
                    Line = season ? (en ? $"{FarmRealism.GrowthDays(sp.Type)} days  ·  sells {FarmEconomyManager.GetEffectiveSellPrice(item)} ₺" : $"{FarmRealism.GrowthDays(sp.Type)} gün  ·  satış {FarmEconomyManager.GetEffectiveSellPrice(item)} ₺") : (en ? "Out of season" : "Mevsimi değil"),
                    Status = new UiArt.Chip($"{sp.SeedCost} ₺"), Value = Trend(trend, false, en), Button = on ? (en ? "Chosen" : "Seçili") : (en ? "Choose" : "Seç"), ButtonOn = !on, OnButton = () =>
                    {
                        FarmEconomyManager.SelectedSeedIndex = idx;
                        FarmCropSpec c = FarmEconomyManager.Crops[idx];
                        ShowFooter(IsEn ? $"Chosen seed: {c.NameEn} ({c.SeedCost} ₺)" : $"Seçili tohum: {c.NameTr} ({c.SeedCost} ₺)");
                        SelectTab(FarmTab.Plots);
                    }
                });
            }
        }

        private static UiArt.Chip? Trend(int trend, bool hot, bool en) => hot ? new UiArt.Chip(en ? "Hot" : "Fırsat", OurWorldIconId.TrophyStar, OurWorldUiKit.AccentGold)
            : trend == 0 ? (UiArt.Chip?)null : new UiArt.Chip(trend >= 0 ? $"▲ %{trend}" : $"▼ %{Mathf.Abs(trend)}", null, trend >= 0 ? OurWorldUiKit.AccentGreen : OurWorldUiKit.AccentCoral);

        private void FillMarket(SaveData d, bool en)
        {
            int total = FarmEconomyManager.GetTotalProduceCount(), value = FarmEconomyManager.GetTotalProduceValue();
            _shell.Add(new UiArt.Tile
            {
                Name = "MarketSellAllBtn", Photo = "farm", Icon = OurWorldIconId.FarmBasket, Accent = OurWorldUiKit.AccentGold, PictureHeight = 132f, Highlight = total > 0, Title = en ? "Your Store" : "Ambarın", Line = en ? $"{total} goods" : $"{total} ürün",
                Value = new UiArt.Chip($"{value} ₺", OurWorldIconId.UiCoins), Button = en ? "Sell All" : "Hepsini Sat", ButtonOn = total > 0, ButtonColor = OurWorldUiKit.AccentGold, OnButton = HandleSellAll
            });
            void Craft(FarmItem input, FarmItem output)
            {
                int have = FarmItems.Count(d, input);
                _shell.Add(new UiArt.Tile
                {
                    Name = "QuickCraft_" + output, Icon = ItemIcon(output), Accent = OurWorldUiKit.AccentTeal, PictureHeight = 132f, Title = FarmItems.Name(output, en), Line = en ? $"from 2 {FarmItems.Name(input, true)}" : $"2 {FarmItems.Name(input, false)} ile",
                    Status = new UiArt.Chip($"{Mathf.Min(have, 2)}/2", ItemIcon(input)), Button = en ? "Make" : "Üret", ButtonOn = have >= 2, OnButton = () => CraftNow(input, output)
                });
            }
            Craft(FarmItem.Olive, FarmItem.OliveOil); Craft(FarmItem.Grape, FarmItem.GrapeMolasses); Craft(FarmItem.Tomato, FarmItem.TomatoPaste);

            var ordered = new List<FarmItem>(FarmItems.AllSellableItems);
            ordered.Sort((a, b) =>
            {
                bool ha = FarmItems.Count(d, a) > 0, hb = FarmItems.Count(d, b) > 0;
                if (ha != hb) return ha ? -1 : 1;
                int t = FarmEconomyManager.GetMarketTrendPercent(b).CompareTo(FarmEconomyManager.GetMarketTrendPercent(a));
                return t != 0 ? t : ((int)a).CompareTo((int)b);
            });
            FarmItem hot = FarmEconomyManager.GetHotDemandItem();
            Vector3 At() => PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            foreach (FarmItem it in ordered)
            {
                FarmItem item = it;
                int have = FarmItems.Count(d, item), unit = Mathf.RoundToInt(FarmEconomyManager.GetEffectiveSellPrice(item) * FarmEconomyManager.GetFarmPriceMultiplier());
                _shell.Add(new UiArt.Tile
                {
                    Name = "Item_" + item, Icon = ItemIcon(item), Accent = item == hot ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentGreen, PictureHeight = 132f, Highlight = have > 0, Title = FarmItems.Name(item, en), TitleSize = 21, Line = en ? $"{unit} ₺ each" : $"tanesi {unit} ₺",
                    Status = have > 0 ? new UiArt.Chip("×" + have) : (UiArt.Chip?)null, Value = Trend(FarmEconomyManager.GetMarketTrendPercent(item), item == hot, en), Button = have > 0 ? (en ? "Sell 1" : "1 Sat") : (en ? "None" : "Sende yok"), ButtonOn = have > 0,
                    OnButton = () => { FarmEconomyManager.SellSingleItem(item, 1, At()); RefreshAll(); }, Button2 = have > 0 ? $"+{have * unit} ₺" : null, OnButton2 = () => { int all = FarmItems.Count(FarmEconomyManager.Data, item); if (all > 0) FarmEconomyManager.SellSingleItem(item, all, At()); RefreshAll(); }
                });
            }
        }

        private void CraftNow(FarmItem input, FarmItem output)
        {
            SaveData sd = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (sd == null || FarmItems.Count(sd, input) < 2)
            {
                ShowFooter(IsEn ? $"{FarmItems.Name(output, true)} needs 2 {FarmItems.Name(input, true)}" : $"{FarmItems.Name(output, false)} için 2 {FarmItems.Name(input, false)} gerekiyor");
                return;
            }
            FarmItems.Add(sd, input, -2);
            FarmItems.Add(sd, output, 1);
            sd.farmXp += 18;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            ShowFooter(IsEn ? $"1 {FarmItems.Name(output, true)} made, +18 XP" : $"1 {FarmItems.Name(output, false)} üretildi, +18 XP");
            RefreshAll();
        }

        private void FillSupplies(SaveData d, bool en)
        {
            bool sprinkler = d != null && d.hasAutoSprinkler, gold = OurWorldIapManager.IsOwned(OurWorldIapCatalog.FarmGoldenTractorId);
            var iap = OurWorldIapManager.Instance;
            _shell.Add(new UiArt.Tile
            {
                Name = "AydosFarmBtn", Photo = "tractor", Icon = OurWorldIconId.UiTractor, Accent = OurWorldUiKit.AccentGold, PictureHeight = 132f, Title = en ? "Aydos Farm" : "Aydos Çiftliği", Line = en ? "Fields, animals, machines" : "Tarla, hayvan, makine", Button = en ? "Show on Map" : "Haritada Göster",
                OnButton = () =>
                {
                    Close();
                    PhonePanelController.Instance?.SetCustomWaypoint(OurWorld.Agro.AgroYard.Office);
                    PlayerModeController.Instance?.RaiseStatusMessage(IsEn ? "Aydos Farm is marked on your map" : "Aydos Çiftliği haritada işaretlendi");
                }
            });
            _shell.Add(new UiArt.Tile
            {
                Name = "BuySprinkler", Icon = OurWorldIconId.FarmSprinkler, Accent = OurWorldUiKit.AccentSky, PictureHeight = 132f, Title = en ? "Sprinklers" : "Fıskiye", Line = en ? "Waters by itself, 12 ₺ a day" : "Kendi sular, günde 12 ₺", Done = sprinkler,
                Button = sprinkler ? (en ? "Owned" : "Sahipsin") : $"{FarmEconomyManager.AutoSprinklerCost} ₺", ButtonOn = !sprinkler, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => { FarmEconomyManager.TryBuyAutoSprinkler(out string fb); ShowFooter(fb); RefreshAll(); }
            });
            _shell.Add(new UiArt.Tile
            {
                Name = "BuyFert", Icon = OurWorldIconId.ShopSeeds, Accent = OurWorldUiKit.AccentGreen, PictureHeight = 132f, Title = en ? "Fertilizer" : "Gübre", Line = en ? $"{FarmEconomyManager.FertilizerPackAmount} bags" : $"{FarmEconomyManager.FertilizerPackAmount} torba", Value = new UiArt.Chip("×" + (d != null ? d.invFertilizer : 0)),
                Button = $"{FarmEconomyManager.FertilizerPackCost} ₺", ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => { FarmEconomyManager.TryBuyFertilizerPack(out string fb); ShowFooter(fb); RefreshAll(); }
            });
            if (OurWorldIapManager.IsVisibleInMenus(OurWorldIapCatalog.FarmGoldenTractorId)) _shell.Add(new UiArt.Tile
            {
                Name = "IapFarmGold", Icon = OurWorldIconId.UiCrown, Accent = OurWorldUiKit.AccentGold, PictureHeight = 132f, Title = en ? "Golden Tractors" : "Altın Traktörler", Line = en ? "Looks only" : "Yalnız görünüm", Done = gold,
                Button = gold ? (en ? "Owned" : "Sahipsin") : iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.FarmGoldenTractorId) : "₺14,99", ButtonOn = !gold, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.FarmGoldenTractorId)
            });
            if (OurWorldIapManager.IsVisibleInMenus(OurWorldIapCatalog.FarmSeedBundleId)) _shell.Add(new UiArt.Tile
            {
                Name = "IapFarmBundle", Icon = OurWorldIconId.UiGift, Accent = OurWorldUiKit.AccentCoral, PictureHeight = 132f, Title = en ? "Starter Pack" : "Çiftlik Paketi", Line = en ? "6 fertilizer, 6 feed, 500 ₺" : "6 gübre, 6 yem, 500 ₺",
                Button = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.FarmSeedBundleId) : "₺9,99", ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.FarmSeedBundleId)
            });
        }

        private static FarmItem CropToFarmItem(FarmCropType type)
        {
            switch (type)
            {
                case FarmCropType.Pepper: return FarmItem.Pepper;
                case FarmCropType.Strawberry: return FarmItem.Strawberry;
                case FarmCropType.Sunflower: return FarmItem.Sunflower;
                case FarmCropType.Wheat: return FarmItem.Wheat;
                case FarmCropType.Eggplant: return FarmItem.Eggplant;
                case FarmCropType.Corn: return FarmItem.Corn;
                case FarmCropType.Watermelon: return FarmItem.Watermelon;
                case FarmCropType.Grape: return FarmItem.Grape;
                case FarmCropType.Olive: return FarmItem.Olive;
                default: return FarmItem.Tomato;
            }
        }

        private void ShowFooter(string msg) => _shell?.Say(msg);
    }
}
