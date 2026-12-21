using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace OurWorld.World
{
    /// <summary>
    /// Interactive raised soil garden/farm plot supporting 4 crop varieties (Tomato, Pepper, Strawberry, Sunflower):
    /// - Plant selected seed -> Water (or auto-water in Istanbul summer rain / with Auto-Sprinkler) -> Harvest!
    /// - Visually grows through 4 3D procedural plant & fruit stages with gentle wind sway & ripe glow.
    /// - Persisted automatically in SaveData.farmPlots.
    /// </summary>
    public sealed class FarmPlotInteractable : MonoBehaviour
    {
        public static readonly List<FarmPlotInteractable> AllPlots = new List<FarmPlotInteractable>(24);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AllPlots.Clear();
            _stemMat = null;
            _leafMat = null;
            _tomatoMat = null;
            _pepperMat = null;
            _strawberryMat = null;
            _sunflowerPetalMat = null;
            _sunflowerCoreMat = null;
            _haloMat = null;
        }

        private string _plotId;
        private InteractableTrigger _trigger;
        private MeshRenderer _soilRenderer;
        private Material _drySoilMat;
        private Material _wetSoilMat;
        private Transform _plantRoot;
        private GameObject _ripeHalo;

        private FarmCropType _crop = FarmCropType.None;
        private float _growthProgress; // 0..1
        private bool _isWatered;
        private bool _isFertilized;
        private int _builtVisualStage = -1;
        private FarmCropType _builtVisualCrop = FarmCropType.None;
        private float _saveSyncTimer;
        private float _promptRefreshTimer;
        private float _swayPhase;
        private long _lastTickUtc;   // wall clock of the last growth step: crops keep growing while the game is closed
        private int _tendCount;
        private FarmSoilState _soil;
        public float SoilMoisture => _soil?.moisture ?? 0f;
        public float SoilFertility => _soil?.fertility ?? 0f;
        public float Pests => _soil?.pests ?? 0f;
        public float Weeds => _soil?.weeds ?? 0f;
        public string HarvestGrade => Quality >= .80f ? "A" : Quality >= .48f ? "B" : "C";
        private float Quality => _soil == null ? .6f : Mathf.Clamp01(1f - _soil.stress - .35f * _soil.pests - .2f * _soil.weeds - .3f * (1f - _soil.fertility));
        public string LastHarvestGrade { get; private set; } = "B";

        /// <summary>Hand-tending can speed a crop up up to 3 times per cycle while clearing weeds &amp; pests.</summary>
        public const int MaxTendsPerCrop = 3;
        private const float TendBoost = 0.16f;
        private const double MaxCatchUpSeconds = 7 * 24 * 3600.0;

        private static Material _stemMat;
        private static Material _leafMat;
        private static Material _tomatoMat;
        private static Material _pepperMat;
        private static Material _strawberryMat;
        private static Material _sunflowerPetalMat;
        private static Material _sunflowerCoreMat;
        private static Material _wheatMat;
        private static Material _eggplantMat;
        private static Material _haloMat;

        public string PlotId => _plotId;
        public FarmCropType CurrentCrop => _crop;
        public bool IsWatered => _isWatered;
        public bool IsFertilized => _isFertilized;
        public bool IsRipe => _crop != FarmCropType.None && _growthProgress >= 0.999f;
        public float GrowthProgress => _growthProgress;
        public double RemainingSeconds => SecondsUntilRipe;

        /// <summary>FarmVille-style instant plot planting from the Farm Management Grid UI.</summary>
        public bool TryPlantQuick(FarmCropType cropType)
        {
            if (_crop != FarmCropType.None || !gameObject.activeInHierarchy || _soil == null || !FarmRealism.CanPlant(cropType)) return false;
            FarmCropSpec spec = FarmEconomyManager.GetCropSpec(cropType);
            if (SaveManager.Instance == null || !SaveManager.Instance.TrySpend(spec.SeedCost)) return false;

            FarmEconomyManager.RecordSeedSpent(spec.SeedCost);
            _crop = spec.Type;
            _growthProgress = 0f;
            _soil.fertility = Mathf.Clamp(_soil.fertility + (_soil.previousCrop == (int)cropType ? -.18f : .07f), .12f, 1f);
            _soil.previousCrop = (int)cropType;
            _soil.stress = 0f;
            _soil.lastHour = FarmRealism.Hour;
            _tendCount = 0;
            _isFertilized = false;
            _lastTickUtc = DateTime.UtcNow.Ticks;
            _isWatered = _soil.moisture >= .35f;
            SaveToEntry(persistDisk: true);
            RefreshSoilAndVisuals(force: true);
            RefreshPrompt();
            return true;
        }

        /// <summary>FarmVille-style instant plot watering from the Farm Management Grid UI.</summary>
        public bool TryWaterQuick()
        {
            if (_crop == FarmCropType.None || SoilMoisture >= .95f || IsRipe || !gameObject.activeInHierarchy) return false;
            _soil.moisture = 1f;
            _isWatered = true;
            _lastTickUtc = DateTime.UtcNow.Ticks;
            SaveToEntry(persistDisk: true);
            RefreshSoilAndVisuals(force: false);
            RefreshPrompt();
            return true;
        }

        /// <summary>FarmVille-style instant fertilizing from the Farm Management Grid UI.</summary>
        public bool TryFertilizeQuick()
        {
            if (_crop == FarmCropType.None || _isFertilized || IsRipe || !gameObject.activeInHierarchy) return false;
            SaveData d = FarmEconomyManager.Data;
            if (d == null || d.invFertilizer <= 0) return false;
            d.invFertilizer--;
            _isFertilized = true;
            _soil.fertility = Mathf.Clamp01(_soil.fertility + .28f);
            _soil.stress += .025f;
            _lastTickUtc = DateTime.UtcNow.Ticks;
            SaveToEntry(persistDisk: true);
            RefreshSoilAndVisuals(force: false);
            RefreshPrompt();
            return true;
        }

        /// <summary>FarmVille-style instant harvest from the Farm Management Grid UI.</summary>
        public bool TryHarvestQuick(out int yielded, out bool golden)
        {
            yielded = 0;
            golden = false;
            if (_soil == null || !IsRipe || !gameObject.activeInHierarchy) return false;

            FarmCropType harvestedCrop = _crop;
            LastHarvestGrade = HarvestGrade;
            golden = LastHarvestGrade == "A";
            yielded = LastHarvestGrade == "C" ? 3 : 5;
            FarmEconomyManager.RecordGrade(harvestedCrop, LastHarvestGrade, yielded);
            _soil.fertility = Mathf.Max(.12f, _soil.fertility - .10f);
            FarmEconomyManager.Data.farmCompost++;
            _crop = FarmCropType.None;
            _growthProgress = 0f;
            _isWatered = false;
            _isFertilized = false;
            _tendCount = 0;
            _lastTickUtc = DateTime.UtcNow.Ticks;

            SaveToEntry(persistDisk: false);
            FarmEconomyManager.AddCropHarvest(harvestedCrop, yielded);
            RefreshSoilAndVisuals(force: true);
            RefreshPrompt();
            return true;
        }

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        public void Initialize(string plotId, InteractableTrigger trigger, MeshRenderer soilRenderer, Material drySoil, Material wetSoil)
        {
            _plotId = plotId;
            _trigger = trigger;
            _soilRenderer = soilRenderer;
            _drySoilMat = drySoil;
            _wetSoilMat = wetSoil;
            _swayPhase = Random.Range(0f, Mathf.PI * 2f);

            EnsureSharedPlantMaterials();

            GameObject pRoot = new GameObject("PlantVisualRoot");
            pRoot.transform.SetParent(transform, false);
            pRoot.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            _plantRoot = pRoot.transform;

            // Subtle warm glowing ring/orb above ripe crop so harvest-ready beds stand out immediately!
            _ripeHalo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _ripeHalo.name = "RipeHarvestGlow";
            _ripeHalo.transform.SetParent(transform, false);
            _ripeHalo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            _ripeHalo.transform.localScale = new Vector3(0.24f, 0.24f, 0.24f);
            Destroy(_ripeHalo.GetComponent<Collider>());
            MeshRenderer hr = _ripeHalo.GetComponent<MeshRenderer>();
            hr.sharedMaterial = _haloMat;
            hr.shadowCastingMode = ShadowCastingMode.Off;
            _ripeHalo.SetActive(false);

            LoadFromSave();
            RefreshSoilAndVisuals(force: true);
            RefreshPrompt();
        }

        private void OnEnable()
        {
            if (!AllPlots.Contains(this)) AllPlots.Add(this);
            FarmEconomyManager.OnFarmDataChanged += RefreshPrompt;
            FarmEconomyManager.OnAutoSprinklerUnlocked += HandleSprinklerUnlocked;
        }

        private void OnDisable()
        {
            AllPlots.Remove(this);
            FarmEconomyManager.OnFarmDataChanged -= RefreshPrompt;
            FarmEconomyManager.OnAutoSprinklerUnlocked -= HandleSprinklerUnlocked;
        }

        private void HandleSprinklerUnlocked()
        {
            if (_soil != null && _crop != FarmCropType.None && !_isWatered && FarmRealism.IrrigationActive())
            {
                _soil.moisture = 1f;
                _isWatered = true;
                SaveToEntry(persistDisk: false);
                RefreshSoilAndVisuals(force: false);
                RefreshPrompt();
            }
        }

        private void LoadFromSave()
        {
            FarmPlotSaveEntry entry = FarmEconomyManager.GetOrCreatePlotEntry(_plotId);
            _crop = (FarmCropType)Mathf.Clamp(entry.cropType, 0, 10);
            _growthProgress = Mathf.Clamp01(entry.growthProgress);
            _isWatered = entry.isWatered;
            _isFertilized = entry.isFertilized;
            _tendCount = Mathf.Max(0, entry.tendCount);

            SaveData data = FarmEconomyManager.Data;
            if (data == null) return;
            data.farmSoils ??= new List<FarmSoilState>();
            _soil = data.farmSoils.Find(x => x.id == _plotId);
            if (_soil == null)
            {
                _soil = new FarmSoilState { id = _plotId, moisture = _isWatered ? 1f : .5f, lastHour = FarmRealism.Hour };
                data.farmSoils.Add(_soil);
            }
        }

        public bool TryTendQuick()
        {
            if (_soil == null || IsRipe || _crop == FarmCropType.None) return false;
            bool hadWeedsOrPests = _soil.weeds >= .05f || _soil.pests >= .05f;
            if (!hadWeedsOrPests && _tendCount >= MaxTendsPerCrop) return false;

            _soil.weeds = Mathf.Max(0f, _soil.weeds - .65f);
            _soil.pests = Mathf.Max(0f, _soil.pests - .45f);
            if (_tendCount < MaxTendsPerCrop)
            {
                _tendCount++;
                _growthProgress = Mathf.Clamp01(_growthProgress + TendBoost);
                RefreshSoilAndVisuals(force: false);
                RefreshPrompt();
            }
            SaveToEntry(true);
            return true;
        }

        public bool TryCompostQuick()
        {
            SaveData data = FarmEconomyManager.Data;
            if (_soil == null || data == null || data.farmCompost < 2 || _soil.fertility >= .85f) return false;
            data.farmCompost -= 2;
            _soil.fertility = Mathf.Min(1, _soil.fertility + .16f);
            SaveToEntry(true);
            return true;
        }

        public void TickFarm()
        {
            if (_soil == null) return;
            float now = FarmRealism.Hour;
            float elapsed = now - _soil.lastHour;
            if (elapsed <= 0) return;
            _soil.lastHour = now;
            bool rain = NeighborhoodWeatherSystem.Instance != null &&
                NeighborhoodWeatherSystem.Instance.CurrentWeather == NeighborhoodWeatherState.SummerShower;
            bool irrigation = _crop != FarmCropType.None && FarmRealism.IrrigationActive();
            float heat = FarmRealism.Season == 1 ? 1.6f : FarmRealism.Season == 3 ? .65f : 1f;
            // Hour-sized steps keep water stress and growth consistent during time skips.
            elapsed = Mathf.Min(elapsed, 24f * 120f);
            while (elapsed > 0f)
            {
                float hours = Mathf.Min(1f, elapsed);
                elapsed -= hours;
                _soil.moisture = irrigation || rain ? 1f : Mathf.Max(0f, _soil.moisture - hours * .025f * heat);
                if (_crop == FarmCropType.None) continue;
                if (IsRipe) continue;
                float dry = 1f - Mathf.Clamp01(_soil.moisture / .4f);
                _soil.weeds = Mathf.Clamp01(_soil.weeds + hours * .003f);
                _soil.pests = Mathf.Clamp01(_soil.pests + hours * (.001f + dry * .004f));
                _soil.stress = Mathf.Clamp01(_soil.stress + hours * dry * .002f);
                float speed = Mathf.Lerp(.22f, 1f, 1f - dry) * Mathf.Lerp(.55f, 1f, _soil.fertility)
                    * (1f - .35f * _soil.pests - .25f * _soil.weeds) * (_isFertilized ? 1.12f : 1f);
                _growthProgress = Mathf.Clamp01(_growthProgress + hours * speed / (24f * FarmRealism.GrowthDays(_crop)));
            }
            bool wasWatered = _isWatered;
            _isWatered = _soil.moisture >= .35f;
            SaveToEntry(false);
            if (wasWatered != _isWatered || ComputeVisualStage() != _builtVisualStage) RefreshSoilAndVisuals(false);
            if (_crop != FarmCropType.None) RefreshPrompt();
        }

        public double SecondsUntilRipe => _crop == FarmCropType.None || IsRipe ? 0 :
            (1f - _growthProgress) * 24f * FarmRealism.GrowthDays(_crop) * FarmRealism.SecondsPerHour;

        private void SaveToEntry(bool persistDisk)
        {
            FarmPlotSaveEntry entry = FarmEconomyManager.GetOrCreatePlotEntry(_plotId);
            entry.cropType = (int)_crop;
            entry.growthProgress = _growthProgress;
            entry.isWatered = _isWatered;
            entry.isFertilized = _isFertilized;
            entry.tendCount = _tendCount;
            entry.lastTickUtc = _lastTickUtc > 0 ? _lastTickUtc : DateTime.UtcNow.Ticks;
            if (persistDisk && SaveManager.Instance != null)
            {
                SaveManager.Instance.Save();
            }
        }

        private void Update()
        {
            _saveSyncTimer += Time.unscaledDeltaTime;
            if (_saveSyncTimer < 1f) return;
            _saveSyncTimer = 0f;
            TickFarm();
        }

        public void Interact(PlayerModeController mode)
        {
            if (mode == null || PlayerActionAnimator.IsBusyOn(mode)) return;
            var runner = FarmLiveActionRunner.EnsureInstance();
            if (runner.IsRunning) return;

            bool en = IsEn;
            FarmCropSpec spec = FarmEconomyManager.SelectedCropSpec;
            FarmToolKind tool;
            string label;
            Color fxCol;

            if (IsRipe)
            {
                string nm = FarmEconomyManager.GetCropName(_crop);
                tool = FarmToolKind.HarvestBasket;
                label = en ? $"🌾 Harvesting {nm}" : $"🌾 {nm} Hasat Ediliyor";
                fxCol = new Color(0.98f, 0.78f, 0.24f, 1f);
            }
            else if (_crop == FarmCropType.None)
            {
                string nm = en ? spec.NameEn : spec.NameTr;
                tool = FarmToolKind.Trowel;
                label = en ? $"🌱 Planting {nm}" : $"🌱 {nm} Ekiliyor";
                fxCol = new Color(0.24f, 0.84f, 0.48f, 1f);
            }
            else if (!IsWatered)
            {
                string nm = FarmEconomyManager.GetCropName(_crop);
                tool = FarmToolKind.WateringCan;
                label = en ? $"💧 Watering {nm}" : $"💧 {nm} Sulanıyor";
                fxCol = new Color(0.30f, 0.78f, 0.98f, 1f);
            }
            else if (!IsFertilized && FarmEconomyManager.Data != null && FarmEconomyManager.Data.invFertilizer > 0)
            {
                string nm = FarmEconomyManager.GetCropName(_crop);
                tool = FarmToolKind.SeedSack;
                label = en ? $"✨ Fertilizing {nm}" : $"✨ {nm} Gübreleniyor";
                fxCol = new Color(0.96f, 0.74f, 0.24f, 1f);
            }
            else
            {
                string nm = FarmEconomyManager.GetCropName(_crop);
                tool = FarmToolKind.Trowel;
                label = en ? $"🌿 Tending {nm}" : $"🌿 {nm} Çapalanıyor";
                fxCol = new Color(0.38f, 0.86f, 0.52f, 1f);
            }

            runner.RunPlotAction(this, tool, label, fxCol, 1.65f, reopenPanelAfter: false, onClimax: () =>
            {
                string message;
                if (IsRipe && TryHarvestQuick(out int qty, out _))
                {
                    GameFeelAudio.PlayCoinChime();
                    message = en ? $"🌾 Harvested +{qty} (Grade {LastHarvestGrade})!" : $"🌾 +{qty} ürün hasat edildi (Kalite {LastHarvestGrade})!";
                }
                else if (_crop == FarmCropType.None)
                {
                    if (TryPlantQuick(spec.Type))
                    {
                        GameFeelAudio.PlayEggPickup();
                        message = en ? $"🌱 Planted {spec.NameEn} (-{spec.SeedCost} ₺)" : $"🌱 {spec.NameTr} ekildi (-{spec.SeedCost} ₺)";
                    }
                    else
                    {
                        message = en ? "Check planting season and seed cost." : "Ekim mevsimini ve tohum ücretini kontrol et.";
                    }
                }
                else if (!IsWatered && TryWaterQuick())
                {
                    GameFeelAudio.PlayWaterSplash();
                    message = en ? "💧 Soil watered deeply!" : "💧 Toprak bol suyla sulandı!";
                }
                else if (!IsFertilized && TryFertilizeQuick())
                {
                    GameFeelAudio.PlayCoinChime();
                    message = en ? "✨ Organic fertilizer applied (+28% soil fertility)!" : "✨ Organik gübre serpildi (+%28 verimlilik)!";
                }
                else if (TryTendQuick())
                {
                    message = en ? "🌿 Weeds cleared & soil aerated (+16% growth)!" : "🌿 Otlar temizlendi & toprak havalandırıldı (+%16 büyüme)!";
                }
                else if (TryCompostQuick())
                {
                    message = en ? "🌿 Natural compost mixed into soil!" : "🌿 Doğal kompost toprağa karıştırıldı!";
                }
                else
                {
                    string left = FarmEconomyManager.FormatDuration(SecondsUntilRipe, en);
                    message = en ? $"🌱 Growing nicely · {left} left" : $"🌱 Sağlıklı büyüyor · {left} kaldı";
                }
                mode.RaiseStatusMessage(message);
            });
        }

        private int ComputeVisualStage()
        {
            if (_crop == FarmCropType.None) return 0;
            if (_growthProgress >= 0.999f) return 3;
            if (_growthProgress >= 0.42f) return 2;
            return 1;
        }

        private void RefreshSoilAndVisuals(bool force)
        {
            if (_soilRenderer != null)
            {
                _soilRenderer.sharedMaterial = _isWatered ? _wetSoilMat : _drySoilMat;
            }

            int stage = ComputeVisualStage();
            if (_ripeHalo != null)
            {
                _ripeHalo.SetActive(stage == 3);
            }

            if (!force && stage == _builtVisualStage && _crop == _builtVisualCrop) return;
            _builtVisualStage = stage;
            _builtVisualCrop = _crop;

            if (_plantRoot == null) return;
            for (int i = _plantRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_plantRoot.GetChild(i).gameObject);
            }

            if (stage == 0) return;

            // Build 4 clusters across the raised bed (2x2 grid)
            Vector3[] offsets =
            {
                new Vector3(-0.55f, 0f, -0.35f),
                new Vector3( 0.55f, 0f, -0.35f),
                new Vector3(-0.55f, 0f,  0.35f),
                new Vector3( 0.55f, 0f,  0.35f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                BuildPlantCluster(offsets[i], stage, i);
            }
        }

        private void BuildPlantCluster(Vector3 localPos, int stage, int idx)
        {
            GameObject cluster = new GameObject($"Plant_{idx}");
            cluster.transform.SetParent(_plantRoot, false);
            cluster.transform.localPosition = localPos;
            cluster.transform.localRotation = Quaternion.Euler(0f, idx * 47f, 0f);

            if (stage == 1)
            {
                // Fresh sprouting green seedlings
                AddPart(cluster.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.08f, 0.05f), Quaternion.identity, _stemMat);
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(-0.07f, 0.16f, 0f), new Vector3(0.14f, 0.05f, 0.09f), Quaternion.Euler(0f, 0f, 22f), _leafMat);
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.07f, 0.16f, 0f), new Vector3(0.14f, 0.05f, 0.09f), Quaternion.Euler(0f, 0f, -22f), _leafMat);
                return;
            }

            // Wheat: lush golden stalks swaying in the breeze!
            if (_crop == FarmCropType.Wheat)
            {
                float h = stage == 2 ? 0.34f : 0.62f;
                Material stalkMat = stage == 2 ? _leafMat : _wheatMat;
                for (int s = 0; s < 5; s++)
                {
                    float ang = s * 1.25f;
                    float rad = 0.10f;
                    AddPart(cluster.transform, PrimitiveType.Cylinder,
                        new Vector3(Mathf.Cos(ang) * rad, h * 0.5f, Mathf.Sin(ang) * rad),
                        new Vector3(0.035f, h * 0.5f, 0.035f),
                        Quaternion.Euler(Mathf.Sin(ang) * 8f, 0f, Mathf.Cos(ang) * 8f),
                        stalkMat);
                    if (stage == 3)
                    {
                        AddPart(cluster.transform, PrimitiveType.Capsule,
                            new Vector3(Mathf.Cos(ang) * (rad + 0.03f), h + 0.04f, Mathf.Sin(ang) * (rad + 0.03f)),
                            new Vector3(0.06f, 0.11f, 0.06f),
                            Quaternion.Euler(14f, s * 72f, 0f),
                            _wheatMat);
                    }
                }
                return;
            }

            // Corn: tall green stalks with golden cobs!
            if (_crop == FarmCropType.Corn)
            {
                float h = stage == 2 ? 0.48f : 0.82f;
                for (int s = 0; s < 3; s++)
                {
                    float ang = s * 2.1f;
                    Vector3 baseOff = new Vector3(Mathf.Cos(ang) * 0.11f, h * 0.5f, Mathf.Sin(ang) * 0.11f);
                    AddPart(cluster.transform, PrimitiveType.Cylinder, baseOff, new Vector3(0.055f, h * 0.5f, 0.055f), Quaternion.identity, _stemMat);
                    AddPart(cluster.transform, PrimitiveType.Sphere, baseOff + new Vector3(0.10f, 0.06f, 0f), new Vector3(0.22f, 0.05f, 0.09f), Quaternion.Euler(0f, s * 110f, -20f), _leafMat);
                    if (stage == 3)
                    {
                        AddPart(cluster.transform, PrimitiveType.Capsule, baseOff + new Vector3(0.06f, 0.10f, 0.04f), new Vector3(0.09f, 0.15f, 0.09f), Quaternion.Euler(18f, s * 120f, 0f), _sunflowerPetalMat);
                    }
                }
                return;
            }

            // Watermelon: sprawling green vines with plump dark-green melons!
            if (_crop == FarmCropType.Watermelon)
            {
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0f, 0.08f, 0f), new Vector3(0.56f, 0.12f, 0.52f), Quaternion.identity, _leafMat);
                if (stage == 3)
                {
                    AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(-0.12f, 0.16f, 0.08f), new Vector3(0.28f, 0.24f, 0.34f), Quaternion.Euler(0f, 25f, 0f), _pepperMat);
                    AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.16f, 0.14f, -0.10f), new Vector3(0.24f, 0.21f, 0.28f), Quaternion.Euler(0f, -35f, 0f), _stemMat);
                }
                return;
            }

            // Grapes: vineyard post with hanging purple clusters!
            if (_crop == FarmCropType.Grape)
            {
                float h = stage == 2 ? 0.44f : 0.72f;
                AddPart(cluster.transform, PrimitiveType.Cylinder, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.05f, h * 0.5f, 0.05f), Quaternion.identity, _sunflowerCoreMat);
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0f, h * 0.78f, 0f), new Vector3(0.42f, 0.26f, 0.36f), Quaternion.identity, _leafMat);
                if (stage == 3)
                {
                    AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(-0.14f, h * 0.55f, 0.12f), new Vector3(0.12f, 0.18f, 0.12f), Quaternion.identity, _eggplantMat);
                    AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.14f, h * 0.52f, -0.08f), new Vector3(0.12f, 0.18f, 0.12f), Quaternion.identity, _eggplantMat);
                }
                return;
            }

            // Olives: Kuzeyyaka coastal olive sapling with dense silvery-green canopy & olives!
            if (_crop == FarmCropType.Olive)
            {
                float h = stage == 2 ? 0.46f : 0.78f;
                AddPart(cluster.transform, PrimitiveType.Cylinder, new Vector3(0f, h * 0.45f, 0f), new Vector3(0.08f, h * 0.45f, 0.08f), Quaternion.identity, _sunflowerCoreMat);
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0f, h * 0.85f, 0f), new Vector3(0.50f, 0.36f, 0.50f), Quaternion.identity, _leafMat);
                if (stage == 3)
                {
                    AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(-0.18f, h * 0.74f, 0.14f), new Vector3(0.11f, 0.11f, 0.11f), Quaternion.identity, _wheatMat);
                    AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.16f, h * 0.78f, -0.12f), new Vector3(0.11f, 0.11f, 0.11f), Quaternion.identity, _wheatMat);
                    AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.02f, h * 0.96f, 0.12f), new Vector3(0.10f, 0.10f, 0.10f), Quaternion.identity, _pepperMat);
                }
                return;
            }

            bool isSunflower = _crop == FarmCropType.Sunflower;
            float bushScale = stage == 2 ? 0.68f : 1.02f;

            // Use our sculpted Blender MCP 3D Crop Models (OW_Crop_Sunflower & OW_Crop_Tomato)!
            string cropModel = isSunflower ? "OW_Crop_Sunflower" : "OW_Crop_Tomato";
            GameObject cropFbx = OurWorldModelLibrary.InstantiateModel(cropModel, cluster.transform, Vector3.zero, Quaternion.identity, Vector3.one * bushScale);
            if (cropFbx != null)
            {
                if (!isSunflower)
                {
                    if (stage == 2)
                    {
                        // Unripe green buds before harvest stage
                        OurWorldModelLibrary.TintMaterialByKeyword(cropFbx, "TomatoRed", new Color(0.24f, 0.62f, 0.20f));
                    }
                    else if (_crop == FarmCropType.Pepper)
                    {
                        OurWorldModelLibrary.TintMaterialByKeyword(cropFbx, "TomatoRed", new Color(0.26f, 0.84f, 0.22f));
                    }
                    else if (_crop == FarmCropType.Strawberry)
                    {
                        OurWorldModelLibrary.TintMaterialByKeyword(cropFbx, "TomatoRed", new Color(0.96f, 0.16f, 0.36f));
                    }
                    else if (_crop == FarmCropType.Eggplant)
                    {
                        OurWorldModelLibrary.TintMaterialByKeyword(cropFbx, "TomatoRed", new Color(0.38f, 0.12f, 0.50f));
                    }
                }
                return;
            }

            if (isSunflower)
            {
                float stemH = stage == 2 ? 0.34f : 0.62f;
                AddPart(cluster.transform, PrimitiveType.Cylinder, new Vector3(0f, stemH * 0.5f, 0f), new Vector3(0.06f, stemH * 0.5f, 0.06f), Quaternion.identity, _stemMat);
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(-0.14f, stemH * 0.45f, 0f), new Vector3(0.24f, 0.06f, 0.14f), Quaternion.Euler(0f, 0f, 18f), _leafMat);
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.14f, stemH * 0.60f, 0f), new Vector3(0.24f, 0.06f, 0.14f), Quaternion.Euler(0f, 0f, -18f), _leafMat);
                if (stage == 3)
                {
                    // Iconic bright golden sunflower head!
                    AddPart(cluster.transform, PrimitiveType.Cylinder, new Vector3(0f, stemH + 0.08f, 0.04f), new Vector3(0.34f, 0.03f, 0.34f), Quaternion.Euler(74f, 0f, 0f), _sunflowerPetalMat);
                    AddPart(cluster.transform, PrimitiveType.Cylinder, new Vector3(0f, stemH + 0.08f, 0.06f), new Vector3(0.18f, 0.04f, 0.18f), Quaternion.Euler(74f, 0f, 0f), _sunflowerCoreMat);
                }
                return;
            }

            // Lush green garden bush (Tomato / Pepper / Strawberry)
            AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0f, 0.22f * bushScale, 0f), new Vector3(0.46f, 0.34f, 0.46f) * bushScale, Quaternion.identity, _leafMat);
            AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.10f, 0.34f * bushScale, 0.06f), new Vector3(0.32f, 0.26f, 0.32f) * bushScale, Quaternion.identity, _stemMat);

            if (stage == 3)
            {
                Material fruitMat = _crop switch
                {
                    FarmCropType.Pepper => _pepperMat,
                    FarmCropType.Strawberry => _strawberryMat,
                    _ => _tomatoMat
                };
                Vector3 fruitScale = _crop == FarmCropType.Pepper
                    ? new Vector3(0.09f, 0.18f, 0.09f)
                    : (_crop == FarmCropType.Strawberry ? new Vector3(0.11f, 0.13f, 0.11f) : new Vector3(0.15f, 0.14f, 0.15f));

                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(-0.16f, 0.28f, 0.14f), fruitScale, Quaternion.identity, fruitMat);
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.17f, 0.25f, -0.10f), fruitScale, Quaternion.identity, fruitMat);
                AddPart(cluster.transform, PrimitiveType.Sphere, new Vector3(0.02f, 0.42f, 0.12f), fruitScale, Quaternion.identity, fruitMat);
            }
        }

        private static void AddPart(Transform parent, PrimitiveType prim, Vector3 localPos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(prim);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void RefreshPrompt()
        {
            if (_trigger == null) return;
            bool isEn = IsEn;

            if (_crop == FarmCropType.None)
            {
                FarmCropSpec spec = FarmEconomyManager.SelectedCropSpec;
                string name = isEn ? spec.NameEn : spec.NameTr;
                _trigger.SetCustomPrompt(isEn
                    ? $"Plant {name} ({spec.SeedCost} ₺)"
                    : $"{name} Ek ({spec.SeedCost} ₺)");
            }
            else if (IsRipe)
            {
                string name = FarmEconomyManager.GetCropName(_crop);
                _trigger.SetCustomPrompt(isEn ? $"Harvest {name}!" : $"{name} Hasat Et!");
            }
            else if (!_isWatered)
            {
                string name = FarmEconomyManager.GetCropName(_crop);
                _trigger.SetCustomPrompt(isEn ? $"Water {name}" : $"{name} Sula");
            }
            else
            {
                int pct = Mathf.RoundToInt(_growthProgress * 100f);
                string name = FarmEconomyManager.GetCropName(_crop);
                string left = FarmEconomyManager.FormatDuration(SecondsUntilRipe, isEn);
                string fertTag = _isFertilized ? " ★" : string.Empty;
                bool canFertilize = !_isFertilized && FarmEconomyManager.Data != null && FarmEconomyManager.Data.invFertilizer > 0;
                if (canFertilize)
                {
                    _trigger.SetCustomPrompt(isEn
                        ? $"Fertilize {name} ({pct}% · +12% speed)"
                        : $"{name} Gübrele (%{pct} · +%12 hız)");
                }
                else
                {
                    _trigger.SetCustomPrompt(_tendCount < MaxTendsPerCrop
                        ? (isEn ? $"Tend {name}{fertTag} ({pct}% · {left})" : $"{name}{fertTag} Bakımı (%{pct} · {left})")
                        : (isEn ? $"{name}{fertTag} growing · {left}" : $"{name}{fertTag} büyüyor · {left}"));
                }
            }
        }

        private static void EnsureSharedPlantMaterials()
        {
            if (_stemMat != null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;

            _stemMat = MakeMat(lit, "MAT_Farm_Stem", new Color(0.18f, 0.54f, 0.20f), 0.18f);
            _leafMat = MakeMat(lit, "MAT_Farm_Leaf", new Color(0.24f, 0.68f, 0.24f), 0.22f);
            _tomatoMat = MakeMat(lit, "MAT_Farm_Tomato", new Color(0.92f, 0.16f, 0.12f), 0.65f);
            _pepperMat = MakeMat(lit, "MAT_Farm_Pepper", new Color(0.28f, 0.84f, 0.22f), 0.60f);
            _strawberryMat = MakeMat(lit, "MAT_Farm_Strawberry", new Color(0.96f, 0.16f, 0.34f), 0.55f);
            _sunflowerPetalMat = MakeMat(lit, "MAT_Farm_SunflowerPetal", new Color(0.99f, 0.82f, 0.12f), 0.30f);
            _sunflowerCoreMat = MakeMat(lit, "MAT_Farm_SunflowerCore", new Color(0.28f, 0.16f, 0.08f), 0.15f);
            _wheatMat = MakeMat(lit, "MAT_Farm_Wheat", new Color(0.92f, 0.76f, 0.28f), 0.25f);
            _eggplantMat = MakeMat(lit, "MAT_Farm_Eggplant", new Color(0.36f, 0.12f, 0.48f), 0.70f);

            _haloMat = new Material(unlit) { name = "MAT_Farm_RipeHalo" };
            if (_haloMat.HasProperty("_BaseColor")) _haloMat.SetColor("_BaseColor", new Color(1.0f, 0.88f, 0.30f, 1f));
            if (_haloMat.HasProperty("_Color")) _haloMat.SetColor("_Color", new Color(1.0f, 0.88f, 0.30f, 1f));
        }

        private static Material MakeMat(Shader sh, string name, Color col, float smoothness)
        {
            Material m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }
}
