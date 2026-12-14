using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Knows every place that fixes a car (No:73 garage = free, ATMs = 45 ₺ repair + fuel, car wash = 40 ₺) and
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

        /// <summary>Front of No:73 Selman Sokağı Oto Tamir: stopping here in a damaged car repairs it for free.</summary>
        public static readonly Vector3 GaragePosition = new Vector3(24.5f, 0.2f, 2.0f);

        private const float BadDamageThreshold = 0.35f; // normalized vehicle health
        private const float RepairedThreshold = 0.90f;

        public static RepairServiceLocator Instance { get; private set; }

        private readonly List<RepairSpot> _spots = new List<RepairSpot>(8);
        private float _rescanTimer;
        private bool _warnedThisDamageEpisode;
        private float _checkTimer;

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
                Position = GaragePosition,
                NameTr = "No:73 Oto Tamir", NameEn = "No:73 Auto Garage",
                PriceTr = "ücretsiz", PriceEn = "free"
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

        private void Update()
        {
            _rescanTimer -= Time.deltaTime;
            _checkTimer -= Time.deltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = 1.0f;

            PlayerModeController mode = PlayerModeController.Instance;
            SedanVehicleController car = mode != null && mode.IsDriving ? mode.CurrentVehicle : null;
            VehicleDamageSystem dmg = car != null ? car.GetComponent<VehicleDamageSystem>() : null;
            if (dmg == null) return;

            float hp = dmg.HealthNormalized;
            if (hp >= RepairedThreshold) { _warnedThisDamageEpisode = false; return; }
            if (hp > BadDamageThreshold || _warnedThisDamageEpisode || mode.IsModalLocked) return;

            _warnedThisDamageEpisode = true;
            if (!TryGetNearest(mode.ActiveWorldPosition, out RepairSpot spot)) return;
            int m = Mathf.RoundToInt(Vector3.Distance(mode.ActiveWorldPosition, spot.Position));
            bool keepPlayerWaypoint = PhonePanelController.Instance != null && PhonePanelController.Instance.HasCustomWaypoint;
            if (!keepPlayerWaypoint) PhonePanelController.Instance?.SetCustomWaypoint(spot.Position, "🔧 " + spot.Label);
            mode.RaiseStatusMessage(LocalizationService.IsEnglish
                ? $"⚠️ Car badly damaged! Nearest repair: {spot.Label} ({m} m, {spot.Price}){(keepPlayerWaypoint ? " — Phone ▸ Map ▸ 🔧" : " — route set on GPS")}"
                : $"⚠️ Araç ağır hasarlı! En yakın tamir: {spot.Label} ({m} m, {spot.Price}){(keepPlayerWaypoint ? " — Telefon ▸ Harita ▸ 🔧" : " — GPS rotası çizildi")}");
        }
    }
}
