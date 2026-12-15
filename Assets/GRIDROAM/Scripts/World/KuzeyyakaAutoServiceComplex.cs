using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace OurWorld.World
{
    public enum ServiceBayState { Cooldown, DrivingIn, ParkedWaiting, DrivingOut }

    public enum WashZoneState { Dirty = 0, Foamed = 1, Rinsed = 2, Waxed = 3 }

    public struct MechanicPartFault
    {
        public string Id;
        public string ObdCode;
        public string NameTr;
        public string NameEn;
        public string SymptomTr;
        public string SymptomEn;
        public int HealthPct;
        public int PartCostTl;
        public int LaborPayTl;
        public bool NeedsLift;
        public bool IsTuningMod;
        public bool IsFixed;
        public bool IsPerfectFix;
        public Color TargetPaintColor;
    }

    public sealed class CustomerServiceJob
    {
        public string CustomerName;
        public string CarModel;
        public Color OriginalColor;
        public int BaseHp;
        public int TunedHp;
        public bool IsWashBay;
        public bool IsObdScanned;
        public int PerfectRepairCount;
        public List<MechanicPartFault> Faults = new List<MechanicPartFault>(6);
        public WashZoneState[] WashZones;
        public string[] WashZoneNamesTr;
        public string[] WashZoneNamesEn;
        public int BaseWashReward;
        public float ArrivedRealtime;

        public int GetCleanlinessPct()
        {
            if (WashZones == null || WashZones.Length == 0) return 0;
            int pts = 0;
            for (int i = 0; i < WashZones.Length; i++)
            {
                pts += WashZones[i] switch
                {
                    WashZoneState.Foamed => 35,
                    WashZoneState.Rinsed => 85,
                    WashZoneState.Waxed  => 100,
                    _                    => 0
                };
            }
            return Mathf.RoundToInt(pts / (float)WashZones.Length);
        }
    }

    /// <summary>
    /// Dedicated 3D Kuzeyyaka Auto Service, Custom Tuning &amp; Hand Car Wash Complex (X: 110..136, Z: +16..+44):
    /// - Zero teleporting: real 3D customer cars physically drive in from the main road (Z=+3.5), turn into
    ///   Bay 1 (Mechanic &amp; Tuning Lift) or Bay 2 (Pressure Car Wash), park, and physically drive away when finished!
    /// - Bay 1: OBD-II diagnostics, multi-part engine/brake/suspension repairs, hydraulic lift articulation &amp; live 3D custom mods!
    /// - Bay 2: Visibly dirty 3D customer cars covered in 8 scrubbable 3D mud patches (Foam -> Rinse -> Ceramic Wax)!
    /// </summary>
    public sealed class KuzeyyakaAutoServiceComplex : MonoBehaviour
    {
        public static KuzeyyakaAutoServiceComplex Instance { get; private set; }

        public static readonly Vector3 ComplexWorldPos = new Vector3(122f, 0f, 26f);
        public static readonly Vector3 Bay1Pos         = new Vector3(116f, 0f, 32f); // Mechanic & Tuning Lift
        public static readonly Vector3 Bay2Pos         = new Vector3(128f, 0f, 32f); // Hand Car Wash

        private sealed class BaySlot
        {
            public bool IsWashBay;
            public Vector3 BayParkPos;
            public ServiceBayState State = ServiceBayState.Cooldown;
            public float StateTimer = 2f;
            public GameObject CarRoot;
            public Transform[] Wheels;
            public MeshRenderer[] PaintRenderers;
            public GameObject[] MudPatches;
            public GameObject SpoilerObj;
            public GameObject UnderglowObj;
            public ProceduralHumanoid CustomerNpc;
            public Transform LiftPlatform;
            public float LiftCurrentY;
            public float LiftTargetY;
            public InteractableTrigger Trigger;
            public CustomerServiceJob Job;
            public Vector3[] Waypoints;
            public int WaypointIdx;
            public bool ReversingOut;
        }

        private readonly BaySlot[] _bays = new BaySlot[2];
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>(48);
        private Shader _litShader;
        private Material _concreteMat;
        private Material _asphaltMat;
        private Material _plasterMat;
        private Material _roofMat;
        private Material _stoneMat;
        private Material _steelMat;
        private Material _mudMat;
        private Material _foamMat;
        private Material _yellowLineMat;

        public event Action OnServiceStateChanged;

        private static bool IsEn => LocalizationService.IsEnglish;

        private static readonly string[] CustomerNames =
        {
            "Mert Yılmaz", "Selin Kaya", "Kerem Demir", "Ece Arslan", "Burak Çelik", "Deniz Aydın", "Emre Şahin", "Zeynep Koç"
        };

        private static readonly string[] CarModels =
        {
            "Kuzey GT Sedan", "Vela Touring", "Çınar Sport 1.6T", "Ada Coupe RS", "Fener SUV", "Mavi Hat Hatch"
        };

        private static readonly Color[] CarPalette =
        {
            new Color(0.16f, 0.36f, 0.68f), new Color(0.76f, 0.16f, 0.18f), new Color(0.86f, 0.87f, 0.88f),
            new Color(0.22f, 0.24f, 0.27f), new Color(0.14f, 0.56f, 0.46f), new Color(0.88f, 0.64f, 0.16f)
        };

        private static readonly string[] WashZonesTr = { "Motor Kaputu", "Tavan", "Sol Kapılar", "Sağ Kapılar", "Ön Tampon", "Arka Tampon", "Bagaj Kapağı", "Jant & Marşpiyel" };
        private static readonly string[] WashZonesEn = { "Hood", "Roof", "Left Doors", "Right Doors", "Front Bumper", "Rear Bumper", "Trunk Lid", "Rims & Skirts" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_KuzeyyakaAutoService");
            go.AddComponent<KuzeyyakaAutoServiceComplex>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            InitMaterials();
            BuildPhysicalServiceComplex();
            SetupBays();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
            }
        }

        private void OnDestroy()
        {
            if (PlayerModeController.Instance != null)
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            for (int i = 0; i < _owned.Count; i++)
                if (_owned[i] != null) Destroy(_owned[i]);
            _owned.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int i = 0; i < 2; i++)
            {
                UpdateBay(_bays[i], dt);
            }
        }

        // =====================================================================
        // PUBLIC API FOR AUTO SERVICE SIM PANEL
        // =====================================================================
        public bool HasParkedJob(int bayIndex) =>
            bayIndex >= 0 && bayIndex < 2 && _bays[bayIndex] != null &&
            _bays[bayIndex].State == ServiceBayState.ParkedWaiting && _bays[bayIndex].Job != null;

        public CustomerServiceJob GetJob(int bayIndex) =>
            bayIndex >= 0 && bayIndex < 2 && _bays[bayIndex] != null ? _bays[bayIndex].Job : null;

        public ServiceBayState GetBayState(int bayIndex) =>
            bayIndex >= 0 && bayIndex < 2 && _bays[bayIndex] != null ? _bays[bayIndex].State : ServiceBayState.Cooldown;

        public static void GetMechanicLevel(out int level, out int curXp, out int nextXp)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int xp = d != null ? Mathf.Max(0, d.mechanicXp) : 0;
            level = 1; nextXp = 120;
            while (level < 10 && xp >= nextXp) { xp -= nextXp; level++; nextXp += 80; }
            curXp = level >= 10 ? nextXp : xp;
        }

        public bool RunObdScan(int bayIndex)
        {
            if (!HasParkedJob(bayIndex)) return false;
            var job = _bays[bayIndex].Job;
            if (job.IsWashBay || job.IsObdScanned) return false;
            job.IsObdScanned = true;
            GameFeelAudio.PlayUiClick();
            if (_bays[bayIndex].CarRoot != null)
                GameFeelAudio.SpawnBurst(_bays[bayIndex].CarRoot.transform.position + Vector3.up * 1.4f, new Color(0.22f, 0.86f, 0.98f), count: 10, spread: 0.5f);
            OnServiceStateChanged?.Invoke();
            return true;
        }

        public bool TryRepairFault(int bayIndex, int faultIdx, out string feedback, bool perfectTorque = false)
        {
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;
            BaySlot bay = _bays[bayIndex];
            CustomerServiceJob job = bay.Job;
            if (job.IsWashBay || !job.IsObdScanned || faultIdx < 0 || faultIdx >= job.Faults.Count) return false;

            MechanicPartFault f = job.Faults[faultIdx];
            if (f.IsFixed) return false;

            if (f.PartCostTl > 0 && SaveManager.Instance != null && !SaveManager.Instance.TrySpend(f.PartCostTl))
            {
                feedback = IsEn ? $"Need {f.PartCostTl} ₺ for spare part." : $"Yedek parça için {f.PartCostTl} ₺ gerekiyor.";
                return false;
            }

            f.IsFixed = true;
            f.IsPerfectFix = perfectTorque;
            f.HealthPct = 100;
            if (perfectTorque)
            {
                f.LaborPayTl = Mathf.RoundToInt(f.LaborPayTl * 1.25f);
                job.PerfectRepairCount++;
            }
            job.Faults[faultIdx] = f;

            // Animate real 3D hydraulic lift + apply live 3D tuning mods!
            bay.LiftTargetY = f.NeedsLift ? 1.25f : 0.0f;
            if (f.Id == "mod_paint" && bay.PaintRenderers != null)
            {
                bool hasGoldKit = OurWorldIapManager.IsOwned(OurWorldIapCatalog.AutoGoldChromeKitId);
                Color paintCol = hasGoldKit ? Color.Lerp(f.TargetPaintColor, new Color(0.98f, 0.80f, 0.28f), 0.35f) : f.TargetPaintColor;
                for (int i = 0; i < bay.PaintRenderers.Length; i++)
                {
                    if (bay.PaintRenderers[i] == null) continue;
                    Material m = bay.PaintRenderers[i].material;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", paintCol);
                    if (hasGoldKit && m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.88f);
                    if (hasGoldKit && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.92f);
                    m.color = paintCol;
                }
            }
            else if (f.Id == "mod_spoiler" && bay.SpoilerObj != null)
            {
                bay.SpoilerObj.SetActive(true);
            }
            else if (f.Id == "mod_neon" && bay.UnderglowObj != null)
            {
                bay.UnderglowObj.SetActive(true);
            }
            else if (f.Id == "mod_ecu")
            {
                job.TunedHp = job.BaseHp + (perfectTorque ? 55 : 42);
            }

            Vector3 fxPos = bay.CarRoot != null ? bay.CarRoot.transform.position + Vector3.up * 1.2f : bay.BayParkPos;
            GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(fxPos, perfectTorque ? new Color(1f, 0.84f, 0.22f) : (f.IsTuningMod ? new Color(0.98f, 0.78f, 0.25f) : new Color(0.32f, 0.88f, 0.56f)), count: perfectTorque ? 22 : 14, spread: 0.75f);

            string perfTag = perfectTorque ? (IsEn ? " ⚡ PERFECT TORQUE (+25% Labor!)" : " ⚡ MÜKEMMEL TORK (+%25 İşçilik!)") : string.Empty;
            feedback = IsEn
                ? $"✓ Completed: {f.NameEn}!{perfTag}"
                : $"✓ Tamamlandı: {f.NameTr}!{perfTag}";
            OnServiceStateChanged?.Invoke();
            return true;
        }

        public bool TryWashZone(int bayIndex, int zoneIdx, int toolIndex, out string feedback)
        {
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;
            BaySlot bay = _bays[bayIndex];
            CustomerServiceJob job = bay.Job;
            if (!job.IsWashBay || job.WashZones == null || zoneIdx < 0 || zoneIdx >= job.WashZones.Length) return false;

            WashZoneState cur = job.WashZones[zoneIdx];
            bool hasProCannon = SaveManager.Instance != null && SaveManager.Instance.Data.hasProWashCannon;
            bool hasGoldKit = OurWorldIapManager.IsOwned(OurWorldIapCatalog.AutoGoldChromeKitId);
            string zName = IsEn ? job.WashZoneNamesEn[zoneIdx] : job.WashZoneNamesTr[zoneIdx];

            // Spray VFX directly at the exact 3D panel on the car!
            Vector3 sprayPos = (bay.MudPatches != null && zoneIdx < bay.MudPatches.Length && bay.MudPatches[zoneIdx] != null)
                ? bay.MudPatches[zoneIdx].transform.position + Vector3.up * 0.12f
                : (bay.CarRoot != null ? bay.CarRoot.transform.position + Vector3.up * 1.25f : bay.BayParkPos);

            if (toolIndex == 0)
            {
                if (cur != WashZoneState.Dirty) { feedback = IsEn ? $"{zName} is already foamed or clean!" : $"{zName} zaten köpüklü veya temiz!"; return false; }
                job.WashZones[zoneIdx] = hasProCannon ? WashZoneState.Rinsed : WashZoneState.Foamed;
                UpdateMudPatchVisual(bay, zoneIdx, job.WashZones[zoneIdx]);
                GameFeelAudio.PlayUiClick();
                Color foamBurstCol = hasGoldKit ? Color.HSVToRGB(Random.value, 0.55f, 1f) : Color.white;
                GameFeelAudio.SpawnBurst(sprayPos, foamBurstCol, count: 14, spread: 0.65f);
                feedback = IsEn ? $"🫧 Foamed {zName}! (Cleanliness: {job.GetCleanlinessPct()}%)" : $"🫧 {zName} köpüklendi! (Temizlik: %{job.GetCleanlinessPct()})";
            }
            else if (toolIndex == 1)
            {
                if (cur == WashZoneState.Dirty && !hasProCannon) { feedback = IsEn ? $"Apply Foam to {zName} first!" : $"Önce {zName} bölgesine köpük sık!"; return false; }
                if (cur >= WashZoneState.Rinsed) { feedback = IsEn ? $"{zName} is already rinsed!" : $"{zName} zaten durulandı!"; return false; }
                job.WashZones[zoneIdx] = WashZoneState.Rinsed;
                UpdateMudPatchVisual(bay, zoneIdx, WashZoneState.Rinsed);
                GameFeelAudio.PlayUiClick();
                GameFeelAudio.SpawnBurst(sprayPos, new Color(0.55f, 0.90f, 1f), count: 16, spread: 0.75f);
                feedback = IsEn ? $"💦 Pressure-rinsed {zName}! (Cleanliness: {job.GetCleanlinessPct()}%)" : $"💦 {zName} tazyikli suyla durulandı! (Temizlik: %{job.GetCleanlinessPct()})";
            }
            else
            {
                if (cur != WashZoneState.Rinsed) { feedback = IsEn ? $"Rinse {zName} clean before waxing!" : $"Cila için önce {zName} bölgesini durula!"; return false; }
                job.WashZones[zoneIdx] = WashZoneState.Waxed;
                UpdateMudPatchVisual(bay, zoneIdx, WashZoneState.Waxed);
                GameFeelAudio.PlayCoinChime();
                GameFeelAudio.SpawnBurst(sprayPos, hasGoldKit ? new Color(1f, 0.85f, 0.20f) : new Color(1f, 0.92f, 0.52f), count: 16, spread: 0.65f);
                feedback = IsEn ? $"✨ Ceramic waxed {zName}! (Shine: {job.GetCleanlinessPct()}%)" : $"✨ {zName} seramik cilayla parlatıldı! (Parlaklık: %{job.GetCleanlinessPct()})";
            }

            OnServiceStateChanged?.Invoke();
            return true;
        }

        public bool TryDeliverCompletedCar(int bayIndex, out int earnedTl, out string feedback)
        {
            earnedTl = 0;
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;

            BaySlot bay = _bays[bayIndex];
            CustomerServiceJob job = bay.Job;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;

            GetMechanicLevel(out int mLv, out _, out _);
            float lvBonus = 1f + (mLv - 1) * 0.06f;

            if (!job.IsWashBay)
            {
                int fixedCount = 0;
                int laborSum = 0;
                for (int i = 0; i < job.Faults.Count; i++)
                {
                    if (job.Faults[i].IsFixed) { fixedCount++; laborSum += job.Faults[i].LaborPayTl; }
                }
                if (fixedCount < job.Faults.Count)
                {
                    feedback = IsEn
                        ? $"Finish all repairs first ({fixedCount}/{job.Faults.Count} done)!"
                        : $"Önce tüm tamir/modifiye işlerini bitir ({fixedCount}/{job.Faults.Count})!";
                    return false;
                }
                float obdBonus = (d != null && d.hasProObdScanner) ? 1.15f : 1.0f;
                earnedTl = Mathf.RoundToInt(laborSum * lvBonus * obdBonus * NeighborhoodReputation.GetJobRewardMultiplier());
                if (d != null)
                {
                    d.totalServiceCarsCompleted++;
                    d.totalCarsRepaired++;
                    d.mechanicXp += 45 + job.Faults.Count * 10;
                    d.mechanicTotalRevenue += earnedTl;
                }
            }
            else
            {
                int rinsed = 0, waxed = 0;
                for (int i = 0; i < job.WashZones.Length; i++)
                {
                    if (job.WashZones[i] >= WashZoneState.Rinsed) rinsed++;
                    if (job.WashZones[i] == WashZoneState.Waxed) waxed++;
                }
                if (rinsed < job.WashZones.Length)
                {
                    feedback = IsEn
                        ? $"Wash & rinse all panels first ({rinsed}/{job.WashZones.Length} clean)!"
                        : $"Teslim etmeden önce tüm bölgeleri yıka & durula ({rinsed}/{job.WashZones.Length} temiz)!";
                    return false;
                }
                float waxBonus = waxed == job.WashZones.Length ? 1.40f : (1f + (waxed / (float)job.WashZones.Length) * 0.25f);
                earnedTl = Mathf.RoundToInt(job.BaseWashReward * waxBonus * lvBonus * NeighborhoodReputation.GetJobRewardMultiplier());
                if (d != null)
                {
                    d.totalCarsHandWashed++;
                    d.totalCarWashes++;
                    d.mechanicXp += waxed == job.WashZones.Length ? 42 : 28;
                    d.mechanicTotalRevenue += earnedTl;
                }
            }

            SaveManager.Instance?.AddMoney(earnedTl);
            NeighborhoodReputation.AddReputation(10, job.IsWashBay ? (IsEn ? "Pro Car Wash" : "Oto Yıkama") : (IsEn ? "Auto Mechanic" : "Oto Tamir & Modifiye"));
            SaveManager.Instance?.Save();

            // Lower lift cleanly & tell the real 3D customer car to DRIVE OUT back onto the road!
            bay.LiftTargetY = 0f;
            if (bay.CustomerNpc != null) bay.CustomerNpc.gameObject.SetActive(false);
            StartCustomerDriveOut(bay);

            GameFeelAudio.PlayMilestoneFanfare();
            feedback = IsEn
                ? $"🚗 {job.CustomerName} paid +{earnedTl} ₺ and is driving away happy!"
                : $"🚗 {job.CustomerName} +{earnedTl} ₺ ödedi ve aracıyla mutlu ayrılıyor!";
            PlayerModeController.Instance?.RaiseStatusMessage(feedback);
            OnServiceStateChanged?.Invoke();
            return true;
        }

        // =====================================================================
        // REAL DRIVING CUSTOMER CAR STATE MACHINE (ZERO TELEPORTING!)
        // =====================================================================
        private void SetupBays()
        {
            _bays[0] = new BaySlot { IsWashBay = false, BayParkPos = Bay1Pos, State = ServiceBayState.Cooldown, StateTimer = 1.5f };
            _bays[1] = new BaySlot { IsWashBay = true,  BayParkPos = Bay2Pos, State = ServiceBayState.Cooldown, StateTimer = 3.5f };

            // Link lift platform & interactive triggers
            Transform lift = transform.Find("AutoServiceComplex/Bay1_LiftPlatform");
            _bays[0].LiftPlatform = lift;

            _bays[0].Trigger = CreateBayTrigger("Bay1_RepairTrigger", Bay1Pos + new Vector3(-3.0f, 0f, -4.5f),
                "kuzeyyaka_service_bay1", "🔧 Tamir & Modifiye Lifti", "🔧 Mechanic & Tuning Lift");
            _bays[1].Trigger = CreateBayTrigger("Bay2_WashTrigger",   Bay2Pos + new Vector3( 3.0f, 0f, -4.5f),
                "kuzeyyaka_service_bay2", "💦 Oto Yıkama & Detay", "💦 Hand Car Wash & Detail");
        }

        private InteractableTrigger CreateBayTrigger(string name, Vector3 pos, string id, string tr, string en)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            InteractableTrigger t = go.AddComponent<InteractableTrigger>();
            t.Configure(InteractableKind.InspectObject, id, "ui.btn.talk", 4.6f);
            t.SetCustomPrompt(tr, en);
            return t;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            if (trig.InteractableId == "kuzeyyaka_service_bay1")
            {
                AutoServiceSimPanel.EnsureInstance().Open(0);
            }
            else if (trig.InteractableId == "kuzeyyaka_service_bay2")
            {
                AutoServiceSimPanel.EnsureInstance().Open(1);
            }
        }

        private void UpdateBay(BaySlot bay, float dt)
        {
            if (bay == null) return;

            // Smooth hydraulic lift vertical articulation (Bay 1)
            if (bay.LiftPlatform != null)
            {
                bay.LiftCurrentY = Mathf.MoveTowards(bay.LiftCurrentY, bay.LiftTargetY, dt * 0.9f);
                Vector3 lp = bay.LiftPlatform.localPosition;
                lp.y = 0.08f + bay.LiftCurrentY;
                bay.LiftPlatform.localPosition = lp;
                if (bay.State == ServiceBayState.ParkedWaiting && bay.CarRoot != null)
                {
                    Vector3 cp = bay.CarRoot.transform.position;
                    cp.y = 0.04f + bay.LiftCurrentY;
                    bay.CarRoot.transform.position = cp;
                }
            }

            if (bay.State == ServiceBayState.Cooldown)
            {
                bay.StateTimer -= dt;
                if (bay.StateTimer <= 0f)
                {
                    SpawnAndDriveInCustomer(bay);
                }
            }
            else if (bay.State == ServiceBayState.DrivingIn || bay.State == ServiceBayState.DrivingOut)
            {
                if (bay.CarRoot == null || bay.Waypoints == null || bay.WaypointIdx >= bay.Waypoints.Length)
                {
                    FinishCarDrivePhase(bay);
                    return;
                }

                // Wait until lift is lowered before reversing out
                if (bay.State == ServiceBayState.DrivingOut && bay.LiftCurrentY > 0.08f) return;

                Vector3 target = bay.Waypoints[bay.WaypointIdx];
                Vector3 pos = bay.CarRoot.transform.position;
                Vector3 delta = target - pos;
                delta.y = 0f;
                float dist = delta.magnitude;
                float speed = bay.ReversingOut && bay.WaypointIdx == 0 ? 3.8f : 7.8f;

                if (dist <= 0.35f)
                {
                    bay.WaypointIdx++;
                    if (bay.WaypointIdx >= bay.Waypoints.Length) FinishCarDrivePhase(bay);
                    return;
                }

                Vector3 dir = delta / dist;
                bay.CarRoot.transform.position = pos + dir * Mathf.Min(dist, speed * dt);

                // Face travel direction (or face forward while reversing out of the bay!)
                Vector3 lookDir = (bay.ReversingOut && bay.WaypointIdx == 0) ? -dir : dir;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    Quaternion desiredRot = Quaternion.LookRotation(lookDir, Vector3.up);
                    bay.CarRoot.transform.rotation = Quaternion.Slerp(bay.CarRoot.transform.rotation, desiredRot, Mathf.Min(1f, dt * 5.5f));
                }

                // Spin wheels visibly!
                if (bay.Wheels != null)
                {
                    float spin = (bay.ReversingOut && bay.WaypointIdx == 0 ? -1f : 1f) * speed * 110f * dt;
                    for (int w = 0; w < bay.Wheels.Length; w++)
                        if (bay.Wheels[w] != null) bay.Wheels[w].Rotate(spin, 0f, 0f, Space.Self);
                }
            }
        }

        private void SpawnAndDriveInCustomer(BaySlot bay)
        {
            if (bay.CarRoot != null) Destroy(bay.CarRoot);
            if (bay.CustomerNpc != null) Destroy(bay.CustomerNpc.gameObject);

            bay.Job = GenerateCustomerJob(bay.IsWashBay);
            bay.CarRoot = BuildCustomer3DCar(bay, bay.Job.OriginalColor, bay.IsWashBay);

            // Spawn down the road (X = 76, Z = +3.5) and physically drive into the service bay!
            Vector3 roadStart = new Vector3(76f, 0.04f, 3.5f);
            Vector3 turnPoint = new Vector3(bay.BayParkPos.x, 0.04f, 3.5f);
            Vector3 apronEntry = new Vector3(bay.BayParkPos.x, 0.04f, 18.0f);
            Vector3 parkSpot = new Vector3(bay.BayParkPos.x, 0.04f, bay.BayParkPos.z);

            bay.CarRoot.transform.position = roadStart;
            bay.CarRoot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            bay.Waypoints = new[] { turnPoint, apronEntry, parkSpot };
            bay.WaypointIdx = 0;
            bay.ReversingOut = false;
            bay.State = ServiceBayState.DrivingIn;
            OnServiceStateChanged?.Invoke();
        }

        private void StartCustomerDriveOut(BaySlot bay)
        {
            // Reverse cleanly out of bay, turn onto road Z=+3.5, and drive away to X=178!
            Vector3 reverseStop = new Vector3(bay.BayParkPos.x, 0.04f, 14.5f);
            Vector3 roadTurn    = new Vector3(bay.BayParkPos.x + 6f, 0.04f, 3.5f);
            Vector3 roadExit    = new Vector3(176f, 0.04f, 3.5f);

            bay.Waypoints = new[] { reverseStop, roadTurn, roadExit };
            bay.WaypointIdx = 0;
            bay.ReversingOut = true;
            bay.State = ServiceBayState.DrivingOut;
        }

        private void FinishCarDrivePhase(BaySlot bay)
        {
            if (bay.State == ServiceBayState.DrivingIn)
            {
                bay.State = ServiceBayState.ParkedWaiting;
                if (bay.CarRoot != null)
                {
                    bay.CarRoot.transform.position = new Vector3(bay.BayParkPos.x, 0.04f, bay.BayParkPos.z);
                    bay.CarRoot.transform.rotation = Quaternion.identity;
                }
                // Spawn customer NPC standing beside their parked car!
                ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
                if (template != null)
                {
                    Vector3 npcPos = bay.BayParkPos + new Vector3(bay.IsWashBay ? 2.6f : -2.6f, 0f, -1.5f);
                    GameObject npcGo = new GameObject(bay.IsWashBay ? "WashCustomerNPC" : "MechanicCustomerNPC");
                    npcGo.transform.SetParent(transform, false);
                    npcGo.transform.position = npcPos;
                    npcGo.transform.rotation = Quaternion.Euler(0f, bay.IsWashBay ? -70f : 70f, 0f);
                    bay.CustomerNpc = ProceduralHumanoid.CloneVisible(template, npcGo.transform);
                    if (bay.CustomerNpc != null)
                    {
                        bay.CustomerNpc.transform.localPosition = Vector3.zero;
                        bay.CustomerNpc.transform.localRotation = Quaternion.identity;
                    }
                }
                OnServiceStateChanged?.Invoke();
            }
            else if (bay.State == ServiceBayState.DrivingOut)
            {
                if (bay.CarRoot != null) { Destroy(bay.CarRoot); bay.CarRoot = null; }
                if (bay.CustomerNpc != null) { Destroy(bay.CustomerNpc.gameObject); bay.CustomerNpc = null; }
                bay.Job = null;
                bay.State = ServiceBayState.Cooldown;
                bay.StateTimer = 4.0f;
                OnServiceStateChanged?.Invoke();
            }
        }

        // =====================================================================
        // JOB GENERATOR & 3D CUSTOMER CAR + MUD PATCHES
        // =====================================================================
        private CustomerServiceJob GenerateCustomerJob(bool isWashBay)
        {
            var job = new CustomerServiceJob
            {
                CustomerName = CustomerNames[Random.Range(0, CustomerNames.Length)],
                CarModel = CarModels[Random.Range(0, CarModels.Length)],
                OriginalColor = CarPalette[Random.Range(0, CarPalette.Length)],
                IsWashBay = isWashBay
            };

            if (isWashBay)
            {
                job.WashZones = new WashZoneState[WashZonesTr.Length];
                job.WashZoneNamesTr = WashZonesTr;
                job.WashZoneNamesEn = WashZonesEn;
                job.BaseWashReward = Random.Range(155, 245);
                return job;
            }

            // Mechanic & Custom Tuning Job (3–5 parts with real OBD-II codes & symptoms!)
            job.BaseHp = Random.Range(115, 195);
            job.TunedHp = job.BaseHp;
            job.ArrivedRealtime = Time.realtimeSinceStartup;
            GetMechanicLevel(out int mLv, out _, out _);
            bool hasDyno = SaveManager.Instance != null && SaveManager.Instance.Data.hasDynoTuningBench;

            var pool = new List<MechanicPartFault>
            {
                new MechanicPartFault { Id = "oil",     ObdCode = "P0524", NameTr = "Motor Yağı & Filtre Değişimi", NameEn = "Engine Oil & Filter",  SymptomTr = "Yağ basıncı düşük",         SymptomEn = "Low oil pressure",      HealthPct = Random.Range(8, 26),  PartCostTl = 45,  LaborPayTl = 145, NeedsLift = true },
                new MechanicPartFault { Id = "brakes",  ObdCode = "C0035", NameTr = "Ön & Arka Fren Balataları",    NameEn = "Front & Rear Brakes",  SymptomTr = "Frenlemede metal sesi",     SymptomEn = "Brake grinding noise",  HealthPct = Random.Range(10, 28), PartCostTl = 65,  LaborPayTl = 190, NeedsLift = true },
                new MechanicPartFault { Id = "plugs",   ObdCode = "P0301", NameTr = "Buji & Ateşleme Bobini",       NameEn = "Spark Plugs & Coils",  SymptomTr = "1. silindirde tekleme",     SymptomEn = "Cylinder 1 misfire",    HealthPct = Random.Range(12, 32), PartCostTl = 55,  LaborPayTl = 170, NeedsLift = false },
                new MechanicPartFault { Id = "battery", ObdCode = "P0562", NameTr = "12V Akü & Alternatör Testi",   NameEn = "12V Battery & Alt.",   SymptomTr = "Şarj voltajı 11.4V düşük", SymptomEn = "Low 11.4V charging",    HealthPct = Random.Range(6, 22),  PartCostTl = 75,  LaborPayTl = 200, NeedsLift = false },
                new MechanicPartFault { Id = "susp",    ObdCode = "C1280", NameTr = "Amortisör & Rot Ayarı",        NameEn = "Suspension & Align",   SymptomTr = "Direksiyon sağa çekiyor",   SymptomEn = "Steering pulls right",  HealthPct = Random.Range(14, 30), PartCostTl = 85,  LaborPayTl = 235, NeedsLift = true },
                new MechanicPartFault { Id = "turbo",   ObdCode = "P0299", NameTr = "Turbo Hortumu & Intercooler",  NameEn = "Turbo Hose & Cooler",  SymptomTr = "Turbo basınç kaçağı",       SymptomEn = "Turbo boost leak",      HealthPct = Random.Range(10, 25), PartCostTl = 110, LaborPayTl = 290, NeedsLift = false }
            };

            int faultCount = Mathf.Clamp(3 + (mLv >= 3 ? 1 : 0), 3, 4);
            for (int i = 0; i < faultCount && pool.Count > 0; i++)
            {
                int pick = Random.Range(0, pool.Count);
                job.Faults.Add(pool[pick]);
                pool.RemoveAt(pick);
            }

            // Optional Customer Custom Tuning Request (Paint / Spoiler / Neon Underglow / Stage-1 ECU)!
            if (Random.value < (hasDyno ? 0.90f : 0.65f))
            {
                int modRoll = Random.Range(0, hasDyno ? 4 : 3);
                if (modRoll == 0)
                {
                    Color newCol = CarPalette[Random.Range(0, CarPalette.Length)];
                    job.Faults.Add(new MechanicPartFault
                    {
                        Id = "mod_paint", ObdCode = "MOD-01", NameTr = "🎨 Özel Metalik Boya Talebi", NameEn = "🎨 Custom Metallic Respray",
                        SymptomTr = "Showroom fırın boya", SymptomEn = "Showroom booth respray",
                        HealthPct = 0, PartCostTl = 90, LaborPayTl = 295, NeedsLift = false, IsTuningMod = true, TargetPaintColor = newCol
                    });
                }
                else if (modRoll == 1)
                {
                    job.Faults.Add(new MechanicPartFault
                    {
                        Id = "mod_spoiler", ObdCode = "MOD-02", NameTr = "🏎️ Karbon Arka Spoiler Montajı", NameEn = "🏎️ Carbon Rear Spoiler",
                        SymptomTr = "Yüksek hız downforce", SymptomEn = "High-speed downforce",
                        HealthPct = 0, PartCostTl = 110, LaborPayTl = 325, NeedsLift = false, IsTuningMod = true
                    });
                }
                else if (modRoll == 2)
                {
                    job.Faults.Add(new MechanicPartFault
                    {
                        Id = "mod_neon", ObdCode = "MOD-03", NameTr = "💡 Alt Neon LED Kit Montajı", NameEn = "💡 Underglow Neon LED Kit",
                        SymptomTr = "Gece sürüşü neon altı", SymptomEn = "Night street neon glow",
                        HealthPct = 0, PartCostTl = 95, LaborPayTl = 310, NeedsLift = true, IsTuningMod = true
                    });
                }
                else
                {
                    job.Faults.Add(new MechanicPartFault
                    {
                        Id = "mod_ecu", ObdCode = "DYNO-1", NameTr = "🔥 Stage-1 Dyno ECU Yazılımı (+45 HP)", NameEn = "🔥 Stage-1 Dyno ECU Tune (+45 HP)",
                        SymptomTr = $"Hedef: {job.BaseHp} HP → {job.BaseHp + 45} HP", SymptomEn = $"Target: {job.BaseHp} HP → {job.BaseHp + 45} HP",
                        HealthPct = 0, PartCostTl = 140, LaborPayTl = 470, NeedsLift = false, IsTuningMod = true
                    });
                }
            }
            return job;
        }

        private GameObject BuildCustomer3DCar(BaySlot bay, Color bodyCol, bool addMudPatches)
        {
            GameObject root = new GameObject(bay.IsWashBay ? "CustomerCar_Wash" : "CustomerCar_Mechanic");
            root.transform.SetParent(transform, false);

            GameObject model = OurWorldModelLibrary.InstantiateModel("OW_SedanCar", root.transform, Vector3.zero, Quaternion.identity, Vector3.one);
            var paints = new List<MeshRenderer>(4);
            var wheels = new List<Transform>(4);

            if (model != null)
            {
                OurWorldModelLibrary.TintMaterialByKeyword(model, "Body", bodyCol);
                OurWorldModelLibrary.TintMaterialByKeyword(model, "Paint", bodyCol);
                foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    if (mr.sharedMaterial != null && (mr.sharedMaterial.name.Contains("Body") || mr.sharedMaterial.name.Contains("Paint")))
                        paints.Add(mr);
                }
                foreach (Transform t in model.GetComponentsInChildren<Transform>())
                {
                    if (t.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0) wheels.Add(t);
                }
            }
            else
            {
                GameObject body = CreateBox("Body", root.transform, new Vector3(0f, 0.72f, 0f), new Vector3(1.85f, 0.75f, 4.35f), MakeColorMat(bodyCol), false);
                CreateBox("Cabin", root.transform, new Vector3(0f, 1.32f, -0.15f), new Vector3(1.62f, 0.56f, 2.10f), MakeColorMat(new Color(0.14f, 0.18f, 0.24f)), false);
                paints.Add(body.GetComponent<MeshRenderer>());
            }

            // Optional rear spoiler (hidden until customer tuning step installs it!)
            GameObject spoiler = new GameObject("CustomSpoiler");
            spoiler.transform.SetParent(root.transform, false);
            CreateBox("Wing", spoiler.transform, new Vector3(0f, 1.24f, -1.95f), new Vector3(1.68f, 0.08f, 0.34f), _steelMat, false);
            CreateBox("LegL", spoiler.transform, new Vector3(-0.55f, 1.08f, -1.95f), new Vector3(0.08f, 0.28f, 0.16f), _steelMat, false);
            CreateBox("LegR", spoiler.transform, new Vector3( 0.55f, 1.08f, -1.95f), new Vector3(0.08f, 0.28f, 0.16f), _steelMat, false);
            spoiler.SetActive(false);
            bay.SpoilerObj = spoiler;

            // Optional 3D Neon Underglow LED bars (lit when customer orders MOD-03!)
            GameObject underglow = new GameObject("CustomUnderglow");
            underglow.transform.SetParent(root.transform, false);
            Material neonMat = MakeColorMat(new Color(0.12f, 0.92f, 1f));
            neonMat.EnableKeyword("_EMISSION");
            neonMat.SetColor("_EmissionColor", new Color(0.12f, 0.92f, 1f) * 2.4f);
            CreateBox("NeonL", underglow.transform, new Vector3(-0.88f, 0.16f, 0f), new Vector3(0.08f, 0.05f, 3.1f), neonMat, false);
            CreateBox("NeonR", underglow.transform, new Vector3( 0.88f, 0.16f, 0f), new Vector3(0.08f, 0.05f, 3.1f), neonMat, false);
            CreateBox("NeonF", underglow.transform, new Vector3( 0f,    0.16f, 1.85f), new Vector3(1.5f, 0.05f, 0.08f), neonMat, false);
            CreateBox("NeonB", underglow.transform, new Vector3( 0f,    0.16f,-1.85f), new Vector3(1.5f, 0.05f, 0.08f), neonMat, false);
            underglow.SetActive(false);
            bay.UnderglowObj = underglow;

            bay.PaintRenderers = paints.ToArray();
            bay.Wheels = wheels.ToArray();

            // 8 real 3D visible mud/grime patches on incoming Wash Bay cars!
            if (addMudPatches)
            {
                Vector3[] patchPos =
                {
                    new Vector3( 0.00f, 1.02f,  1.35f), // 0: Hood
                    new Vector3( 0.00f, 1.56f, -0.10f), // 1: Roof
                    new Vector3(-0.96f, 0.74f,  0.00f), // 2: Left Doors
                    new Vector3( 0.96f, 0.74f,  0.00f), // 3: Right Doors
                    new Vector3( 0.00f, 0.52f,  2.18f), // 4: Front Bumper
                    new Vector3( 0.00f, 0.52f, -2.18f), // 5: Rear Bumper
                    new Vector3( 0.00f, 1.04f, -1.55f), // 6: Trunk
                    new Vector3( 0.94f, 0.34f,  0.60f), // 7: Rims & Skirts
                };
                Vector3[] patchScale =
                {
                    new Vector3(1.30f, 0.08f, 1.05f),
                    new Vector3(1.25f, 0.08f, 1.30f),
                    new Vector3(0.09f, 0.48f, 1.85f),
                    new Vector3(0.09f, 0.48f, 1.85f),
                    new Vector3(1.55f, 0.32f, 0.12f),
                    new Vector3(1.55f, 0.32f, 0.12f),
                    new Vector3(1.30f, 0.08f, 0.78f),
                    new Vector3(0.12f, 0.24f, 2.20f),
                };
                bay.MudPatches = new GameObject[patchPos.Length];
                for (int i = 0; i < patchPos.Length; i++)
                {
                    bay.MudPatches[i] = CreateBox($"MudPatch_{i}", root.transform, patchPos[i], patchScale[i], _mudMat, collider: false);
                }
            }
            return root;
        }

        private void UpdateMudPatchVisual(BaySlot bay, int zoneIdx, WashZoneState state)
        {
            if (bay.MudPatches == null || zoneIdx < 0 || zoneIdx >= bay.MudPatches.Length) return;
            GameObject patch = bay.MudPatches[zoneIdx];
            if (patch == null) return;
            if (state == WashZoneState.Foamed)
            {
                patch.SetActive(true);
                patch.GetComponent<MeshRenderer>().sharedMaterial = _foamMat;
            }
            else if (state >= WashZoneState.Rinsed)
            {
                patch.SetActive(false);
            }
        }

        // =====================================================================
        // 3D ARCHITECTURAL AUTO SERVICE, TUNING & CAR WASH COMPLEX (PBR!)
        // =====================================================================
        private void BuildPhysicalServiceComplex()
        {
            Transform root = new GameObject("AutoServiceComplex").transform;
            root.SetParent(transform, false);

            // Asphalt approach driveway connecting directly to main road (Z = +4 .. +22)
            CreateBox("ServiceDriveway", root, new Vector3(122f, 0.018f, 13f), new Vector3(24f, 0.04f, 19f), _asphaltMat, collider: false);

            // PBR Concrete forecourt slab (X: 108..136, Z: 22..42)
            CreateBox("ServiceForecourt", root, new Vector3(122f, 0.03f, 32f), new Vector3(28f, 0.06f, 20f), _concreteMat, collider: false);

            // Painted yellow bay guide lines
            CreateBox("Line1L", root, new Vector3(113.2f, 0.065f, 32f), new Vector3(0.18f, 0.02f, 9.5f), _yellowLineMat, false);
            CreateBox("Line1R", root, new Vector3(118.8f, 0.065f, 32f), new Vector3(0.18f, 0.02f, 9.5f), _yellowLineMat, false);
            CreateBox("Line2L", root, new Vector3(125.2f, 0.065f, 32f), new Vector3(0.18f, 0.02f, 9.5f), _yellowLineMat, false);
            CreateBox("Line2R", root, new Vector3(130.8f, 0.065f, 32f), new Vector3(0.18f, 0.02f, 9.5f), _yellowLineMat, false);

            // Cut-stone plinth + weathered plaster garage walls (open south bays for driving in!)
            CreateBox("BackWallPlinth", root, new Vector3(122f, 0.45f, 40.2f), new Vector3(26.4f, 0.90f, 0.8f), _stoneMat, true);
            CreateBox("BackWall",       root, new Vector3(122f, 3.10f, 40.2f), new Vector3(26.0f, 4.40f, 0.6f), _plasterMat, true);
            CreateBox("WestWall",       root, new Vector3(109.2f, 2.65f, 33.0f), new Vector3(0.6f, 5.30f, 14.8f), _plasterMat, true);
            CreateBox("EastWall",       root, new Vector3(134.8f, 2.65f, 33.0f), new Vector3(0.6f, 5.30f, 14.8f), _plasterMat, true);
            CreateBox("CenterPillar",   root, new Vector3(122.0f, 2.65f, 33.0f), new Vector3(0.6f, 5.30f, 14.2f), _plasterMat, true);

            // Overhanging fascia + pitched terracotta gable roof
            CreateBox("FrontFascia", root, new Vector3(122f, 5.35f, 25.6f), new Vector3(26.8f, 1.15f, 0.7f), _steelMat, false);
            CreateBox("RoofSlopeS",  root, new Vector3(122f, 6.45f, 29.5f), new Vector3(27.2f, 0.30f, 8.8f), _roofMat, false, Quaternion.Euler(14f, 0f, 0f));
            CreateBox("RoofSlopeN",  root, new Vector3(122f, 6.45f, 36.8f), new Vector3(27.2f, 0.30f, 8.8f), _roofMat, false, Quaternion.Euler(-14f, 0f, 0f));

            // Glowing architectural fascia signboard
            GameObject signGo = new GameObject("ServiceFasciaSign");
            signGo.transform.SetParent(root, false);
            signGo.transform.position = new Vector3(122f, 5.38f, 25.18f);
            TextMesh tm = signGo.AddComponent<TextMesh>();
            tm.text = "KUZEYYAKA OTO SERVİS · MODİFİYE · YIKAMA";
            tm.characterSize = 0.085f;
            tm.fontSize = 48;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(1.0f, 0.86f, 0.34f);

            // Bay 1: 2-Post Hydraulic Car Lift + Moving Platform + Tool Chest
            CreateBox("LiftPostL", root, new Vector3(113.4f, 1.85f, 32f), new Vector3(0.32f, 3.7f, 0.32f), _steelMat, true);
            CreateBox("LiftPostR", root, new Vector3(118.6f, 1.85f, 32f), new Vector3(0.32f, 3.7f, 0.32f), _steelMat, true);
            GameObject liftPlat = CreateBox("Bay1_LiftPlatform", root, new Vector3(116f, 0.08f, 32f), new Vector3(4.6f, 0.10f, 4.8f), _steelMat, false);
            liftPlat.name = "Bay1_LiftPlatform";
            CreateBox("ToolChest", root, new Vector3(111.2f, 0.62f, 35.5f), new Vector3(1.2f, 1.24f, 0.7f), MakeColorMat(new Color(0.76f, 0.16f, 0.16f)), true);
            CreateBox("ObdCart",   root, new Vector3(111.2f, 0.75f, 31.0f), new Vector3(0.7f, 1.50f, 0.6f), MakeColorMat(new Color(0.12f, 0.44f, 0.68f)), true);

            // Bay 2: Pressure Washer Arch & Foam Station
            CreateBox("WashArchL",   root, new Vector3(125.0f, 1.95f, 32f), new Vector3(0.26f, 3.9f, 0.26f), MakeColorMat(new Color(0.12f, 0.56f, 0.78f)), true);
            CreateBox("WashArchR",   root, new Vector3(131.0f, 1.95f, 32f), new Vector3(0.26f, 3.9f, 0.26f), MakeColorMat(new Color(0.12f, 0.56f, 0.78f)), true);
            CreateBox("WashArchTop", root, new Vector3(128.0f, 3.85f, 32f), new Vector3(6.3f,  0.26f, 0.30f), MakeColorMat(new Color(0.12f, 0.56f, 0.78f)), false);
            CreateBox("FoamUnit",    root, new Vector3(133.2f, 0.65f, 33.5f), new Vector3(0.9f, 1.30f, 0.8f), MakeColorMat(new Color(0.92f, 0.72f, 0.18f)), true);
        }

        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _concreteMat   = MakePbrMat("MAT_AutoConcrete", new Color(0.76f, 0.75f, 0.72f), 0.22f, "hamidiye_concrete_slab_albedo", new Vector2(8f, 6f), "ph_plaster_normal");
            _asphaltMat    = MakePbrMat("MAT_AutoAsphalt",  new Color(0.28f, 0.29f, 0.31f), 0.18f, "hamidiye_asphalt_albedo", new Vector2(4f, 4f), "hamidiye_asphalt_normal");
            _plasterMat    = MakePbrMat("MAT_AutoPlaster",  new Color(0.88f, 0.86f, 0.81f), 0.16f, "facade_plaster_weathered_albedo", new Vector2(5f, 2f), "ph_plaster_normal");
            _roofMat       = MakePbrMat("MAT_AutoRoof",     new Color(0.68f, 0.28f, 0.18f), 0.20f, "ph_rooftiles_albedo", new Vector2(8f, 3f), "ph_rooftiles_normal");
            _stoneMat      = MakePbrMat("MAT_AutoStone",    new Color(0.72f, 0.70f, 0.66f), 0.20f, "ph_cobblestone_albedo", new Vector2(8f, 1f), "ph_cobblestone_normal");
            _steelMat      = MakeColorMat(new Color(0.16f, 0.20f, 0.26f), smooth: 0.45f);
            _mudMat        = MakeColorMat(new Color(0.36f, 0.24f, 0.14f), smooth: 0.06f);
            _foamMat       = MakeColorMat(new Color(0.95f, 0.97f, 1.00f), smooth: 0.30f);
            _yellowLineMat = MakeColorMat(new Color(0.96f, 0.78f, 0.18f), smooth: 0.20f);
        }

        private Material MakePbrMat(string name, Color col, float smooth, string tex, Vector2 tile, string norm)
        {
            Material m = MakeColorMat(col, smooth);
            m.name = name;
            Texture2D t = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + tex);
            if (t != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", tile); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", tile); }
            }
            Texture2D n = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + norm);
            if (n != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", n);
                m.SetTextureScale("_BumpMap", tile);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.55f);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        private Material MakeColorMat(Color col, float smooth = 0.25f)
        {
            Material m = new Material(_litShader) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            _owned.Add(m);
            return m;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            if (!collider) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
