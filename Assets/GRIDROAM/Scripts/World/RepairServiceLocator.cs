using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Knows every place that services a car (auto service, ATMs and car wash) and
    /// helps the player find one: the phone map's 🔧 button routes to the nearest, and when the car the player is
    /// driving becomes badly damaged the nearest repair spot is announced and set as the GPS waypoint.
    /// </summary>
    public sealed class RepairServiceLocator : MonoBehaviour
    {
        public struct RepairSpot
        {
            public Vector3 Position;
            public string NameTr;
            public string NameEn;
            public string PriceTr;
            public string PriceEn;
            public string Label => LocalizationService.IsEnglish ? NameEn : NameTr;
            public string Price => LocalizationService.IsEnglish ? PriceEn : PriceTr;
        }

        /// <summary>Forecourt of the auto service at the Aydos entrance: the repair place shown on the map.</summary>
        public static readonly Vector3 ServicePosition = new Vector3(141.2f, 0.2f, 21f);

        /// <summary>The drive in front of the own-car bay.</summary>
        public static bool OnForecourt(Vector3 car) => Mathf.Abs(car.x - ServicePosition.x) < 5f && car.z > 7f && car.z < 35f;

        private const float BadDamageThreshold = 0.35f; // normalized vehicle health
        private const float RepairedThreshold = 0.90f;

        public static RepairServiceLocator Instance { get; private set; }

        private readonly List<RepairSpot> _spots = new List<RepairSpot>(8);
        private float _rescanTimer;
        private bool _warnedThisDamageEpisode;
        private float _checkTimer;
        private Text _careDashboard;
        private int _lastWarning = -1, _lastFuel = -1, _lastKm = -1;
        private bool _lastEnglish;


        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null || Instance != null) return;
            new GameObject("Service_RepairLocator").AddComponent<RepairServiceLocator>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            OurWorldUiKit.EnsureInitialized();
            GameObject canvasObject = new GameObject("VehicleCareDashboard", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            OurWorldUiKit.ApplyResponsiveScaler(canvasObject.GetComponent<CanvasScaler>());
            var safe = OurWorldUiKit.EnsureSafeAreaContainer(canvasObject.transform);
            _careDashboard = OurWorldUiKit.CreateStretchText("Ownership", safe, "", 20, FontStyle.Bold,
                new Color(1f, .8f, .35f), TextAnchor.MiddleCenter);
            RectTransform rt = _careDashboard.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, 1f);
            rt.pivot = new Vector2(.5f, 1f);
            rt.sizeDelta = new Vector2(840f, 64f);
            rt.anchoredPosition = new Vector2(0f, -100f);
            _careDashboard.raycastTarget = false;
            _careDashboard.gameObject.SetActive(false);
        }

        private IEnumerator Start()
        {
            // Runtime district builders may create fuel pumps after scene load.
            yield return new WaitForSeconds(3f);
            foreach (var trigger in FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (trigger.Kind != InteractableKind.FuelPump) continue;
                trigger.SetCustomPrompt($"Yakıt al ({VehicleCare.FuelPricePerLitre:F0} ₺/L)",
                    $"Refuel ({VehicleCare.FuelPricePerLitre:F0} ₺/L)");
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public IReadOnlyList<RepairSpot> Spots
        {
            get
            {
                if (_spots.Count == 0 || _rescanTimer <= 0f) Rescan();
                return _spots;
            }
        }

        private void Rescan()
        {
            _rescanTimer = 20f;
            _spots.Clear();
            _spots.Add(new RepairSpot
            {
                Position = ServicePosition,
                NameTr = "Oto Servis", NameEn = "Auto Service",
                PriceTr = "hasara göre", PriceEn = "damage-based"
            });
            AtmTerminalInteractable[] atms = FindObjectsByType<AtmTerminalInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < atms.Length; i++)
            {
                if (atms[i] == null) continue;
                _spots.Add(new RepairSpot
                {
                    Position = atms[i].transform.position,
                    NameTr = "ATM (Tamir+Yakıt)", NameEn = "ATM (Repair+Fuel)",
                    PriceTr = "45 ₺", PriceEn = "45 ₺"
                });
            }
            _spots.Add(new RepairSpot
            {
                Position = CarWashStationController.StationWorldPos,
                NameTr = "Çamtepe Oto Yıkama", NameEn = "Çamtepe Car Wash",
                PriceTr = "40 ₺", PriceEn = "40 ₺"
            });
        }

        public bool TryGetNearest(Vector3 from, out RepairSpot spot)
        {
            spot = default;
            IReadOnlyList<RepairSpot> list = Spots;
            float best = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                float d = (list[i].Position - from).sqrMagnitude;
                if (d < best) { best = d; spot = list[i]; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Sets the GPS waypoint to the nearest repair spot and tells the player what it is.</summary>
        public bool RouteToNearest(bool announce = true)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || !TryGetNearest(mode.ActiveWorldPosition, out RepairSpot spot)) return false;
            if (mode.IsDriving && mode.CurrentVehicle == mode.PlayerSedan) spot = Spots[0];
            PhonePanelController.Instance?.SetCustomWaypoint(spot.Position, "🔧 " + spot.Label);
            if (announce)
            {
                int meters = Mathf.RoundToInt(Vector3.Distance(mode.ActiveWorldPosition, spot.Position));
                mode.RaiseStatusMessage(LocalizationService.IsEnglish
                    ? $"🔧 Route set: {spot.Label} · {meters} m · {spot.Price}"
                    : $"🔧 Rota çizildi: {spot.Label} · {meters} m · {spot.Price}");
            }
            return true;
        }

        private void RefreshCareDashboard(PlayerModeController mode, SedanVehicleController car)
        {
            var data = SaveManager.Instance?.Data;
            bool show = car != null && mode.PlayerSedan == car && data != null && !mode.IsModalLocked && !MainMenuController.IsMenuActive;
            if (_careDashboard.gameObject.activeSelf != show) _careDashboard.gameObject.SetActive(show);
            if (!show) return;
            int mask = VehicleCare.WarningMask(data, car.Fuel);
            int fuelTenths = Mathf.RoundToInt(car.Fuel * VehicleCare.TankLitres * 10f);
            int kmTenths = Mathf.FloorToInt(data.vehicleCareOdometerKm * 10f);
            bool en = LocalizationService.IsEnglish;
            if (mask == _lastWarning && fuelTenths == _lastFuel && kmTenths == _lastKm && en == _lastEnglish) return;
            _lastWarning = mask;
            _lastFuel = fuelTenths;
            _lastKm = kmTenths;
            _lastEnglish = en;
            _careDashboard.text = $"{kmTenths / 10f:F1} km   |   {fuelTenths / 10f:F1} L";
            if (mask != 0) _careDashboard.text += "\n" + VehicleCare.WarningText(mask, en);
        }

        private void Update()
        {
            _rescanTimer -= Time.deltaTime;
            _checkTimer -= Time.deltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = 1.0f;

            PlayerModeController mode = PlayerModeController.Instance;
            SedanVehicleController car = mode != null && mode.IsDriving ? mode.CurrentVehicle : null;
            RefreshCareDashboard(mode, car);
            VehicleDamageSystem dmg = car != null ? car.CachedDamageSystem : null;
            if (dmg == null) return;

            float hp = dmg.HealthNormalized;
            if (hp >= RepairedThreshold) { _warnedThisDamageEpisode = false; return; }
            if (hp > BadDamageThreshold || _warnedThisDamageEpisode || mode.IsModalLocked) return;

            _warnedThisDamageEpisode = true;
            if (!TryGetNearest(mode.ActiveWorldPosition, out RepairSpot spot)) return;
            if (car == mode.PlayerSedan) spot = Spots[0];
            int m = Mathf.RoundToInt(Vector3.Distance(mode.ActiveWorldPosition, spot.Position));
            bool keepPlayerWaypoint = PhonePanelController.Instance != null && PhonePanelController.Instance.HasCustomWaypoint;
            if (!keepPlayerWaypoint) PhonePanelController.Instance?.SetCustomWaypoint(spot.Position, "🔧 " + spot.Label);
            mode.RaiseStatusMessage(LocalizationService.IsEnglish
                ? $"⚠️ Car badly damaged! Nearest repair: {spot.Label} ({m} m, {spot.Price}){(keepPlayerWaypoint ? " — Phone ▸ Map ▸ 🔧" : " — route set on GPS")}"
                : $"⚠️ Araç ağır hasarlı! En yakın tamir: {spot.Label} ({m} m, {spot.Price}){(keepPlayerWaypoint ? " — Telefon ▸ Harita ▸ 🔧" : " — GPS rotası çizildi")}");
        }
    }
}
