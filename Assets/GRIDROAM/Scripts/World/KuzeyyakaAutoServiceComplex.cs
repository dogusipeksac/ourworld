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

    /// <summary>Per-panel wash state. Rinsed = clean but still wet (water spots until dried).</summary>
    public enum WashZoneState { Dirty = 0, Foamed = 1, Rinsed = 2, Waxed = 3, Dried = 4 }

    /// <summary>Player-facing panel progression derived from WashZoneState + Scrubbed/Streaked: Kirli → Köpüklü → Ovulmuş → Durulanmış → Temiz.</summary>
    public enum WashPanelStage { Dirty = 0, Foamed = 1, Scrubbed = 2, Rinsed = 3, Clean = 4 }

    [Serializable]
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
        // Realistic workflow: every job is a sequence of workshop stages (strip → part → torque ...).
        public bool Electronic;      // stores a DTC → revealed by the OBD-II scan
        public bool Discovered;      // visible on the work order (mods: customer request, faults: scan / inspection)
        public int Stage;            // current stage index
        public int StageCount;
        public int PartStage;        // stage where the part is bought (OEM / aftermarket choice for repairs)
        public bool TorqueFinal;     // last stage is the torque-wrench mini-game
        public bool Aftermarket;     // fitted a cheaper non-OEM part
    }

    [Serializable]
    public sealed class CustomerServiceJob
    {
        public string CustomerName;
        public string CarModel;
        public string ComplaintTr, ComplaintEn;
        public string ComplaintFaultId;  // the fault behind the customer's symptom sentence
        public bool Verified;            // final check (test run / re-scan) passed after the repairs
        public bool Declined;            // Deniz turned the job down → customer leaves without paying
        public bool Paid;                // payout happened (guards against double payment)
        public bool HoodOpen;            // hood propped open by Deniz (stays open until the final check)
        public bool ObdConnected;        // OBD-II cable plugged in, codes not read yet
        public Color OriginalColor;
        public int BaseHp;
        public int TunedHp;
        public bool IsWashBay;
        public bool IsObdScanned;
        public bool IsInspected;     // under-car inspection done on the raised lift
        public int PerfectRepairCount;
        public float Satisfaction = 100f;   // 0..100, drives the payout multiplier and the tip
        public int StrippedBolts;
        public List<MechanicPartFault> Faults = new List<MechanicPartFault>(6);
        public WashZoneState[] WashZones;
        public string[] WashZoneNamesTr;
        public string[] WashZoneNamesEn;
        public bool[] HeavyMud;      // caked mud: needs a contact wash (mitt) before rinsing
        public bool[] Scrubbed;
        public bool[] Streaked;      // rinsed too early / not scrubbed → dirt film left
        public float[] FoamAt;       // realtime the foam went on (dwell time matters)
        public int WashPackage;      // 0 = quick exterior, 1 = in & out, 2 = full detail + ceramic
        public bool Vacuumed, GlassDone, TireShine;
        public bool Accepted;
        public bool EngineChecked;
        public int BaseWashReward;
        public float ArrivedRealtime;

        public static int ZoneScore(WashZoneState s, bool streaked) => s switch
        {
            WashZoneState.Foamed => 30,
            WashZoneState.Rinsed => streaked ? 55 : 80,
            WashZoneState.Dried  => streaked ? 62 : 92,
            WashZoneState.Waxed  => streaked ? 70 : 100,
            _                    => 0
        };

        public int GetCleanlinessPct()
        {
            if (WashZones == null || WashZones.Length == 0) return 0;
            int pts = 0;
            for (int i = 0; i < WashZones.Length; i++)
                pts += ZoneScore(WashZones[i], Streaked != null && Streaked[i]);
            return Mathf.RoundToInt(pts / (float)WashZones.Length);
        }

        public bool PackageNeedsInterior => WashPackage >= 1;
        public bool PackageNeedsDetail => WashPackage >= 2;
    }

    /// <summary>
    /// Dedicated 3D Kuzeyyaka Auto Service, Custom Tuning &amp; Hand Car Wash Complex (X: 110..136, Z: +16..+44):
    /// - Zero teleporting: real 3D customer cars physically drive in from the main road (Z=+3.5), turn into
    ///   Bay 1 (Mechanic &amp; Tuning Lift) or Bay 2 (Pressure Car Wash), park, and physically drive away when finished!
    /// - Bay 1: OBD-II diagnostics, multi-part engine/brake/suspension repairs, hydraulic lift articulation &amp; live 3D custom mods!
    /// - Bay 2: Visibly dirty 3D customer cars covered in 8 scrubbable 3D mud patches (Foam -> Rinse -> Ceramic Wax)!
    /// </summary>
    public sealed partial class KuzeyyakaAutoServiceComplex : MonoBehaviour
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
            public BoxCollider ParkedHull;
            public Transform[] Wheels;
            public Transform ModelTf;
            public readonly List<PlayerCarCustomizer.Finish> Finishes = new(10);
            public Transform Driver;
            public Transform FrontWheel;
            public Vector3 Hub;
            public float WheelTravel;
            public bool WheelOff;
            public Transform NpcRoot;
            public float Departure;
            public bool Seated;
            public int Tip;
            public TextMesh Reaction;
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
        private Material _heavyMudMat;
        private Material _streakMat;
        private Material _foamMat;
        private Material _sudsMat;
        private Material _yellowLineMat;
        private Material _customerNeon;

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
            BuildWorkshopDetails();
            BuildWaitingBenches();
            SetupWorkPoints();

            if (SaveManager.Instance != null)
            {
                pendingRestore[0] = SaveManager.Instance.Data.autoServiceMechanicJobJson;
                pendingRestore[1] = SaveManager.Instance.Data.autoServiceWashJobJson;
                SaveManager.Instance.OnBeforeSave += CaptureJobs;
            }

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
            if (SaveManager.Instance != null) SaveManager.Instance.OnBeforeSave -= CaptureJobs;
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
                UpdateVisitor(_bays[i],dt);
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

        public const float RepairLaborScale = 0.72f;

        public static int CalculateRepairPay(int laborSum, float levelBonus, float obdBonus, float satisfaction, float comeback, float reputationBonus)
        {
            float sat = 0.8f + 0.25f * satisfaction / 100f;
            return Mathf.RoundToInt(laborSum * RepairLaborScale * levelBonus * obdBonus * sat * comeback * reputationBonus);
        }

        public static int CalculateRepairTip(int pay) => Mathf.RoundToInt(pay * 0.08f);

        public static void GetMechanicLevel(out int level, out int curXp, out int nextXp)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int xp = d != null ? Mathf.Max(0, d.mechanicXp) : 0;
            level = 1; nextXp = 120;
            while (level < 10 && xp >= nextXp) { xp -= nextXp; level++; nextXp += 80; }
            curXp = level >= 10 ? nextXp : xp;
        }

        public const float LiftTopY = 1.25f;
        public static float FoamDwellSeconds(bool proCannon) => proCannon ? 1.2f : 3.0f;
        public static bool IsWashed(WashZoneState z) => z == WashZoneState.Rinsed || z == WashZoneState.Dried || z == WashZoneState.Waxed;
        public static int AftermarketCost(MechanicPartFault f) => Mathf.Max(10, Mathf.RoundToInt(f.PartCostTl * 0.45f));
        public static bool StageIsPart(MechanicPartFault f) => !f.IsFixed && f.Stage == f.PartStage;
        public static bool StageIsTorque(MechanicPartFault f) => !f.IsFixed && f.TorqueFinal && f.Stage == f.StageCount - 1;

        /// <summary>Lift fully raised (car in the air): needed for under-car work.</summary>
        public bool IsLiftUp(int bayIndex) =>
            bayIndex == 0 && _bays[0] != null && _bays[0].LiftTargetY > 0.5f && _bays[0].LiftCurrentY >= LiftTopY - 0.02f;

        public bool IsLiftDown(int bayIndex) =>
            bayIndex != 0 || (_bays[0] != null && _bays[0].LiftTargetY < 0.01f && _bays[0].LiftCurrentY <= 0.02f);

        public bool IsLiftMoving(int bayIndex) =>
            bayIndex == 0 && _bays[0] != null && _bays[0].LiftCurrentY != _bays[0].LiftTargetY;

        public bool ToggleLift(int bayIndex, out string feedback)
        {
            feedback = string.Empty;
            if (bayIndex != 0 || !HasParkedJob(0)) return false;
            BaySlot bay = _bays[0];
            bool raise = bay.LiftTargetY < 0.5f;
            bay.LiftTargetY = raise ? LiftTopY : 0f;
            GameFeelAudio.PlayUiClick();
            feedback = raise
                ? (IsEn ? "⬆ Hydraulic lift raising the car..." : "⬆ Hidrolik lift aracı kaldırıyor...")
                : (IsEn ? "⬇ Lowering the car back onto its wheels..." : "⬇ Araç tekerleklerinin üstüne indiriliyor...");
            OnServiceStateChanged?.Invoke();
            return true;
        }

        public bool RunObdScan(int bayIndex)
        {
            if (!HasParkedJob(bayIndex)) return false;
            var job = _bays[bayIndex].Job;
            if (job.IsWashBay || job.IsObdScanned) return false;
            job.IsObdScanned = true;
            job.ObdConnected = true;
            for (int i = 0; i < job.Faults.Count; i++)
            {
                MechanicPartFault f = job.Faults[i];
                if (f.Electronic) { f.Discovered = true; job.Faults[i] = f; job.Verified = false; }
            }
            GameFeelAudio.PlayUiClick();
            if (_bays[bayIndex].CarRoot != null)
                GameFeelAudio.SpawnBurst(_bays[bayIndex].CarRoot.transform.position + Vector3.up * 1.4f, new Color(0.22f, 0.86f, 0.98f), count: 10, spread: 0.5f);
            OnServiceStateChanged?.Invoke();
            return true;
        }

        /// <summary>Under-car inspection: mechanical wear (brakes, suspension) stores no DTC, you have to look.</summary>
        public bool RunUnderInspection(int bayIndex, out string feedback)
        {
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex) || bayIndex != 0) return false;
            var job = _bays[0].Job;
            if (job.IsInspected) return false;
            if (!IsLiftUp(0))
            {
                feedback = IsEn ? "Raise the lift first to look under the car!" : "Alt takımı görmek için önce lifti kaldır!";
                return false;
            }
            job.IsInspected = true;
            int found = 0;
            for (int i = 0; i < job.Faults.Count; i++)
            {
                MechanicPartFault f = job.Faults[i];
                if (!f.Discovered && !f.Electronic) { f.Discovered = true; job.Faults[i] = f; found++; job.Verified = false; }
            }
            GameFeelAudio.PlayUiClick();
            feedback = found > 0
                ? (IsEn ? $"🔦 Inspection found {found} worn part(s) — added to the work order." : $"🔦 Alt muayenede {found} aşınmış parça bulundu, iş emrine eklendi.")
                : (IsEn ? "🔦 Undercarriage looks healthy." : "🔦 Alt takım sağlam görünüyor.");
            OnServiceStateChanged?.Invoke();
            return true;
        }

        public static string[] StageNames(string id, bool en)
        {
            switch (id)
            {
                case "oil":         return en ? new[] { "Drain oil", "Filter + 5W-30", "Torque plug 25Nm" } : new[] { "Yağı Boşalt", "Filtre + 5W-30 Yağ", "Tapayı Torkla 25Nm" };
                case "brakes":      return en ? new[] { "Remove wheel & caliper", "Pads + discs", "Torque caliper 110Nm" } : new[] { "Teker & Kaliper Sök", "Balata + Disk", "Kaliper Torkla 110Nm" };
                case "plugs":       return en ? new[] { "Pull coils", "New plugs", "Torque plugs 25Nm" } : new[] { "Bobinleri Sök", "Yeni Buji", "Buji Torkla 25Nm" };
                case "battery":     return en ? new[] { "Disconnect terminals", "New battery", "Clamp terminals 8Nm" } : new[] { "Kutup Başı Sök", "Yeni Akü", "Klemens Sık 8Nm" };
                case "susp":        return en ? new[] { "Remove strut", "New shock absorber", "Torque & align" } : new[] { "Amortisörü Sök", "Yeni Amortisör", "Tork & Rot Ayarı" };
                case "turbo":       return en ? new[] { "Loosen clamps", "Hose + intercooler", "Torque clamps" } : new[] { "Kelepçeleri Sök", "Hortum + Intercooler", "Kelepçe Torkla" };
                case "mod_paint":   return en ? new[] { "Sand panels", "Primer coat", "Base colour", "Clear coat & bake" } : new[] { "Zımparala", "Astar At", "Boya At", "Vernik & Fırınla" };
                case "mod_spoiler": return en ? new[] { "Drill & measure", "Fit carbon wing", "Torque bolts" } : new[] { "Ölç & Delik Aç", "Karbon Spoiler Tak", "Cıvata Torkla" };
                case "mod_neon":    return en ? new[] { "Run wiring", "Mount LED bars", "Relay & test" } : new[] { "Kablo Tesisatı", "LED Bar Montajı", "Röle & Test" };
                case "mod_ecu":     return en ? new[] { "Baseline dyno", "Flash Stage-1 map", "Verify on dyno" } : new[] { "Dyno Ölçümü", "Stage-1 Yazılım", "Dyno Doğrulama" };
                case "mod_rims":    return en ? new[] { "Loosen lug nuts", "Mount 18\" rims", "Torque lugs 120Nm" } : new[] { "Bijonları Sök", "18\" Jant Tak", "Bijon Torkla 120Nm" };
                case "mod_lower":   return en ? new[] { "Remove springs", "Lowering springs", "Torque & align" } : new[] { "Yayları Sök", "Basık Yay Seti", "Tork & Rot Ayarı" };
                case "mod_tint":    return en ? new[] { "Clean glass", "Apply tint film", "Heat-shrink & dry" } : new[] { "Camları Temizle", "Cam Filmi Uygula", "Isıyla Kurut" };
                default:            return en ? new[] { "Work" } : new[] { "Çalış" };
            }
        }

        public static string StageLabel(MechanicPartFault f, bool en)
        {
            string[] names = StageNames(f.Id, en);
            int s = Mathf.Clamp(f.Stage, 0, names.Length - 1);
            return $"{s + 1}/{names.Length} {names[s]}";
        }

        /// <summary>
        /// Performs the current workshop stage of a job. partOption (part stage, repairs only): 0 = OEM, 1 = aftermarket.
        /// torqueT (torque stage): needle position 0..1 — sweet spot 0.37..0.63, &lt;0.18 loose, &gt;0.84 stripped bolt.
        /// </summary>
        public bool TryAdvanceStage(int bayIndex, int faultIdx, int partOption, float torqueT, out string feedback)
        {
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;
            BaySlot bay = _bays[bayIndex];
            CustomerServiceJob job = bay.Job;
            if (job.IsWashBay || faultIdx < 0 || faultIdx >= job.Faults.Count) return false;
            MechanicPartFault f = job.Faults[faultIdx];
            if (f.IsFixed || !f.Discovered) return false;
            string nm = IsEn ? f.NameEn : f.NameTr;

            if (f.NeedsLift && !IsLiftUp(bayIndex))
            {
                feedback = IsEn ? $"{nm} is under the car — raise the lift first!" : $"{nm} aracın altında, önce lifti kaldır!";
                return false;
            }
            if (IsLiftMoving(bayIndex))
            {
                feedback = IsEn ? "Wait for the lift to stop moving." : "Liftin durmasını bekle.";
                return false;
            }

            bool perfect = false;
            if (StageIsPart(f))
            {
                bool aftermarket = partOption == 1 && !f.IsTuningMod;
                int cost = aftermarket ? AftermarketCost(f) : f.PartCostTl;
                if (cost > 0 && SaveManager.Instance != null && !SaveManager.Instance.TrySpend(cost))
                {
                    feedback = IsEn ? $"Need {cost} ₺ for the part." : $"Parça için {cost} ₺ gerekiyor.";
                    return false;
                }
                f.Aftermarket = aftermarket;
                if (aftermarket) job.Satisfaction -= 6f;
                else if (!f.IsTuningMod) job.Satisfaction += 1f;
            }
            if (StageIsTorque(f))
            {
                if (torqueT < 0.18f)
                {
                    GameFeelAudio.PlayUiClick();
                    feedback = IsEn ? "🔩 Under-torqued — the bolt is still loose! Try again." : "🔩 Tork yetersiz, cıvata gevşek kaldı! Tekrar dene.";
                    return false;
                }
                if (torqueT > 0.84f)
                {
                    job.StrippedBolts++;
                    job.Satisfaction = Mathf.Clamp(job.Satisfaction - 5f, 0f, 100f);
                    int charged = SaveManager.Instance != null ? Mathf.Min(20, Mathf.Max(0, SaveManager.Instance.Data.money)) : 0;
                    if (charged > 0) SaveManager.Instance.TrySpend(charged);
                    GameFeelAudio.PlayUiClick();
                    feedback = IsEn
                        ? $"💥 Over-torqued — stripped the thread! New bolt -{charged} ₺, try again."
                        : $"💥 Fazla tork, diş yalama oldu! Yeni cıvata -{charged} ₺, tekrar dene.";
                    OnServiceStateChanged?.Invoke();
                    return false;
                }
                perfect = torqueT >= 0.37f && torqueT <= 0.63f;
            }

            int doneStage = f.Stage;
            f.Stage++;
            ApplyStageVisual(bay, job, f, doneStage);
            if (f.Stage >= f.StageCount)
            {
                f.IsFixed = true;
                f.HealthPct = 100;
                if (perfect)
                {
                    f.IsPerfectFix = true;
                    f.LaborPayTl = Mathf.RoundToInt(f.LaborPayTl * 1.25f);
                    job.PerfectRepairCount++;
                    job.Satisfaction += 2f;
                }
            }
            job.Satisfaction = Mathf.Clamp(job.Satisfaction, 0f, 100f);
            job.Faults[faultIdx] = f;
            job.Verified = false;

            Vector3 fxPos = bay.CarRoot != null ? bay.CarRoot.transform.position + Vector3.up * 1.2f : bay.BayParkPos;
            if (f.IsFixed) GameFeelAudio.PlayCoinChime(); else GameFeelAudio.PlayUiClick();
            GameFeelAudio.SpawnBurst(fxPos, perfect ? new Color(1f, 0.84f, 0.22f) : (f.IsTuningMod ? new Color(0.98f, 0.78f, 0.25f) : new Color(0.32f, 0.88f, 0.56f)), count: f.IsFixed ? 18 : 8, spread: 0.7f);

            string stageNm = StageNames(f.Id, IsEn)[Mathf.Clamp(doneStage, 0, f.StageCount - 1)];
            string perfTag = perfect ? (IsEn ? " ⚡ PERFECT TORQUE (+25% labour)" : " ⚡ KUSURSUZ TORK (+%25 işçilik)") : string.Empty;
            string partTag = f.Aftermarket && doneStage == f.PartStage ? (IsEn ? " (aftermarket part)" : " (yan sanayi parça)") : string.Empty;
            feedback = f.IsFixed
                ? (IsEn ? $"✓ Done: {nm}!{perfTag}" : $"✓ Tamamlandı: {nm}!{perfTag}")
                : (IsEn ? $"🔧 {stageNm} ✓{partTag} → next: {StageNames(f.Id, true)[f.Stage]}" : $"🔧 {stageNm} ✓{partTag} → sıradaki: {StageNames(f.Id, false)[f.Stage]}");
            OnServiceStateChanged?.Invoke();
            return true;
        }

        private void ApplyStageVisual(BaySlot bay, CustomerServiceJob job, MechanicPartFault f, int doneStage)
        {
            bool gold = OurWorldIapManager.IsOwned(OurWorldIapCatalog.AutoGoldChromeKitId);
            switch (f.Id)
            {
                case "brakes":
                case "mod_rims":
                    bay.WheelOff = doneStage == 0;
                    foreach (var other in job.Faults)
                        if (other.Id != f.Id && (other.Id == "brakes" || other.Id == "mod_rims") && other.Stage == 1)
                            bay.WheelOff = true;
                    if (f.Id == "mod_rims" && doneStage == 1)
                        PlayerCarCustomizer.Apply(bay.Finishes, PlayerCarCustomizer.Surface.Rim, gold ? new Color(.95f,.78f,.30f) : new Color(.10f,.10f,.11f), .85f,.9f);
                    break;
                case "mod_paint":
                    if (doneStage == 0) SetPaint(bay, Color.Lerp(job.OriginalColor, new Color(0.55f, 0.55f, 0.55f), 0.45f), 0.04f, 0f);
                    else if (doneStage == 1) SetPaint(bay, new Color(0.60f, 0.61f, 0.60f), 0.08f, 0f);
                    else if (doneStage == 2) SetPaint(bay, gold ? Color.Lerp(f.TargetPaintColor, new Color(0.98f, 0.80f, 0.28f), 0.35f) : f.TargetPaintColor, 0.30f, 0f);
                    else SetPaint(bay, gold ? Color.Lerp(f.TargetPaintColor, new Color(0.98f, 0.80f, 0.28f), 0.35f) : f.TargetPaintColor, 0.92f, gold ? 0.88f : 0.35f);
                    break;
                case "mod_spoiler":
                    if (doneStage == 1 && bay.SpoilerObj != null) bay.SpoilerObj.SetActive(true);
                    break;
                case "mod_neon":
                    if (doneStage == 2 && bay.UnderglowObj != null) bay.UnderglowObj.SetActive(true);
                    break;
                case "mod_ecu":
                    if (doneStage == 2) job.TunedHp = job.BaseHp + (f.IsPerfectFix ? 55 : 45);
                    break;
                case "mod_lower":
                    if (doneStage == 1 && bay.ModelTf != null) bay.ModelTf.localPosition = new Vector3(0f, -0.07f, 0f);
                    break;
                case "mod_tint":
                    if (doneStage == 1) PlayerCarCustomizer.Apply(bay.Finishes, PlayerCarCustomizer.Surface.Glass, new Color(0.04f, 0.05f, 0.07f), 0.9f, 0.2f);
                    break;
            }
        }

        private static void SetPaint(BaySlot bay, Color col, float smooth, float metallic)
        {
            PlayerCarCustomizer.Apply(bay.Finishes, PlayerCarCustomizer.Surface.Paint, col, smooth, metallic);
        }

        internal void WetPaint(bool spraying)
        {
            var bay = _bays[1];
            if (bay.Job == null) return;
            bool wet = spraying;
            foreach (var zone in bay.Job.WashZones)
                wet |= zone == WashZoneState.Foamed || zone == WashZoneState.Rinsed;
            SetPaint(bay,bay.Job.OriginalColor,wet ? .98f : .66f,.34f);
        }

        /// <summary>
        /// Hand wash tools: 0 = foam cannon (whole car), 1 = wash mitt (contact wash), 2 = pressure rinse,
        /// 3 = microfibre drying towel, 4 = ceramic wax (dry paint only).
        /// </summary>
        public bool TryWashZone(int bayIndex, int zoneIdx, int toolIndex, out string feedback) =>
            ApplyWash(bayIndex,zoneIdx,toolIndex,out feedback,foamAll:true);

        private bool ApplyWash(int bayIndex, int zoneIdx, int toolIndex, out string feedback, bool foamAll)
        {
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;
            BaySlot bay = _bays[bayIndex];
            CustomerServiceJob job = bay.Job;
            if (!job.IsWashBay || job.WashZones == null) return false;
            bool pro = SaveManager.Instance != null && SaveManager.Instance.Data.hasProWashCannon;
            bool gold = OurWorldIapManager.IsOwned(OurWorldIapCatalog.AutoGoldChromeKitId);
            float now = Time.realtimeSinceStartup;
            Vector3 carPos = bay.CarRoot != null ? bay.CarRoot.transform.position + Vector3.up * 1.25f : bay.BayParkPos;

            if (toolIndex == 0)
            {
                int foamed = 0;
                for (int i = 0; i < job.WashZones.Length; i++)
                {
                    if (!foamAll && i!=zoneIdx) continue;
                    WashZoneState z = job.WashZones[i];
                    if (z == WashZoneState.Dirty || (job.Streaked[i] && IsWashed(z)))
                    {
                        job.WashZones[i] = WashZoneState.Foamed;
                        job.Streaked[i] = false;
                        job.Scrubbed[i] = false;
                        job.FoamAt[i] = now;
                        UpdateMudPatchVisual(bay, i, job);
                        foamed++;
                    }
                }
                if (foamed == 0) { feedback = IsEn ? "No dirty panels left to foam." : "Köpüklenecek kirli bölge kalmadı."; return false; }
                GameFeelAudio.PlayUiClick();
                GameFeelAudio.SpawnBurst(carPos, gold ? Color.HSVToRGB(Random.value, 0.55f, 1f) : Color.white, count: 24, spread: 1.4f);
                feedback = IsEn
                    ? $"🫧 Snow foam on {foamed} panel(s) — let it dwell {FoamDwellSeconds(pro):0.#}s before rinsing!"
                    : $"🫧 {foamed} bölgeye köpük sıkıldı, durulamadan önce {FoamDwellSeconds(pro):0.#} sn beklet!";
                OnServiceStateChanged?.Invoke();
                return true;
            }

            if (zoneIdx < 0 || zoneIdx >= job.WashZones.Length) return false;
            WashZoneState cur = job.WashZones[zoneIdx];
            string zName = IsEn ? job.WashZoneNamesEn[zoneIdx] : job.WashZoneNamesTr[zoneIdx];
            Vector3 sprayPos = (bay.MudPatches != null && zoneIdx < bay.MudPatches.Length && bay.MudPatches[zoneIdx] != null)
                ? bay.MudPatches[zoneIdx].transform.position + Vector3.up * 0.12f : carPos;

            switch (toolIndex)
            {
                case 1: // wash mitt
                    if (cur != WashZoneState.Foamed) { feedback = IsEn ? $"Mitt works on foamed paint — foam {zName} first." : $"Eldiven köpüklü boyada çalışır, önce {zName} köpüklensin."; return false; }
                    if (job.Scrubbed[zoneIdx]) { feedback = IsEn ? $"{zName} is already scrubbed — rinse it." : $"{zName} zaten ovuldu, şimdi durula."; return false; }
                    job.Scrubbed[zoneIdx] = true;
                    UpdateMudPatchVisual(bay, zoneIdx, job);
                    GameFeelAudio.PlayUiClick();
                    GameFeelAudio.SpawnBurst(sprayPos, new Color(0.92f, 0.94f, 1f), count: 10, spread: 0.5f);
                    feedback = IsEn ? $"🧤 Contact-washed {zName}." : $"🧤 {zName} eldivenle ovuldu.";
                    break;
                case 2: // pressure rinse
                    if (cur == WashZoneState.Dirty) { feedback = IsEn ? $"Foam {zName} first — dry dirt scratches the paint!" : $"Önce köpük sık, kuru kir boyayı çizer!"; return false; }
                    if (cur != WashZoneState.Foamed) { feedback = IsEn ? $"{zName} is already rinsed." : $"{zName} zaten durulandı."; return false; }
                    if (!job.Scrubbed[zoneIdx] && !pro) { feedback = IsEn ? $"Scrub {zName} with the mitt before rinsing." : $"Durulamadan önce {zName} süngerle ov."; return false; }
                    float dwell = now - job.FoamAt[zoneIdx];
                    bool early = dwell < FoamDwellSeconds(pro);
                    bool unscrubbed = job.HeavyMud[zoneIdx] && !job.Scrubbed[zoneIdx] && !pro;
                    job.Streaked[zoneIdx] = early || unscrubbed;
                    job.WashZones[zoneIdx] = WashZoneState.Rinsed;
                    UpdateMudPatchVisual(bay, zoneIdx, job);
                    GameFeelAudio.PlayUiClick();
                    GameFeelAudio.SpawnBurst(sprayPos, new Color(0.55f, 0.90f, 1f), count: 16, spread: 0.75f);
                    feedback = job.Streaked[zoneIdx]
                        ? (early
                            ? (IsEn ? $"⚠ Rinsed {zName} too early — dirt film left. Re-foam it." : $"⚠ {zName} çok erken durulandı, kir filmi kaldı. Tekrar köpükle.")
                            : (IsEn ? $"⚠ Caked mud on {zName} needed the mitt — streaks left. Re-foam it." : $"⚠ {zName} üstündeki kuru çamur eldiven istiyordu, iz kaldı. Tekrar köpükle."))
                        : (IsEn ? $"💦 {zName} rinsed clean — dry it to avoid water spots." : $"💦 {zName} tertemiz durulandı, su lekesi kalmasın diye kurula.");
                    break;
                case 3: // drying towel
                    if (cur != WashZoneState.Rinsed) { feedback = IsEn ? $"Only wet, rinsed panels need drying." : $"Sadece durulanmış ıslak bölgeler kurulanır."; return false; }
                    if (job.Streaked[zoneIdx]) { feedback = IsEn ? $"{zName} still has a dirt film — foam it again." : $"{zName} üstünde kir izi var, tekrar köpükle."; return false; }
                    job.WashZones[zoneIdx] = WashZoneState.Dried;
                    GameFeelAudio.PlayUiClick();
                    feedback = IsEn ? $"🧽 {zName} dried — no water spots." : $"🧽 {zName} kurulandı, su lekesi yok.";
                    break;
                default: // ceramic wax
                    if (cur == WashZoneState.Rinsed) { feedback = IsEn ? $"Wax won't bond to wet paint — dry {zName} first." : $"Islak boyaya cila tutmaz, önce {zName} kurula."; return false; }
                    if (cur != WashZoneState.Dried) { feedback = IsEn ? $"Wash and dry {zName} before waxing." : $"Cila için önce {zName} yıka ve kurula."; return false; }
                    job.WashZones[zoneIdx] = WashZoneState.Waxed;
                    GameFeelAudio.PlayCoinChime();
                    GameFeelAudio.SpawnBurst(sprayPos, gold ? new Color(1f, 0.85f, 0.20f) : new Color(1f, 0.92f, 0.52f), count: 14, spread: 0.6f);
                    feedback = IsEn ? $"✨ Ceramic wax on {zName}." : $"✨ {zName} seramik cilayla parlatıldı.";
                    break;
            }
            OnServiceStateChanged?.Invoke();
            return true;
        }

        /// <summary>Package extras: 0 = interior vacuum, 1 = glass cleaning, 2 = tyre shine.</summary>
        public bool TryWashExtra(int bayIndex, int which, out string feedback)
        {
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;
            CustomerServiceJob job = _bays[bayIndex].Job;
            if (!job.IsWashBay) return false;
            if (which == 0) { if (job.Vacuumed) return false; job.Vacuumed = true; feedback = IsEn ? "🧹 Interior vacuumed & mats beaten." : "🧹 İç süpürüldü, paspaslar silkelendi."; }
            else if (which == 1) { if (job.GlassDone) return false; job.GlassDone = true; feedback = IsEn ? "🪟 Glass cleaned streak-free." : "🪟 Camlar iz bırakmadan silindi."; }
            else { if (job.TireShine) return false; job.TireShine = true; feedback = IsEn ? "🛞 Tyre shine applied." : "🛞 Lastik parlatıcı sürüldü."; }
            GameFeelAudio.PlayUiClick();
            OnServiceStateChanged?.Invoke();
            return true;
        }

        // =====================================================================
        // JOB FLOW: accept / decline, wash panel stages, final check, completion
        // =====================================================================
        public static WashPanelStage GetWashPanelStage(CustomerServiceJob job, int zone)
        {
            if (job?.WashZones == null || zone < 0 || zone >= job.WashZones.Length) return WashPanelStage.Dirty;
            WashZoneState z = job.WashZones[zone];
            if (job.Streaked[zone] && IsWashed(z)) return WashPanelStage.Dirty; // dirt film: must be re-foamed
            return z switch
            {
                WashZoneState.Foamed => job.Scrubbed[zone] ? WashPanelStage.Scrubbed : WashPanelStage.Foamed,
                WashZoneState.Rinsed => WashPanelStage.Rinsed,
                WashZoneState.Dried or WashZoneState.Waxed => WashPanelStage.Clean,
                _ => WashPanelStage.Dirty
            };
        }

        public static string WashPanelStageName(WashPanelStage stage, bool en) => stage switch
        {
            WashPanelStage.Foamed   => en ? "Foamed" : "Köpüklü",
            WashPanelStage.Scrubbed => en ? "Scrubbed" : "Ovulmuş",
            WashPanelStage.Rinsed   => en ? "Rinsed" : "Durulanmış",
            WashPanelStage.Clean    => en ? "Clean" : "Temiz",
            _                       => en ? "Dirty" : "Kirli"
        };

        /// <summary>Wash progress (0..100) computed only from the real per-panel stages.</summary>
        public static int GetWashProgressPct(CustomerServiceJob job)
        {
            if (job?.WashZones == null || job.WashZones.Length == 0) return 0;
            int sum = 0;
            for (int i = 0; i < job.WashZones.Length; i++) sum += (int)GetWashPanelStage(job, i);
            return Mathf.RoundToInt(100f * sum / (4f * job.WashZones.Length));
        }

        /// <summary>Hood clue after "open the hood and inspect": consistent with the real fault behind the complaint.</summary>
        public static string EngineInspectionClue(CustomerServiceJob job, bool en)
        {
            switch (job?.ComplaintFaultId)
            {
                case "battery": return en ? "Battery terminals are corroded and the voltage is low. Scan to confirm." : "Akü kutup başları oksitlenmiş, voltaj düşük. Taramayla doğrula.";
                case "plugs":   return en ? "Soot on a coil plug — looks like an ignition misfire. Scan to confirm." : "Bobin soketinde is var, ateşleme tekliyor gibi. Taramayla doğrula.";
                case "oil":     return en ? "Oil level is low and dark. Read the pressure code." : "Yağ seviyesi düşük ve kararmış. Basınç kodunu oku.";
                case "turbo":   return en ? "Oil mist on the turbo hose — boost leak. Scan to confirm." : "Turbo hortumunda yağ buğusu var, basınç kaçağı. Taramayla doğrula.";
                case "brakes":  return en ? "Engine bay is fine. The noise comes from the wheels — raise the lift." : "Motor bölmesi temiz. Ses tekerlekten geliyor, lifti kaldır.";
                case "susp":    return en ? "Engine bay is fine. A pull points to the suspension — raise the lift." : "Motor bölmesi temiz. Çekme alt takımı işaret ediyor, lifti kaldır.";
                default:        return en ? "No visible damage. Run an OBD-II scan." : "Gözle görülür hasar yok. OBD-II ile tara.";
            }
        }

        /// <summary>Resting hood angle: open while the job has the hood propped up.</summary>
        public float CoverRest => HasParkedJob(0) && _bays[0].Job.HoodOpen ? 1f : 0f;

        public bool OpenHood(int bayIndex, out string feedback)
        {
            feedback = string.Empty;
            if (bayIndex != 0 || !HasParkedJob(0)) return false;
            CustomerServiceJob job = _bays[0].Job;
            if (job.HoodOpen) return false;
            if (!IsLiftDown(0)) { feedback = IsEn ? "Lower the lift to reach the hood." : "Kaputa ulaşmak için lifti indir."; return false; }
            job.HoodOpen = true;
            SetCover(1f);
            GameFeelAudio.PlayUiClick();
            feedback = IsEn ? "Hood open. Inspect the engine bay." : "Kaput açıldı. Motor bölmesini incele.";
            OnServiceStateChanged?.Invoke();
            return true;
        }

        /// <summary>Visual engine-bay inspection; the clue matches the fault behind the complaint.</summary>
        public bool InspectEngineBay(int bayIndex, out string feedback)
        {
            feedback = string.Empty;
            if (bayIndex != 0 || !HasParkedJob(0)) return false;
            CustomerServiceJob job = _bays[0].Job;
            if (!job.HoodOpen) { feedback = IsEn ? "Open the hood first." : "Önce kaputu aç."; return false; }
            job.EngineChecked = true;
            feedback = EngineInspectionClue(job, IsEn);
            OnServiceStateChanged?.Invoke();
            return true;
        }

        public bool ConnectObd(int bayIndex, out string feedback)
        {
            feedback = string.Empty;
            if (bayIndex != 0 || !HasParkedJob(0)) return false;
            CustomerServiceJob job = _bays[0].Job;
            if (job.ObdConnected || job.IsObdScanned) return false;
            job.ObdConnected = true;
            GameFeelAudio.PlayUiClick();
            feedback = IsEn ? "OBD-II plugged in under the dash. Read the codes." : "OBD-II cihazı torpido altındaki sokete takıldı. Kodları oku.";
            OnServiceStateChanged?.Invoke();
            return true;
        }

        /// <summary>Reads the stored codes and names the faulty part for each one.</summary>
        public bool ReadObdCodes(int bayIndex, out string feedback)
        {
            feedback = string.Empty;
            if (bayIndex != 0 || !HasParkedJob(0)) return false;
            CustomerServiceJob job = _bays[0].Job;
            if (!job.ObdConnected) { feedback = IsEn ? "Connect the OBD-II scanner first." : "Önce OBD-II cihazını bağla."; return false; }
            if (!RunObdScan(0)) return false;
            string codes = string.Empty;
            foreach (var f in job.Faults)
                if (f.Electronic) codes += (codes.Length > 0 ? " · " : "") + f.ObdCode + " → " + (IsEn ? f.NameEn : f.NameTr);
            feedback = codes.Length == 0
                ? (IsEn ? "No stored codes. The cause is mechanical — raise the lift and inspect." : "Kayıtlı kod yok. Sebep mekanik, lifti kaldırıp alt takımı incele.")
                : "OBD-II: " + codes;
            return true;
        }

        public bool AcceptJob(int bayIndex)
        {
            if (!HasParkedJob(bayIndex)) return false;
            CustomerServiceJob job = _bays[bayIndex].Job;
            if (job.Accepted || job.Declined || job.Paid) return false;
            job.Accepted = true;
            OnServiceStateChanged?.Invoke();
            return true;
        }

        /// <summary>Turn an un-accepted job down: no payment, the customer walks back to the car and drives off.</summary>
        public bool DeclineJob(int bayIndex, out string feedback)
        {
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;
            BaySlot bay = _bays[bayIndex];
            CustomerServiceJob job = bay.Job;
            if (job.Accepted || job.Paid || job.Declined)
            {
                feedback = IsEn ? "You already took this job — finish and deliver it." : "Bu işi zaten kabul ettin, bitirip teslim et.";
                return false;
            }
            job.Declined = true;
            bay.Tip = 0;
            bay.LiftTargetY = 0f;
            bay.Departure = bay.CustomerNpc ? 4.6f : 0;
            StartCustomerDriveOut(bay);
            feedback = IsEn ? $"{job.CustomerName} will try another garage." : $"{job.CustomerName} başka bir servise gidecek.";
            OnServiceStateChanged?.Invoke();
            return true;
        }

        public static bool IsComplaintFixed(CustomerServiceJob job)
        {
            if (job == null || string.IsNullOrEmpty(job.ComplaintFaultId)) return true;
            foreach (var f in job.Faults) if (f.Id == job.ComplaintFaultId) return f.IsFixed;
            return true;
        }

        /// <summary>Final check (Kontrol): start the engine / test run after the repairs. Only passes when the complaint is really fixed.</summary>
        public bool RunFinalCheck(int bayIndex, out string feedback)
        {
            feedback = string.Empty;
            if (bayIndex != 0 || !HasParkedJob(0)) return false;
            CustomerServiceJob job = _bays[0].Job;
            if (job.Verified) { feedback = IsEn ? "Check already passed — return the keys." : "Kontrol zaten tamam, anahtarı teslim et."; return false; }
            if (!job.IsObdScanned) { feedback = IsEn ? "Scan the car with OBD-II first." : "Önce aracı OBD-II ile tara."; return false; }
            foreach (var f in job.Faults)
                if (f.Discovered && !f.IsFixed)
                {
                    feedback = IsEn ? $"Finish the work order first: {f.NameEn}." : $"Önce iş emrini bitir: {f.NameTr}.";
                    return false;
                }
            if (!IsLiftDown(0)) { feedback = IsEn ? "Lower the lift to test the car." : "Aracı test etmek için lifti indir."; return false; }
            string complaint = IsEn ? job.ComplaintEn : job.ComplaintTr;
            if (!IsComplaintFixed(job))
            {
                job.Satisfaction = Mathf.Max(0f, job.Satisfaction - 2f);
                feedback = IsEn
                    ? $"✗ Test failed: \"{complaint}\" is still there. The cause isn't on the work order — inspect underneath."
                    : $"✗ Kontrol başarısız: \"{complaint}\" hâlâ devam ediyor. Sebep iş emrinde yok, alt takımı incele.";
                OnServiceStateChanged?.Invoke();
                return false;
            }
            job.Verified = true;
            job.HoodOpen = false;
            job.ObdConnected = false;
            SetCover(0f);
            GameFeelAudio.PlayCoinChime();
            feedback = IsEn ? $"✓ Check passed: \"{complaint}\" is gone. Return the keys." : $"✓ Kontrol tamam: \"{complaint}\" sorunu giderildi. Anahtarı teslim et.";
            OnServiceStateChanged?.Invoke();
            return true;
        }

        /// <summary>Single source of truth for "can this car be handed back", used by the world prompts, the menu and delivery.</summary>
        public bool IsJobComplete(int bayIndex, out string reason)
        {
            reason = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;
            CustomerServiceJob job = _bays[bayIndex].Job;
            bool en = IsEn;
            if (job.Paid || job.Declined) { reason = en ? "This job is already closed." : "Bu iş zaten kapandı."; return false; }
            if (job.IsWashBay)
            {
                for (int i = 0; i < job.WashZones.Length; i++)
                {
                    WashPanelStage st = GetWashPanelStage(job, i);
                    if (st == WashPanelStage.Clean) continue;
                    string zn = en ? job.WashZoneNamesEn[i] : job.WashZoneNamesTr[i];
                    reason = (en ? $"Not clean yet: {zn} ({WashPanelStageName(st, true)})" : $"Henüz temiz değil: {zn} ({WashPanelStageName(st, false)})");
                    return false;
                }
                if (job.PackageNeedsInterior && !job.Vacuumed) { reason = en ? "Package: vacuum the interior." : "Paket: iç süpürme yapılmadı."; return false; }
                if (job.PackageNeedsInterior && !job.GlassDone) { reason = en ? "Package: clean the windows." : "Paket: camlar silinmedi."; return false; }
                if (job.PackageNeedsDetail && !job.TireShine) { reason = en ? "Package: shine the tyres." : "Paket: lastikler parlatılmadı."; return false; }
                if (job.PackageNeedsDetail)
                    for (int i = 0; i < job.WashZones.Length; i++)
                        if (job.WashZones[i] != WashZoneState.Waxed)
                        {
                            reason = en ? $"Package: wax {job.WashZoneNamesEn[i]}." : $"Paket: {job.WashZoneNamesTr[i]} cilalanmadı.";
                            return false;
                        }
                return true;
            }
            if (!job.IsObdScanned) { reason = en ? "Diagnose first: run the OBD-II scan." : "Önce teşhis: OBD-II taraması yap."; return false; }
            foreach (var f in job.Faults)
                if (f.Discovered && !f.IsFixed) { reason = en ? $"Work order open: {f.NameEn}." : $"İş emri açık: {f.NameTr}."; return false; }
            if (!IsComplaintFixed(job)) { reason = en ? "The customer's complaint isn't diagnosed yet." : "Müşterinin şikâyetinin sebebi henüz bulunmadı."; return false; }
            if (!IsLiftDown(0)) { reason = en ? "Lower the lift first." : "Önce lifti indir."; return false; }
            if (!job.Verified) { reason = en ? "Run the final check at the hood." : "Kaputta son kontrolü yap."; return false; }
            return true;
        }

        public bool TryDeliverCompletedCar(int bayIndex, out int earnedTl, out string feedback)
        {
            earnedTl = 0;
            feedback = string.Empty;
            if (!HasParkedJob(bayIndex)) return false;

            BaySlot bay = _bays[bayIndex];
            CustomerServiceJob job = bay.Job;
            if (job.Paid || job.Declined)
            {
                feedback = IsEn ? "This job is already closed." : "Bu iş zaten kapandı.";
                return false;
            }
            if (!IsJobComplete(bayIndex, out string missingStep))
            {
                feedback = missingStep;
                return false;
            }
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;

            GetMechanicLevel(out int mLv, out _, out _);
            float lvBonus = 1f + (mLv - 1) * 0.06f;
            bay.Tip = 0;
            string extraNote = string.Empty;

            if (!job.IsWashBay)
            {
                if (!job.IsObdScanned)
                {
                    feedback = IsEn ? "Run the OBD-II scan before handing the car back!" : "Aracı teslim etmeden önce OBD-II taraması yap!";
                    return false;
                }
                int fixedCount = 0, open = 0, hidden = 0, laborSum = 0;
                for (int i = 0; i < job.Faults.Count; i++)
                {
                    MechanicPartFault f = job.Faults[i];
                    if (f.IsFixed) { fixedCount++; laborSum += f.LaborPayTl; }
                    else if (f.Discovered) open++;
                    else hidden++;
                }
                if (open > 0)
                {
                    feedback = IsEn ? $"Finish the work order first ({open} job(s) open)!" : $"Önce iş emrini bitir ({open} iş açık)!";
                    return false;
                }
                if (!IsLiftDown(0))
                {
                    feedback = IsEn ? "Lower the lift before the customer drives off!" : "Müşteri çıkmadan önce lifti indir!";
                    return false;
                }
                float comeback = 1f;
                if (hidden > 0)
                {
                    comeback = Mathf.Max(0.4f, 1f - 0.25f * hidden);
                    job.Satisfaction -= 25f * hidden;
                    extraNote = IsEn
                        ? $" ⚠ Customer came back: {hidden} problem(s) you never inspected! (-{Mathf.RoundToInt((1f - comeback) * 100f)}%)"
                        : $" ⚠ Müşteri geri döndü: muayene etmediğin {hidden} sorun vardı! (-%{Mathf.RoundToInt((1f - comeback) * 100f)})";
                }
                job.Satisfaction = Mathf.Clamp(job.Satisfaction, 0f, 100f);
                float obdBonus = (d != null && d.hasProObdScanner) ? 1.15f : 1.0f;
                earnedTl = CalculateRepairPay(laborSum, lvBonus, obdBonus, job.Satisfaction, comeback, NeighborhoodReputation.GetJobRewardMultiplier());
                if (job.Satisfaction >= 90f && hidden == 0)
                {
                    int tip = CalculateRepairTip(earnedTl);
                    bay.Tip = tip;
                    earnedTl += tip;
                    extraNote += IsEn ? $" 💝 Tip +{tip} ₺" : $" 💝 Bahşiş +{tip} ₺";
                }
                if (d != null)
                {
                    d.totalServiceCarsCompleted++;
                    d.totalCarsRepaired++;
                    d.mechanicXp += 45 + fixedCount * 10 + job.PerfectRepairCount * 5;
                }
            }
            else
            {
                int washed = 0, waxed = 0, wet = 0;
                for (int i = 0; i < job.WashZones.Length; i++)
                {
                    if (IsWashed(job.WashZones[i])) washed++;
                    if (job.WashZones[i] == WashZoneState.Waxed) waxed++;
                    if (job.WashZones[i] == WashZoneState.Rinsed) wet++;
                }
                if (washed < job.WashZones.Length)
                {
                    feedback = IsEn
                        ? $"Wash & rinse every panel first ({washed}/{job.WashZones.Length})!"
                        : $"Teslimden önce tüm bölgeleri yıka & durula ({washed}/{job.WashZones.Length})!";
                    return false;
                }
                float quality = job.GetCleanlinessPct() / 100f;
                float pack = 1f;
                int missing = 0;
                if (job.PackageNeedsInterior) { if (!job.Vacuumed) missing++; if (!job.GlassDone) missing++; }
                if (job.PackageNeedsDetail) { if (!job.TireShine) missing++; pack -= 0.03f * (job.WashZones.Length - waxed); }
                pack -= 0.15f * missing;
                int extraTip = 0;
                if (!job.PackageNeedsInterior) { if (job.Vacuumed) extraTip += 12; if (job.GlassDone) extraTip += 12; }
                if (!job.PackageNeedsDetail && job.TireShine) extraTip += 12;
                job.Satisfaction = Mathf.Clamp(job.Satisfaction - missing * 12f - wet * 2f, 0f, 100f);
                float sat = 0.8f + 0.25f * job.Satisfaction / 100f;
                earnedTl = Mathf.RoundToInt(job.BaseWashReward * (0.45f + 0.55f * quality) * Mathf.Max(0.4f, pack) * lvBonus * sat * NeighborhoodReputation.GetJobRewardMultiplier()) + extraTip;
                if (missing > 0) extraNote += IsEn ? $" ⚠ {missing} package item(s) skipped!" : $" ⚠ Paketteki {missing} hizmet yapılmadı!";
                if (wet > 0) extraNote += IsEn ? $" 💧 {wet} panel(s) left with water spots." : $" 💧 {wet} bölgede su lekesi kaldı.";
                bay.Tip = extraTip;
                if (extraTip > 0) extraNote += IsEn ? $" 💝 Extras tip +{extraTip} ₺" : $" 💝 Ekstra hizmet bahşişi +{extraTip} ₺";
                if (d != null)
                {
                    d.totalCarsHandWashed++;
                    d.totalCarWashes++;
                    d.mechanicXp += 22 + job.WashPackage * 10 + (waxed == job.WashZones.Length ? 10 : 0);
                }
            }

            earnedTl = Mathf.Max(0, earnedTl);
            job.Paid = true;
            job.Accepted = true;
            earnedTl = CareerSystem.Pay(CareerSystem.Garage, earnedTl);
            if (d != null) d.mechanicTotalRevenue += earnedTl;
            NeighborhoodReputation.AddReputation(job.Satisfaction >= 70f ? 10 : 3, job.IsWashBay ? (IsEn ? "Pro Car Wash" : "Oto Yıkama") : (IsEn ? "Auto Mechanic" : "Oto Tamir & Modifiye"));
            SaveManager.Instance?.Save();

            bay.LiftTargetY = 0f;
            job.HoodOpen = false;
            if (!job.IsWashBay) SetCover(0f);
            bay.Departure = bay.CustomerNpc ? 4.6f : 0;
            StartCustomerDriveOut(bay);

            GameFeelAudio.PlayMilestoneFanfare();
            int satPct = Mathf.RoundToInt(job.Satisfaction);
            feedback = IsEn
                ? $"🚗 {job.CustomerName} paid +{earnedTl} ₺ (satisfaction {satPct}%).{extraNote}"
                : $"🚗 {job.CustomerName} +{earnedTl} ₺ ödedi (memnuniyet %{satPct}).{extraNote}";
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

            _bays[0].Trigger = CreateBayTrigger("Bay1_RepairTrigger", Bay1Pos + new Vector3(-4.0f, 0f, 3.6f),
                "kuzeyyaka_service_bay1", "Servis defteri · Aracım", "Workshop book · My car");
            _bays[1].Trigger = CreateBayTrigger("Bay2_WashTrigger",   Bay2Pos + new Vector3(4.35f, 0f, 4.9f),
                "kuzeyyaka_service_bay2", "Yıkama defteri", "Wash book");
        }

        private InteractableTrigger CreateBayTrigger(string name, Vector3 pos, string id, string tr, string en)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            InteractableTrigger t = go.AddComponent<InteractableTrigger>();
            t.Configure(InteractableKind.InspectObject, id, "ui.btn.talk", 1.35f);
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
            else StartPoint(trig);
        }

        private void UpdateBay(BaySlot bay, float dt)
        {
            if (bay == null) return;

            if (bay.FrontWheel && bay.State == ServiceBayState.ParkedWaiting)
            {
                float end = bay.WheelOff ? 1 : 0;
                if (bay.WheelTravel != end || bay.WheelOff)
                {
                    bay.WheelTravel = Mathf.MoveTowards(bay.WheelTravel,end,dt*1.65f);
                    float p = bay.WheelTravel;
                    Vector3 unseated = bay.Hub + Vector3.left*.48f;
                    Vector3 rest = Bay1Pos + new Vector3(-1.81f,.45f,2.52f);
                    Vector3 parked = bay.FrontWheel.parent.InverseTransformPoint(rest);
                    bay.FrontWheel.localPosition = Vector3.Lerp(
                        Vector3.Lerp(bay.Hub,unseated,Mathf.SmoothStep(0,1,p/.35f)),
                        parked,Mathf.SmoothStep(0,1,(p-.35f)/.65f));
                }
            }

            // Smooth hydraulic lift vertical articulation (Bay 1)
            if (bay.LiftPlatform != null)
            {
                DrivePump(bay,dt);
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

            if (bay.State == ServiceBayState.ParkedWaiting && bay.Job != null &&
                Time.realtimeSinceStartup - bay.Job.ArrivedRealtime > (bay.IsWashBay ? 120f : 210f))
            {
                bay.Job.Satisfaction = Mathf.Max(40f, bay.Job.Satisfaction - dt * 0.2f);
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
                if (bay.State == ServiceBayState.DrivingOut && (bay.LiftCurrentY > 0f || bay.Departure > 0f)) return;

                if (bay.State == ServiceBayState.DrivingOut && bay.ParkedHull && bay.ParkedHull.enabled)
                    bay.ParkedHull.enabled = false;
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
            if (bay.CustomerNpc != null) Destroy(bay.NpcRoot.gameObject);

            if (bay.IsWashBay) Array.Clear(selectedArea,0,selectedArea.Length);
            bay.WheelOff = false;
            bay.WheelTravel = 0;
            if (!bay.IsWashBay) SetCover(0f);
            bay.Tip = 0;
            bay.Departure = 0;
            CustomerServiceJob restored = TakeRestoredJob(bay.IsWashBay ? 1 : 0);
            bay.Job = restored ?? GenerateCustomerJob(bay.IsWashBay);
            bay.CarRoot = BuildCustomer3DCar(bay, bay.Job);
            if (restored != null)
            {
                // Saved job in progress: the car is already in the bay, Deniz continues where he left off.
                bay.CarRoot.transform.position = new Vector3(bay.BayParkPos.x, 0.04f, bay.BayParkPos.z);
                bay.Waypoints = null;
                bay.State = ServiceBayState.DrivingIn;
                FinishCarDrivePhase(bay);
                ReapplyJobVisuals(bay);
                return;
            }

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
                if (bay.Job != null) bay.Job.ArrivedRealtime = Time.realtimeSinceStartup;
                if (bay.CarRoot != null)
                {
                    bay.CarRoot.transform.position = new Vector3(bay.BayParkPos.x, 0.04f, bay.BayParkPos.z);
                    bay.CarRoot.transform.rotation = Quaternion.identity;
                    // A single walk-around hull prevents mirrors, moving wheels and foam from trapping Deniz.
                    bay.ParkedHull = bay.CarRoot.AddComponent<BoxCollider>();
                    bay.ParkedHull.size = new Vector3(1.90f,1.36f,4.36f);
                    bay.ParkedHull.center = new Vector3(0,.81f,0);
                }
                // Spawn customer NPC standing beside their parked car!
                ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
                if (template != null)
                {
                    if (bay.Driver) bay.Driver.gameObject.SetActive(false);
                    Vector3 npcPos = bay.BayParkPos + new Vector3(-.72f,.06f,.36f);
                    GameObject npcGo = new GameObject(bay.IsWashBay ? "WashCustomerNPC" : "MechanicCustomerNPC");
                    npcGo.transform.SetParent(transform, false);
                    bay.NpcRoot = npcGo.transform;
                    bay.Seated = false;
                    npcGo.transform.position = npcPos;
                    npcGo.transform.rotation = Quaternion.Euler(0f, bay.IsWashBay ? -70f : 70f, 0f);
                    bay.CustomerNpc = ProceduralHumanoid.CloneVisible(template, npcGo.transform);
                    if (bay.CustomerNpc != null)
                    {
                        bay.CustomerNpc.SetAutoRandomWave(false);
                        bay.CustomerNpc.SetLocomotion(0,true,0);
                        bay.CustomerNpc.transform.localPosition = Vector3.zero;
                        bay.CustomerNpc.transform.localRotation = Quaternion.identity;
                    }
                }
                OnServiceStateChanged?.Invoke();
            }
            else if (bay.State == ServiceBayState.DrivingOut)
            {
                if (bay.CarRoot != null) { Destroy(bay.CarRoot); bay.CarRoot = null; }
                if (bay.CustomerNpc != null) { Destroy(bay.NpcRoot.gameObject); bay.CustomerNpc = null; }
                bay.Job = null;
                bay.State = ServiceBayState.Cooldown;
                bay.StateTimer = 4.0f;
                OnServiceStateChanged?.Invoke();
            }
        }

        // =====================================================================
        // SAVE / LOAD OF THE JOBS IN PROGRESS
        // =====================================================================
        private readonly string[] pendingRestore = new string[2];

        private string SnapshotJob(int bayIndex)
        {
            if (!string.IsNullOrEmpty(pendingRestore[bayIndex])) return pendingRestore[bayIndex]; // not spawned yet: keep it
            if (!HasParkedJob(bayIndex)) return string.Empty;
            CustomerServiceJob job = _bays[bayIndex].Job;
            return job.Paid || job.Declined ? string.Empty : JsonUtility.ToJson(job);
        }

        /// <summary>Simulates a save/load cycle for one bay (bot playtest): the parked car is removed and respawned from JSON.</summary>
        public bool ReloadSavedJob(int bayIndex, string json)
        {
            if (bayIndex < 0 || bayIndex > 1 || _bays[bayIndex] == null || string.IsNullOrEmpty(json)) return false;
            BaySlot bay = _bays[bayIndex];
            if (bay.CarRoot != null) { Destroy(bay.CarRoot); bay.CarRoot = null; }
            if (bay.CustomerNpc != null) { Destroy(bay.NpcRoot.gameObject); bay.CustomerNpc = null; }
            bay.Job = null;
            bay.LiftTargetY = bay.LiftCurrentY = 0f;
            liftPhase = 0f;
            if (pump != null && pump.isPlaying) pump.Stop();
            if (chassis != null) chassis.gameObject.SetActive(false);
            pendingRestore[bayIndex] = json;
            bay.State = ServiceBayState.Cooldown;
            bay.StateTimer = 0f;
            OnServiceStateChanged?.Invoke();
            return true;
        }

        public void CaptureJobs(SaveData d)
        {
            if (d == null || _bays[0] == null) return;
            d.autoServiceMechanicJobJson = SnapshotJob(0);
            d.autoServiceWashJobJson = SnapshotJob(1);
        }

        private CustomerServiceJob TakeRestoredJob(int bayIndex)
        {
            string json = pendingRestore[bayIndex];
            pendingRestore[bayIndex] = null;
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                CustomerServiceJob job = JsonUtility.FromJson<CustomerServiceJob>(json);
                if (job == null || job.IsWashBay != (bayIndex == 1) || job.Paid || job.Declined) return null;
                if (job.IsWashBay)
                {
                    int n = WashZonesTr.Length;
                    if (job.WashZones == null || job.WashZones.Length != n || job.HeavyMud == null || job.HeavyMud.Length != n ||
                        job.Scrubbed == null || job.Scrubbed.Length != n || job.Streaked == null || job.Streaked.Length != n) return null;
                    job.WashZoneNamesTr = WashZonesTr;
                    job.WashZoneNamesEn = WashZonesEn;
                    // Foam timers are realtime-based: a reloaded foamed panel has had plenty of time to dwell.
                    job.FoamAt = new float[n];
                    for (int i = 0; i < n; i++) job.FoamAt[i] = -1000f;
                }
                else if (job.Faults == null || job.Faults.Count == 0) return null;
                return job;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AutoService] Could not restore saved job: " + e.Message);
                return null;
            }
        }

        private void ReapplyJobVisuals(BaySlot bay)
        {
            CustomerServiceJob job = bay.Job;
            if (job.IsWashBay)
            {
                for (int i = 0; i < job.WashZones.Length; i++) UpdateMudPatchVisual(bay, i, job);
                WetPaint(false);
                return;
            }
            for (int i = 0; i < job.Faults.Count; i++)
            {
                MechanicPartFault f = job.Faults[i];
                for (int s = 0; s < f.Stage && s < f.StageCount; s++) ApplyStageVisual(bay, job, f, s);
            }
            SetCover(CoverRest);
        }

        // =====================================================================
        // JOB GENERATOR & 3D CUSTOMER CAR + MUD PATCHES
        // =====================================================================
        private static readonly string[] PackageNamesTr = { "Hızlı Dış Yıkama", "İç-Dış Yıkama", "Detaylı Bakım + Seramik" };
        private static readonly string[] PackageNamesEn = { "Quick Exterior", "In & Out Wash", "Full Detail + Ceramic" };
        public static string PackageName(int pkg, bool en) => (en ? PackageNamesEn : PackageNamesTr)[Mathf.Clamp(pkg, 0, 2)];

        private static MechanicPartFault MakeFault(string id, string code, string tr, string en, string symTr, string symEn,
            int partCost, int labor, bool needsLift, bool electronic, bool isMod, int partStage = 1, bool torqueFinal = true)
        {
            return new MechanicPartFault
            {
                Id = id, ObdCode = code, NameTr = tr, NameEn = en, SymptomTr = symTr, SymptomEn = symEn,
                HealthPct = isMod ? 0 : Random.Range(8, 32), PartCostTl = partCost, LaborPayTl = labor,
                NeedsLift = needsLift, Electronic = electronic, IsTuningMod = isMod, Discovered = isMod,
                Stage = 0, StageCount = StageNames(id, false).Length, PartStage = partStage, TorqueFinal = torqueFinal
            };
        }

        /// <summary>Repair faults with the customer's symptom sentence; the complaint is always one of these real faults.</summary>
        public static List<MechanicPartFault> BuildRepairFaultPool()
        {
            // Electronic faults store a DTC (OBD-II scan); wear parts under the car only show up on the lift.
            return new List<MechanicPartFault>
            {
                MakeFault("oil",     "P0524", "Motor Yağı & Filtre",        "Engine Oil & Filter",  "Göstergede yağ lambası yanıp sönüyor",          "The oil warning light keeps flickering on the dash",        45,  145, true,  true,  false),
                MakeFault("brakes",  "",      "Ön Fren Balata & Disk",      "Front Brake Pads & Discs", "Frene basınca garip bir ses geliyor",    "There's a strange noise when I press the brake",       65,  190, true,  false, false),
                MakeFault("plugs",   "P0301", "Buji & Ateşleme Bobini",     "Spark Plugs & Coils",  "Motor çalışırken tuhaf bir ses duyuyorum, rölantide tekliyor",           "I hear an odd noise while the engine runs, it stumbles at idle",        55,  170, false, true,  false),
                MakeFault("battery", "P0562", "12V Akü",                    "12V Battery",          "Sabahları araba çok zor çalışıyor",          "The car is really hard to start in the mornings", 75, 200, false, true,  false),
                MakeFault("susp",    "",      "Amortisör & Rot Ayarı",      "Shock Absorber & Alignment", "Direksiyon sağa doğru çekiyor", "The steering pulls to the right",        85,  235, true,  false, false),
                MakeFault("turbo",   "P0299", "Turbo Hortumu & Intercooler","Turbo Hose & Intercooler", "Yokuş çıkarken araba hiç çekmiyor",     "The car has no power going uphill",          110, 290, false, true,  false)
            };
        }

        private CustomerServiceJob GenerateCustomerJob(bool isWashBay)
        {
            var job = new CustomerServiceJob
            {
                CustomerName = CustomerNames[Random.Range(0, CustomerNames.Length)],
                CarModel = CarModels[Random.Range(0, CarModels.Length)],
                OriginalColor = CarPalette[Random.Range(0, CarPalette.Length)],
                IsWashBay = isWashBay,
                ArrivedRealtime = Time.realtimeSinceStartup
            };
            GetMechanicLevel(out int mLv, out _, out _);

            if (isWashBay)
            {
                int n = WashZonesTr.Length;
                job.WashZones = new WashZoneState[n];
                job.WashZoneNamesTr = WashZonesTr;
                job.WashZoneNamesEn = WashZonesEn;
                job.HeavyMud = new bool[n];
                job.Scrubbed = new bool[n];
                job.Streaked = new bool[n];
                job.FoamAt = new float[n];
                int heavy = Random.Range(2, 5);
                for (int k = 0; k < heavy; k++) job.HeavyMud[Random.Range(0, n)] = true;
                job.HeavyMud[7] = Random.value < 0.7f; // rims & skirts are almost always caked
                float r = Random.value;
                job.WashPackage = r < 0.40f ? 0 : (r < 0.78f || mLv < 2 ? 1 : 2);
                job.BaseWashReward = job.WashPackage switch
                {
                    0 => Random.Range(140, 190),
                    1 => Random.Range(220, 290),
                    _ => Random.Range(340, 440)
                };
                return job;
            }

            job.BaseHp = Random.Range(115, 195);
            job.TunedHp = job.BaseHp;
            bool hasDyno = SaveManager.Instance != null && SaveManager.Instance.Data.hasDynoTuningBench;

            var pool = BuildRepairFaultPool();

            int faultCount = mLv >= 3 ? Random.Range(2, 5) : Random.Range(2, 4);
            for (int i = 0; i < faultCount && pool.Count > 0; i++)
            {
                int pick = Random.Range(0, pool.Count);
                job.Faults.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            MechanicPartFault complaint = job.Faults[Random.Range(0, job.Faults.Count)];
            job.ComplaintTr = complaint.SymptomTr;
            job.ComplaintEn = complaint.SymptomEn;
            job.ComplaintFaultId = complaint.Id;

            if (Random.value < (hasDyno ? 0.85f : 0.6f))
            {
                int roll = Random.Range(0, hasDyno ? 7 : 6);
                MechanicPartFault mod;
                switch (roll)
                {
                    case 0:
                        mod = MakeFault("mod_paint", "MOD-01", "🎨 Metalik Boya", "🎨 Metallic Respray", "Fırın boya + vernik", "Booth paint + clear coat", 90, 320, false, false, true, partStage: 2, torqueFinal: false);
                        Color c;
                        do { c = CarPalette[Random.Range(0, CarPalette.Length)]; } while (c == job.OriginalColor);
                        mod.TargetPaintColor = c;
                        break;
                    case 1: mod = MakeFault("mod_spoiler", "MOD-02", "🏎️ Karbon Spoiler", "🏎️ Carbon Rear Wing", "Arka downforce", "Rear downforce", 110, 325, false, false, true); break;
                    case 2: mod = MakeFault("mod_neon", "MOD-03", "💡 Alt Neon LED", "💡 Underglow LED Kit", "Gece neon ışık", "Night underglow", 95, 300, true, false, true, torqueFinal: false); break;
                    case 3: mod = MakeFault("mod_rims", "MOD-04", "🛞 18\" Spor Jant", "🛞 18\" Sport Rims", "Mat siyah jant + lastik", "Matte black rims + tyres", 160, 280, true, false, true); break;
                    case 4: mod = MakeFault("mod_lower", "MOD-05", "⬇ Basık Süspansiyon (-35mm)", "⬇ Lowering Springs (-35mm)", "Daha basık duruş", "Lower stance", 130, 310, true, false, true); break;
                    case 5: mod = MakeFault("mod_tint", "MOD-06", "🕶 Cam Filmi (%35)", "🕶 Window Tint (35%)", "Yasal koyulukta film", "Legal-limit tint", 70, 240, false, false, true, torqueFinal: false); break;
                    default:
                        mod = MakeFault("mod_ecu", "DYNO-1", "🔥 Stage-1 ECU (+45 HP)", "🔥 Stage-1 ECU (+45 HP)", $"{job.BaseHp} HP → {job.BaseHp + 45} HP", $"{job.BaseHp} HP → {job.BaseHp + 45} HP", 140, 470, false, false, true, torqueFinal: false);
                        break;
                }
                job.Faults.Add(mod);
            }
            return job;
        }

        private GameObject BuildCustomer3DCar(BaySlot bay, CustomerServiceJob job)
        {
            Color bodyCol = job.OriginalColor;
            bool addMudPatches = bay.IsWashBay;
            GameObject root = new GameObject(bay.IsWashBay ? "CustomerCar_Wash" : "CustomerCar_Mechanic");
            root.transform.SetParent(transform, false);

            GameObject model = OurWorldModelLibrary.InstantiateModel("OW_SedanCar", root.transform, Vector3.zero, Quaternion.identity, Vector3.one);
            if (model == null)
            {
                model = InstantiateRealCarVisualClone(root.transform);
            }

            var wheels = new List<Transform>(4);
            bay.ModelTf = model != null ? model.transform : null;
            if (model != null)
            {
                foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("WheelVisual_",StringComparison.Ordinal) || t.name.StartsWith("TrafficWheel_",StringComparison.Ordinal)) wheels.Add(t);
                    if (!bay.IsWashBay && (t.name == "WheelVisual_FL" || t.name == "TrafficWheel_FL"))
                    {
                        bay.FrontWheel = t;
                        bay.Hub = t.localPosition;
                    }
                    if (t.name == "SeatedDriverRoot") bay.Driver = t;
                }
                if (bay.Driver) bay.Driver.gameObject.SetActive(true);
            }
            else
            {
                GameObject body = CreateBox("Body", root.transform, new Vector3(0f, 0.72f, 0f), new Vector3(1.85f, 0.75f, 4.35f), MakeColorMat(bodyCol), false);
                CreateBox("Cabin", root.transform, new Vector3(0f, 1.32f, -0.15f), new Vector3(1.62f, 0.56f, 2.10f), MakeColorMat(new Color(0.14f, 0.18f, 0.24f)), false);
                body.GetComponent<MeshRenderer>().sharedMaterial.name = "Body";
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
            Material neonMat = _customerNeon;
            CreateBox("NeonL", underglow.transform, new Vector3(-0.88f, 0.16f, 0f), new Vector3(0.08f, 0.05f, 3.1f), neonMat, false);
            CreateBox("NeonR", underglow.transform, new Vector3( 0.88f, 0.16f, 0f), new Vector3(0.08f, 0.05f, 3.1f), neonMat, false);
            CreateBox("NeonF", underglow.transform, new Vector3( 0f,    0.16f, 1.85f), new Vector3(1.5f, 0.05f, 0.08f), neonMat, false);
            CreateBox("NeonB", underglow.transform, new Vector3( 0f,    0.16f,-1.85f), new Vector3(1.5f, 0.05f, 0.08f), neonMat, false);
            underglow.SetActive(false);
            bay.UnderglowObj = underglow;

            PlayerCarCustomizer.Collect(root,bay.Finishes);
            SetPaint(bay,bodyCol,.66f,.34f);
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
                    bool heavy = job.HeavyMud != null && i < job.HeavyMud.Length && job.HeavyMud[i];
                    Vector3 sc = heavy ? patchScale[i] + new Vector3(0.02f, 0.02f, 0.02f) : patchScale[i];
                    bay.MudPatches[i] = CreateBox($"MudPatch_{i}", root.transform, patchPos[i], sc, heavy ? _heavyMudMat : _mudMat, collider: false);
                }
            }
            return root;
        }

        private void UpdateMudPatchVisual(BaySlot bay, int zoneIdx, CustomerServiceJob job)
        {
            if (bay.MudPatches == null || zoneIdx < 0 || zoneIdx >= bay.MudPatches.Length) return;
            GameObject patch = bay.MudPatches[zoneIdx];
            if (patch == null) return;
            WashZoneState state = job.WashZones[zoneIdx];
            MeshRenderer mr = patch.GetComponent<MeshRenderer>();
            if (state == WashZoneState.Foamed)
            {
                patch.SetActive(true);
                mr.sharedMaterial = job.Scrubbed[zoneIdx] ? _sudsMat : _foamMat;
            }
            else if (IsWashed(state) && job.Streaked[zoneIdx])
            {
                patch.SetActive(true);
                mr.sharedMaterial = _streakMat;
            }
            else if (IsWashed(state))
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

            // Bay 1: Realistic 2-Post Hydraulic Car Lift + Moving Carriage/Runways + Detailed Workshop Equipment
            BuildRealisticTwoPostLift(root);
            BuildMechanicToolChest(root, new Vector3(111.1f, 0.06f, 35.6f));
            BuildObdDiagnosticCart(root, new Vector3(111.1f, 0.06f, 31.1f));
            BuildWorkshopBackWallProps(root);
            BuildOverheadShopLights(root);

            // Bay 2: Realistic Pressure Washer Gantry, Foam Station & Floor Drain
            BuildRealisticWashBay(root);
        }

        /// <summary>Render-only copy of a town car for other sites.</summary>
        public static GameObject CreateCustomerCar(Transform parent) => InstantiateRealCarVisualClone(parent);

        private static GameObject InstantiateRealCarVisualClone(Transform parent)
        {
            GameObject source = null;
            if (AmbientTrafficManager.Instance != null)
            {
                source = AmbientTrafficManager.Instance.DrivableCarPrefab != null
                    ? AmbientTrafficManager.Instance.DrivableCarPrefab
                    : AmbientTrafficManager.Instance.TrafficVehiclePrefab;
            }
            if (source == null && PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan != null)
            {
                source = PlayerModeController.Instance.PlayerSedan.gameObject;
            }
            if (source == null) return null;

            // Only copy the render hierarchy. No controller Awake, physics or audio side effects.
            GameObject clone = new GameObject("CustomerSedanModel");
            clone.transform.SetParent(parent,false);
            CopyCarVisuals(source.transform,clone.transform);
            return clone;
        }

        private static void CopyCarVisuals(Transform source, Transform target)
        {
            if (source.TryGetComponent<MeshFilter>(out var filter) && source.TryGetComponent<MeshRenderer>(out var renderer))
            {
                target.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                MeshRenderer copy = target.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.enabled = renderer.enabled;
            }
            for (int i=0;i<source.childCount;i++)
            {
                Transform child = source.GetChild(i);
                if (child.name is "PlayerCustomUnderglow" or "WheelColliders" or "DirtSkin") continue;
                var node = new GameObject(child.name).transform;
                node.SetParent(target,false);
                node.SetLocalPositionAndRotation(child.localPosition,child.localRotation);
                node.localScale = child.localScale;
                node.gameObject.SetActive(child.gameObject.activeSelf);
                CopyCarVisuals(child,node);
            }
        }

        private void BuildRealisticTwoPostLift(Transform root)
        {
            Material liftBlue = MakeColorMat(new Color(0.11f, 0.28f, 0.52f), smooth: 0.55f);
            Material liftDark = MakeColorMat(new Color(0.12f, 0.14f, 0.18f), smooth: 0.42f);
            Material chrome   = MakeColorMat(new Color(0.80f, 0.83f, 0.88f), smooth: 0.88f);
            Material rubber   = MakeColorMat(new Color(0.08f, 0.08f, 0.09f), smooth: 0.12f);
            Material hazardY  = _yellowLineMat;
            Material ctrlOrg  = MakeColorMat(new Color(0.92f, 0.44f, 0.10f), smooth: 0.45f);

            float[] postXs = { 113.35f, 118.65f };
            for (int i = 0; i < 2; i++)
            {
                float px = postXs[i];
                string s = i == 0 ? "L" : "R";
                // Bolted floor baseplate + 4 anchor bolts
                CreateBox($"LiftBase_{s}", root, new Vector3(px, 0.09f, 32f), new Vector3(0.76f, 0.08f, 0.78f), liftDark, true);
                CreateBox($"LiftPostMain_{s}", root, new Vector3(px, 1.98f, 32f), new Vector3(0.32f, 3.76f, 0.36f), liftBlue, true);
                CreateBox($"LiftPostFlangeF_{s}", root, new Vector3(px, 1.98f, 32.20f), new Vector3(0.42f, 3.70f, 0.06f), liftDark, false);
                CreateBox($"LiftPostFlangeB_{s}", root, new Vector3(px, 1.98f, 31.80f), new Vector3(0.42f, 3.70f, 0.06f), liftDark, false);
                CreateBox($"LiftPostCap_{s}", root, new Vector3(px, 3.88f, 32f), new Vector3(0.48f, 0.12f, 0.48f), liftDark, false);
                // Yellow safety hazard collar at knee height
                CreateBox($"LiftSafetyStripe_{s}", root, new Vector3(px, 0.46f, 32f), new Vector3(0.38f, 0.18f, 0.42f), hazardY, false);
            }

            // Overhead hydraulic gantry crossbar + caution bar
            CreateBox("LiftOverheadBeam", root, new Vector3(116f, 3.84f, 32f), new Vector3(5.68f, 0.24f, 0.30f), liftBlue, false);
            CreateBox("LiftOverheadCaution", root, new Vector3(116f, 3.68f, 32f), new Vector3(5.10f, 0.08f, 0.18f), hazardY, false);

            // Hydraulic motor pump + oil cylinder + orange control box on left post
            CreateCylinder("LiftPumpMotor", root, new Vector3(112.92f, 1.62f, 32.02f), new Vector3(0.24f, 0.36f, 0.24f), liftDark);
            CreateCylinder("LiftOilTank", root, new Vector3(112.92f, 1.08f, 32.02f), new Vector3(0.20f, 0.34f, 0.20f), chrome);
            CreateBox("LiftControlBox", root, new Vector3(113.06f, 1.44f, 31.66f), new Vector3(0.22f, 0.34f, 0.16f), ctrlOrg, false);

            // Moving Lift Carriage & Dual Runways (MUST remain named "Bay1_LiftPlatform" for lift animation!)
            GameObject liftPlat = new GameObject("Bay1_LiftPlatform");
            liftPlat.transform.SetParent(root, false);
            liftPlat.transform.localPosition = new Vector3(116f, 0.08f, 32f);

            // Side sliding carriages hugging both posts
            CreateBox("CarriageL", liftPlat.transform, new Vector3(-2.60f, 0.34f, 0f), new Vector3(0.44f, 0.68f, 0.48f), liftDark, false);
            CreateBox("CarriageR", liftPlat.transform, new Vector3( 2.60f, 0.34f, 0f), new Vector3(0.44f, 0.68f, 0.48f), liftDark, false);

            // 4 telescoping yellow swing arms + rubber lifting pads
            Vector3[] armDirs =
            {
                new Vector3(-1.72f, 0.08f,  0.95f),
                new Vector3(-1.72f, 0.08f, -0.95f),
                new Vector3( 1.72f, 0.08f,  0.95f),
                new Vector3( 1.72f, 0.08f, -0.95f),
            };
            float[] armYaws = { 28f, -28f, -28f, 28f };
            for (int i = 0; i < 4; i++)
            {
                CreateBox($"LiftArm_{i}", liftPlat.transform, armDirs[i], new Vector3(1.65f, 0.10f, 0.14f), hazardY, false, Quaternion.Euler(0f, armYaws[i], 0f));
                Vector3 padPos = new Vector3(armDirs[i].x * 0.56f, 0.16f, armDirs[i].z * 1.48f);
                CreateBox($"LiftPad_{i}", liftPlat.transform, padPos, new Vector3(0.28f, 0.08f, 0.28f), rubber, false);
            }

            // Dual treaded steel drive-on runways with yellow edge rails
            CreateBox("RunwayL", liftPlat.transform, new Vector3(-0.92f, 0.02f, 0f), new Vector3(0.68f, 0.08f, 4.45f), liftDark, false);
            CreateBox("RunwayR", liftPlat.transform, new Vector3( 0.92f, 0.02f, 0f), new Vector3(0.68f, 0.08f, 4.45f), liftDark, false);
            CreateBox("RunwayEdgeL", liftPlat.transform, new Vector3(-1.28f, 0.05f, 0f), new Vector3(0.06f, 0.06f, 4.45f), hazardY, false);
            CreateBox("RunwayEdgeR", liftPlat.transform, new Vector3( 1.28f, 0.05f, 0f), new Vector3(0.06f, 0.06f, 4.45f), hazardY, false);
        }

        private void BuildMechanicToolChest(Transform root, Vector3 pos)
        {
            GameObject chest = new GameObject("ToolChest");
            chest.transform.SetParent(root, false);
            chest.transform.localPosition = pos;

            Material redMetal = MakeColorMat(new Color(0.76f, 0.13f, 0.14f), smooth: 0.62f);
            Material darkTrim = MakeColorMat(new Color(0.11f, 0.12f, 0.14f), smooth: 0.35f);
            Material chrome   = MakeColorMat(new Color(0.84f, 0.87f, 0.90f), smooth: 0.90f);

            // 4 caster wheels
            float[] wx = { -0.48f, 0.48f };
            float[] wz = { -0.26f, 0.26f };
            for (int ix = 0; ix < 2; ix++)
                for (int iz = 0; iz < 2; iz++)
                    CreateCylinder($"Caster_{ix}_{iz}", chest.transform, new Vector3(wx[ix], 0.07f, wz[iz]), new Vector3(0.12f, 0.06f, 0.12f), darkTrim, Quaternion.Euler(0f, 0f, 90f));

            // Main red cabinet body + black rubber top work mat
            CreateBox("CabinetBody", chest.transform, new Vector3(0f, 0.66f, 0f), new Vector3(1.16f, 1.06f, 0.66f), redMetal, true);
            CreateBox("TopRubberMat", chest.transform, new Vector3(0f, 1.21f, 0f), new Vector3(1.20f, 0.05f, 0.70f), darkTrim, false);

            // 5 recessed drawer panels + chrome pull handles (facing +X into Bay 1)
            for (int d = 0; d < 5; d++)
            {
                float dy = 0.26f + d * 0.19f;
                CreateBox($"DrawerFront_{d}", chest.transform, new Vector3(0.585f, dy, 0f), new Vector3(0.03f, 0.15f, 0.56f), redMetal, false);
                CreateBox($"DrawerHandle_{d}", chest.transform, new Vector3(0.61f, dy + 0.03f, 0f), new Vector3(0.03f, 0.03f, 0.44f), chrome, false);
            }

            // Side push handle + top wrench & oil bottle props
            CreateBox("PushHandle", chest.transform, new Vector3(0f, 1.12f, -0.39f), new Vector3(0.52f, 0.04f, 0.04f), chrome, false);
            CreateBox("TopWrench", chest.transform, new Vector3(0.10f, 1.25f, 0.08f), new Vector3(0.36f, 0.025f, 0.06f), chrome, false, Quaternion.Euler(0f, 22f, 0f));
            CreateCylinder("OilBottle", chest.transform, new Vector3(-0.34f, 1.35f, -0.14f), new Vector3(0.12f, 0.14f, 0.12f), _yellowLineMat);
        }

        private void BuildObdDiagnosticCart(Transform root, Vector3 pos)
        {
            GameObject cart = new GameObject("ObdCart");
            cart.transform.SetParent(root, false);
            cart.transform.localPosition = pos;

            Material cartBlue = MakeColorMat(new Color(0.10f, 0.36f, 0.62f), smooth: 0.52f);
            Material darkTrim = MakeColorMat(new Color(0.10f, 0.12f, 0.16f), smooth: 0.38f);
            Material screenMat = MakeColorMat(new Color(0.10f, 0.85f, 0.96f), smooth: 0.80f);
            screenMat.EnableKeyword("_EMISSION");
            screenMat.SetColor("_EmissionColor", new Color(0.08f, 0.78f, 0.96f) * 1.6f);

            // Base frame + 2 shelves + side uprights
            CreateBox("CartBase", cart.transform, new Vector3(0f, 0.16f, 0f), new Vector3(0.68f, 0.08f, 0.60f), darkTrim, true);
            CreateBox("CartMidShelf", cart.transform, new Vector3(0f, 0.62f, 0f), new Vector3(0.66f, 0.06f, 0.56f), cartBlue, false);
            CreateBox("CartTopDesk", cart.transform, new Vector3(0f, 1.04f, 0f), new Vector3(0.70f, 0.07f, 0.60f), cartBlue, false);
            CreateBox("LegFL", cart.transform, new Vector3(-0.29f, 0.60f, -0.25f), new Vector3(0.06f, 0.92f, 0.06f), darkTrim, false);
            CreateBox("LegFR", cart.transform, new Vector3( 0.29f, 0.60f, -0.25f), new Vector3(0.06f, 0.92f, 0.06f), darkTrim, false);
            CreateBox("LegBL", cart.transform, new Vector3(-0.29f, 0.60f,  0.25f), new Vector3(0.06f, 0.92f, 0.06f), darkTrim, false);
            CreateBox("LegBR", cart.transform, new Vector3( 0.29f, 0.60f,  0.25f), new Vector3(0.06f, 0.92f, 0.06f), darkTrim, false);

            // Tilted OBD-II monitor + glowing cyan telemetry display
            CreateBox("MonitorStand", cart.transform, new Vector3(-0.08f, 1.24f, 0f), new Vector3(0.08f, 0.32f, 0.10f), darkTrim, false);
            CreateBox("MonitorBezel", cart.transform, new Vector3(-0.04f, 1.44f, 0f), new Vector3(0.08f, 0.42f, 0.54f), darkTrim, false, Quaternion.Euler(0f, 0f, -14f));
            CreateBox("MonitorScreen", cart.transform, new Vector3(0.01f, 1.45f, 0f), new Vector3(0.02f, 0.34f, 0.46f), screenMat, false, Quaternion.Euler(0f, 0f, -14f));
            CreateBox("Keyboard", cart.transform, new Vector3(0.14f, 1.09f, 0f), new Vector3(0.22f, 0.03f, 0.42f), darkTrim, false);
        }

        private void BuildWorkshopBackWallProps(Transform root)
        {
            Material woodTop = MakePbrMat("MAT_AutoWorkbenchWood", new Color(0.62f, 0.44f, 0.28f), 0.26f, "wood_oak_albedo", new Vector2(2f, 1f), "wood_oak_normal");
            Material darkSteel = MakeColorMat(new Color(0.14f, 0.16f, 0.20f), smooth: 0.42f);
            Material tireRubber = MakeColorMat(new Color(0.09f, 0.09f, 0.10f), smooth: 0.12f);
            Material alloyRim = MakeColorMat(new Color(0.76f, 0.79f, 0.84f), smooth: 0.85f);
            Material drumBlue = MakeColorMat(new Color(0.12f, 0.38f, 0.68f), smooth: 0.45f);
            Material drumGold = MakeColorMat(new Color(0.86f, 0.62f, 0.14f), smooth: 0.45f);
            Material binRed   = MakeColorMat(new Color(0.78f, 0.18f, 0.16f), smooth: 0.35f);

            // Heavy oak mechanic workbench along back wall of Bay 1
            CreateBox("WorkbenchTop", root, new Vector3(115.8f, 0.94f, 39.25f), new Vector3(4.2f, 0.10f, 0.90f), woodTop, true);
            CreateBox("WorkbenchLegL", root, new Vector3(113.9f, 0.47f, 39.25f), new Vector3(0.12f, 0.90f, 0.80f), darkSteel, false);
            CreateBox("WorkbenchLegR", root, new Vector3(117.7f, 0.47f, 39.25f), new Vector3(0.12f, 0.90f, 0.80f), darkSteel, false);
            CreateBox("WorkbenchShelf", root, new Vector3(115.8f, 0.32f, 39.25f), new Vector3(3.8f, 0.06f, 0.74f), darkSteel, false);
            CreateBox("Pegboard", root, new Vector3(115.8f, 1.85f, 39.84f), new Vector3(3.6f, 1.15f, 0.06f), darkSteel, false);
            // Parts bins on bench
            CreateBox("PartsBin1", root, new Vector3(114.6f, 1.10f, 39.32f), new Vector3(0.42f, 0.24f, 0.34f), binRed, false);
            CreateBox("PartsBin2", root, new Vector3(115.2f, 1.10f, 39.32f), new Vector3(0.42f, 0.24f, 0.34f), drumBlue, false);
            CreateBox("BenchVise", root, new Vector3(117.1f, 1.09f, 38.94f), new Vector3(0.28f, 0.22f, 0.32f), drumBlue, false);

            // 2 Motor Oil Drums in Bay 1 back-left corner
            CreateCylinder("OilDrum_Blue", root, new Vector3(110.55f, 0.52f, 38.95f), new Vector3(0.62f, 0.46f, 0.62f), drumBlue);
            CreateCylinder("OilDrum_Gold", root, new Vector3(111.35f, 0.52f, 38.95f), new Vector3(0.62f, 0.46f, 0.62f), drumGold);

            // Wall-mounted steel tire rack with 4 spare tires + alloy rims
            CreateBox("TireRackBar1", root, new Vector3(119.9f, 2.15f, 39.45f), new Vector3(2.4f, 0.08f, 0.08f), darkSteel, false);
            CreateBox("TireRackBar2", root, new Vector3(119.9f, 2.15f, 39.78f), new Vector3(2.4f, 0.08f, 0.08f), darkSteel, false);
            for (int t = 0; t < 4; t++)
            {
                float tx = 119.05f + t * 0.56f;
                CreateCylinder($"RackTire_{t}", root, new Vector3(tx, 2.48f, 39.55f), new Vector3(0.66f, 0.14f, 0.66f), tireRubber, Quaternion.Euler(0f, 0f, 90f));
                CreateCylinder($"RackRim_{t}",  root, new Vector3(tx, 2.48f, 39.55f), new Vector3(0.38f, 0.15f, 0.38f), alloyRim,   Quaternion.Euler(0f, 0f, 90f));
            }
        }

        private void BuildOverheadShopLights(Transform root)
        {
            Material fixtureMat = MakeColorMat(new Color(0.18f, 0.20f, 0.24f), smooth: 0.45f);
            Material ledTubeMat = MakeColorMat(new Color(1.0f, 0.97f, 0.88f), smooth: 0.90f);
            ledTubeMat.EnableKeyword("_EMISSION");
            ledTubeMat.SetColor("_EmissionColor", new Color(1.0f, 0.95f, 0.82f) * 2.2f);

            float[] bayXs = { 116f, 128f };
            float[] bayZs = { 29.5f, 35.5f };
            for (int bx = 0; bx < 2; bx++)
            {
                for (int bz = 0; bz < 2; bz++)
                {
                    Vector3 p = new Vector3(bayXs[bx], 4.88f, bayZs[bz]);
                    CreateBox($"ShopLightHousing_{bx}_{bz}", root, p, new Vector3(3.4f, 0.10f, 0.34f), fixtureMat, false);
                    CreateBox($"ShopLightTube_{bx}_{bz}",    root, p + new Vector3(0f, -0.06f, 0f), new Vector3(3.15f, 0.05f, 0.18f), ledTubeMat, false);
                }
            }
        }

        private void BuildRealisticWashBay(Transform root)
        {
            Material archBlue = MakeColorMat(new Color(0.08f, 0.54f, 0.78f), smooth: 0.60f);
            Material chrome   = MakeColorMat(new Color(0.82f, 0.85f, 0.90f), smooth: 0.90f);
            Material darkGrate = MakeColorMat(new Color(0.10f, 0.12f, 0.15f), smooth: 0.30f);
            Material tankYel  = MakeColorMat(new Color(0.94f, 0.72f, 0.14f), smooth: 0.50f);
            Material ledCyan  = MakeColorMat(new Color(0.16f, 0.92f, 1.0f), smooth: 0.85f);
            ledCyan.EnableKeyword("_EMISSION");
            ledCyan.SetColor("_EmissionColor", new Color(0.12f, 0.86f, 1.0f) * 1.9f);

            // Recessed floor drain channel in Bay 2
            CreateBox("WashFloorDrain", root, new Vector3(128.0f, 0.064f, 32f), new Vector3(0.56f, 0.015f, 7.6f), darkGrate, false);

            // Tubular Pressure Washer Arch with bolted bases & overhead spray manifold
            CreateBox("WashBaseL", root, new Vector3(124.95f, 0.09f, 32f), new Vector3(0.58f, 0.08f, 0.58f), darkGrate, true);
            CreateBox("WashBaseR", root, new Vector3(131.05f, 0.09f, 32f), new Vector3(0.58f, 0.08f, 0.58f), darkGrate, true);
            CreateBox("WashArchL",   root, new Vector3(124.95f, 1.98f, 32f), new Vector3(0.28f, 3.76f, 0.30f), archBlue, true);
            CreateBox("WashArchR",   root, new Vector3(131.05f, 1.98f, 32f), new Vector3(0.28f, 3.76f, 0.30f), archBlue, true);
            CreateBox("WashArchTop", root, new Vector3(128.00f, 3.86f, 32f), new Vector3(6.42f, 0.30f, 0.36f), archBlue, false);
            CreateBox("WashArchLed", root, new Vector3(128.00f, 3.70f, 31.82f), new Vector3(5.40f, 0.06f, 0.06f), ledCyan, false);

            // 5 stainless overhead spray nozzles
            for (int n = 0; n < 5; n++)
            {
                float nx = 126.0f + n * 1.0f;
                CreateCylinder($"WashNozzle_{n}", root, new Vector3(nx, 3.64f, 32f), new Vector3(0.10f, 0.09f, 0.10f), chrome);
            }

            // Dual Foam & Pressure Washer Pump Station (X=133.2, Z=33.5)
            CreateBox("WashStationFrame", root, new Vector3(133.2f, 0.56f, 33.5f), new Vector3(0.95f, 1.06f, 1.25f), darkGrate, true);
            CreateCylinder("FoamTankYellow", root, new Vector3(133.2f, 0.72f, 33.16f), new Vector3(0.46f, 0.56f, 0.46f), tankYel);
            CreateCylinder("WaxTankBlue",    root, new Vector3(133.2f, 0.72f, 33.84f), new Vector3(0.46f, 0.56f, 0.46f), archBlue);
            CreateCylinder("HoseReel",       root, new Vector3(132.68f, 0.88f, 33.5f), new Vector3(0.42f, 0.12f, 0.42f), chrome, Quaternion.Euler(0f, 0f, 90f));
        }

        private static GameObject CreateCylinder(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _customerNeon = MakeColorMat(new Color(0.12f, 0.92f, 1f));
            _customerNeon.EnableKeyword("_EMISSION");
            _customerNeon.SetColor("_EmissionColor", new Color(0.12f, 0.92f, 1f) * 2.4f);
            _concreteMat   = MakePbrMat("MAT_AutoConcrete", new Color(0.76f, 0.75f, 0.72f), 0.22f, "hamidiye_concrete_slab_albedo", new Vector2(8f, 6f), "ph_plaster_normal");
            _asphaltMat    = MakePbrMat("MAT_AutoAsphalt",  new Color(0.28f, 0.29f, 0.31f), 0.18f, "hamidiye_asphalt_albedo", new Vector2(4f, 4f), "hamidiye_asphalt_normal");
            _plasterMat    = MakePbrMat("MAT_AutoPlaster",  new Color(0.88f, 0.86f, 0.81f), 0.16f, "facade_plaster_weathered_albedo", new Vector2(5f, 2f), "ph_plaster_normal");
            _roofMat       = MakePbrMat("MAT_AutoRoof",     new Color(0.68f, 0.28f, 0.18f), 0.20f, "ph_rooftiles_albedo", new Vector2(8f, 3f), "ph_rooftiles_normal");
            _stoneMat      = MakePbrMat("MAT_AutoStone",    new Color(0.72f, 0.70f, 0.66f), 0.20f, "ph_cobblestone_albedo", new Vector2(8f, 1f), "ph_cobblestone_normal");
            _steelMat      = MakePbrMat("Graphite",new Color(.16f,.20f,.26f),.45f,"",Vector2.one,"metal_brushed_normal");
            _mudMat        = MakePbrMat("_mudMat",new Color(0.36f, 0.24f, 0.14f), smooth: 0.06f,"hamidiye_concrete_slab_albedo",Vector2.one,"hamidiye_concrete_slab_normal");
            _foamMat       = MakePbrMat("_foamMat",new Color(0.95f, 0.97f, 1.00f), smooth: 0.30f,"fabric_linen_albedo",Vector2.one,"fabric_linen_normal");
            _heavyMudMat   = MakePbrMat("_heavyMudMat",new Color(0.24f, 0.15f, 0.08f), smooth: 0.02f,"hamidiye_asphalt_albedo",Vector2.one,"hamidiye_asphalt_normal");
            _streakMat     = MakeColorMat(new Color(0.62f, 0.52f, 0.40f), smooth: 0.10f);
            _sudsMat       = MakeColorMat(new Color(0.80f, 0.76f, 0.68f), smooth: 0.55f); // scrubbed foam carrying lifted dirt
            _yellowLineMat = MakeColorMat(new Color(0.96f, 0.78f, 0.18f), smooth: 0.20f);
        }

        private Material MakePbrMat(string name, Color col, float smooth, string tex, Vector2 tile, string norm)
        {
            Material m = MakeColorMat(col, smooth);
            m.name = name;
            Texture2D t = string.IsNullOrEmpty(tex) ? null : Resources.Load<Texture2D>("OurWorldTheme/Textures/" + tex);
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
