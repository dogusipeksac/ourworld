using System;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Hamidiye Oto Galeri — Open-air architectural car showroom & personal vehicle garage
    /// built on the clear NW Atatürk–Mürşit parcel (Center X=-115, Z=71, facing Mürşit Cd.).
    /// Players can inspect 4 slowly rotating display cars, purchase 5 distinct vehicles
    /// persisted in SaveData, and summon/drive their active owned vehicle anywhere via Valet.
    /// </summary>
    public sealed class AutoDealershipManager : MonoBehaviour
    {
        public static AutoDealershipManager Instance { get; private set; }

        public static readonly Vector3 DealershipCenter = new Vector3(-115f, 0f, 71f);
        public static readonly Vector3 DeliveryBayPos = new Vector3(-115f, 0.38f, 56.5f);
        private const string DeskInteractId = "auto_dealership_desk";

        public sealed class DealershipCarDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public string SpecTr;
            public string SpecEn;
            public int Price;
            public int PaintIndex;
            public int RimIndex;
            public int HeadlightMode;
            public bool HasSpoiler;
            public bool HasRoofRack;
            public bool SportSuspension;
            public Color DisplayColor;
            public Vector3 DisplayScale;
            public int SpeedRating; // 1..10
            public int AccelRating; // 1..10
        }

        /// <summary>Catalog price of a car id (0 if unknown / starter).</summary>
        public static int GetCarPrice(string id)
        {
            foreach (DealershipCarDef c in Catalog) if (c.Id == id) return c.Price;
            return 0;
        }

        /// <summary>Number of cars in the dealership that cost money (excludes the free starter).</summary>
        public static int PaidCarCount
        {
            get { int n = 0; foreach (DealershipCarDef c in Catalog) if (c.Price > 0) n++; return n; }
        }

        private static readonly DealershipCarDef[] Catalog =
        {
            new DealershipCarDef
            {
                Id = "car_classic_sedan",
                NameTr = "Klasik Mahalle Sedanı",
                NameEn = "Classic Neighborhood Sedan",
                SpecTr = "Dengeli şehir içi sürüş · Başlangıç aracı",
                SpecEn = "Balanced neighborhood cruiser · Starter car",
                Price = 0,
                PaintIndex = 7, // Bosphorus Blue
                RimIndex = 0,
                HeadlightMode = 0,
                HasSpoiler = false,
                HasRoofRack = false,
                SportSuspension = false,
                DisplayColor = new Color(0.16f, 0.42f, 0.82f),
                DisplayScale = new Vector3(1.0f, 1.0f, 1.0f),
                SpeedRating = 6,
                AccelRating = 6
            },
            new DealershipCarDef
            {
                Id = "car_aydos_suv",
                NameTr = "Çamtepe 4x4 SUV",
                NameEn = "Çamtepe 4x4 SUV",
                SpecTr = "Yüksek tork · Tavan barı · Çiftlik & Gölet ustası",
                SpecEn = "High torque · Roof rack · Built for Farm & Lake trails",
                Price = 650,
                PaintIndex = 4, // Aydos Green
                RimIndex = 1,
                HeadlightMode = 2, // Golden Rally
                HasSpoiler = false,
                HasRoofRack = true,
                SportSuspension = false,
                DisplayColor = new Color(0.14f, 0.44f, 0.24f),
                DisplayScale = new Vector3(1.06f, 1.22f, 1.04f),
                SpeedRating = 7,
                AccelRating = 8
            },
            new DealershipCarDef
            {
                Id = "car_hamidiye_pickup",
                NameTr = "Çınarlı Pikap Sport",
                NameEn = "Çınarlı Pickup Sport",
                SpecTr = "Güçlü iş ve teslimat canavarı · Altın jant · +%18 tork",
                SpecEn = "Heavy-duty street hauler · Gold rims · +18% torque",
                Price = 850,
                PaintIndex = 5, // Gold / Amber
                RimIndex = 2,
                HeadlightMode = 2,
                HasSpoiler = false,
                HasRoofRack = true,
                SportSuspension = true,
                DisplayColor = new Color(0.92f, 0.68f, 0.16f),
                DisplayScale = new Vector3(1.08f, 1.12f, 1.12f),
                SpeedRating = 8,
                AccelRating = 8
            },
            new DealershipCarDef
            {
                Id = "car_bogaz_coupe",
                NameTr = "Boğaz Spor Coupe",
                NameEn = "Göksu Strait Sport Coupe",
                SpecTr = "Alçak spor gövde · Yarış Kanadı · Xenon far · +%28 tork",
                SpecEn = "Low sport stance · Race Wing · Ice Xenon · +28% torque",
                Price = 1200,
                PaintIndex = 1, // Fire Red
                RimIndex = 1,
                HeadlightMode = 1, // Ice Xenon
                HasSpoiler = true,
                HasRoofRack = false,
                SportSuspension = true,
                DisplayColor = new Color(0.78f, 0.14f, 0.16f),
                DisplayScale = new Vector3(1.06f, 0.88f, 1.04f),
                SpeedRating = 9,
                AccelRating = 9
            },
            new DealershipCarDef
            {
                Id = "car_turkuaz_gt",
                NameTr = "Kuzeyyaka Turkuaz Sport",
                NameEn = "Kuzeyyaka Turquoise Sport",
                SpecTr = "Amiral gemisi süper coupe · Full modifiye · +%42 tork",
                SpecEn = "Flagship super-coupe · Full sport trim · +42% torque",
                Price = 2200,
                PaintIndex = 0, // Istanbul Turquoise
                RimIndex = 3,   // Turquoise Chrome
                HeadlightMode = 1,
                HasSpoiler = true,
                HasRoofRack = false,
                SportSuspension = true,
                DisplayColor = new Color(0.11f, 0.68f, 0.68f),
                DisplayScale = new Vector3(1.12f, 0.84f, 1.08f),
                SpeedRating = 10,
                AccelRating = 10
            }
        };

        private readonly List<Transform> _turntables = new List<Transform>(4);
        private Canvas _canvas;
        private GameObject _inspectorRoot;
        private Text _inspTitleText;
        private Text _inspSpecText;
        private Text _inspBalanceText;
        private Text _inspBuyLabel;
        private Button _inspBuyBtn;
        private Button _inspTestBtn;
        private Text _inspTestLabel;
        private int _inspIndex = 1; // 0..4 (1..4 have dedicated 3D showroom turntables)
        private float _inspOrbitYaw = 28f;
        private float _inspOrbitSpinDir;
        private ThirdPersonCameraRig _camRig;
        private bool _isOpen;
        private bool _subscribed;

        // Live Test Drive + Crash Damage Penalty state
        private bool _inTestDrive;
        private DealershipCarDef _testCar;
        private float _testDriveTimer;
        private int _testDrivePenaltyTl;
        private float _lastCrashCheckAt;
        private Vector3 _prevTestVel;
        private GameObject _testDriveHud;
        private Text _testDriveHudText;
        private Text _testDriveBuyLabel;
        private Button _testDriveBuyBtn;
        // Saved original car tuning snapshot so test drive never overwrites player's own car
        private int _origPaint, _origRim, _origHeadlight;
        private bool _origSpoiler, _origRoofRack, _origSportSusp;

        public bool IsOpen => _isOpen;
        public bool IsInTestDrive => _inTestDrive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("OurWorld_AutoDealershipManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AutoDealershipManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            ClearConflictingLegacyBlocks();
            EnsureStarterOwned();
            BuildDealershipWorld();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                _subscribed = true;
            }
        }

        private static void ClearConflictingLegacyBlocks()
        {
            // Legacy non-enterable street filler blocks that overlapped Hamidiye Oto Galeri's showroom & car delivery bay
            string[] overlapping =
            {
                "Ataturk_SouthBldg_1",
                "Mursit_Block_1",
                "SeyyidKutup_WestApt_4"
            };
            for (int i = 0; i < overlapping.Length; i++)
            {
                GameObject go = GameObject.Find(overlapping[i]);
                if (go != null) go.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
            if (_isOpen && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _turntables.Count; i++)
            {
                if (_turntables[i] != null)
                {
                    float spd = (_isOpen && i == Mathf.Clamp(_inspIndex - 1, 0, _turntables.Count - 1)) ? 10f : (i % 2 == 0 ? 14f : -12f);
                    _turntables[i].Rotate(0f, spd * dt, 0f, Space.Self);
                }
            }

            if (_isOpen)
            {
                float orbitStep = (_inspOrbitSpinDir != 0f ? _inspOrbitSpinDir * 78f : 12f) * Time.unscaledDeltaTime;
                _inspOrbitYaw += orbitStep;
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    CloseModal();
                }
            }

            if (_inTestDrive)
            {
                TickTestDrive(dt);
            }
        }

        private void LateUpdate()
        {
            if (!_isOpen || _turntables.Count == 0) return;
            Camera cam = _showroomCamera;
            if (cam == null) return;

            int ttIdx = Mathf.Clamp(_inspIndex - 1, 0, _turntables.Count - 1);
            Transform target = _turntables[ttIdx];
            if (target == null) return;

            float rad = _inspOrbitYaw * Mathf.Deg2Rad;
            Vector3 focus = target.position + Vector3.up * 0.92f;
            Vector3 desired = focus + new Vector3(Mathf.Sin(rad) * 5.6f, 1.65f, -Mathf.Cos(rad) * 5.6f);
            float dt = Time.unscaledDeltaTime;
            cam.transform.position = Vector3.Lerp(cam.transform.position, desired, 1f - Mathf.Exp(-8f * dt));
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation((focus - cam.transform.position).normalized, Vector3.up), 1f - Mathf.Exp(-10f * dt));
        }

        private static void TrackMileage(SaveData d)
        {
            if (d.dealershipMileage == null || d.dealershipMileage.Length != Catalog.Length)
                Array.Resize(ref d.dealershipMileage, Catalog.Length);
            if (d.dealershipPurchaseDay == null || d.dealershipPurchaseDay.Length != Catalog.Length)
                Array.Resize(ref d.dealershipPurchaseDay, Catalog.Length);
            float delta = Mathf.Max(0f, d.vehicleCareOdometerKm - d.dealershipLastOdometer);
            d.dealershipLastOdometer = d.vehicleCareOdometerKm;
            for (int i = 1; i < Catalog.Length; i++)
                if (Catalog[i].Id == d.activeOwnedVehicleId) d.dealershipMileage[i] += delta;
        }

        public int GetTradeInValue(string id)
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null || d.ownedVehicleIds == null || !d.ownedVehicleIds.Contains(id)) return 0;
            TrackMileage(d);
            for (int i = 1; i < Catalog.Length; i++)
            {
                if (Catalog[i].Id != id) continue;
                float age = Mathf.Max(0, d.gameDayCount - d.dealershipPurchaseDay[i]);
                float factor = Mathf.Clamp(0.72f - age * 0.001f - d.dealershipMileage[i] * 0.002f, 0.30f, 0.72f);
                return Mathf.RoundToInt(Catalog[i].Price * factor);
            }
            return 0;
        }

        public int TradeInActiveCar()
        {
            SaveManager sm = SaveManager.Instance;
            if (sm?.Data == null || _inTestDrive) return 0;
            SaveData d = sm.Data;
            int value = GetTradeInValue(d.activeOwnedVehicleId);
            if (value <= 0) return 0;
            string sold = d.activeOwnedVehicleId;
            d.ownedVehicleIds.Remove(sold);
            HandleCarAction(Catalog[0], LocalizationService.IsEnglish);
            OurWorld.Automotive.VehicleGarage.Forget(d, sold);
            sm.AddMoney(value);
            sm.Save();
            return value;
        }

        private static void RecordPurchase(SaveData d, string id)
        {
            TrackMileage(d);
            for (int i = 1; i < Catalog.Length; i++)
                if (Catalog[i].Id == id)
                {
                    d.dealershipPurchaseDay[i] = d.gameDayCount;
                    d.dealershipMileage[i] = 0f;
                }
        }

        private static void EnsureStarterOwned()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            if (d.ownedVehicleIds == null) d.ownedVehicleIds = new List<string>();
            if (!d.ownedVehicleIds.Contains("car_classic_sedan"))
            {
                d.ownedVehicleIds.Add("car_classic_sedan");
            }
            if (string.IsNullOrEmpty(d.activeOwnedVehicleId))
            {
                d.activeOwnedVehicleId = "car_classic_sedan";
            }
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            if (trig.InteractableId == DeskInteractId)
            {
                OpenShowroomInspector(1);
                return;
            }
            if (trig.InteractableId != null && trig.InteractableId.StartsWith("auto_dealership_car_", StringComparison.Ordinal))
            {
                string suffix = trig.InteractableId.Substring("auto_dealership_car_".Length);
                if (int.TryParse(suffix, out int carIdx) && carIdx >= 0 && carIdx < Catalog.Length)
                {
                    OpenShowroomInspector(carIdx);
                }
            }
        }

        // =====================================================================
        // 3D ARCHITECTURAL SHOWROOM (NW ATATÜRK–MÜRŞİT PARCEL)
        // =====================================================================

        private void BuildDealershipWorld()
        {
            if (GameObject.Find("Hamidiye_OtoGaleri_Root") != null) return;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            GameObject root = new GameObject("Hamidiye_OtoGaleri_Root");
            root.transform.position = DealershipCenter;

            Material marbleFloor = MakeMat(sh, new Color(0.84f, 0.86f, 0.89f), 0.52f, 0.08f);
            Material asphaltApron = MakeMat(sh, new Color(0.24f, 0.26f, 0.30f), 0.20f, 0.04f);
            Material darkSteel = MakeMat(sh, new Color(0.11f, 0.14f, 0.19f), 0.65f, 0.62f);
            Material chrome = MakeMat(sh, new Color(0.84f, 0.88f, 0.92f), 0.88f, 0.85f);
            Material cyanGlow = MakeEmissiveMat(sh, new Color(0.12f, 0.82f, 0.78f), 1.6f);
            Material goldGlow = MakeEmissiveMat(sh, new Color(0.98f, 0.76f, 0.22f), 1.3f);
            Material glassTint = MakeMat(sh, new Color(0.22f, 0.36f, 0.48f), 0.92f, 0.25f);
            Material deskWood = MakeMat(sh, new Color(0.32f, 0.22f, 0.16f), 0.45f, 0.06f);
            Material tireMat = MakeMat(sh, new Color(0.10f, 0.10f, 0.12f), 0.25f, 0.05f);

            // Forecourt Apron & Showroom Marble Plinth
            Part("ForecourtApron", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.02f, -4.5f), new Vector3(28f, 0.06f, 22f), asphaltApron, withCollider: true);
            Part("ShowroomDeck", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.08f, 1.5f), new Vector3(24.5f, 0.12f, 13.5f), marbleFloor, withCollider: true);

            // Modern Floating Roof Canopy + Back Feature Wall + Glowing Cyan/Gold Fascia
            Part("RoofCanopy", PrimitiveType.Cube, root.transform, new Vector3(0f, 4.85f, 1.5f), new Vector3(25.2f, 0.58f, 14.2f), darkSteel, withCollider: true);
            Part("FasciaGlowFront", PrimitiveType.Cube, root.transform, new Vector3(0f, 4.88f, -5.65f), new Vector3(24.4f, 0.14f, 0.12f), cyanGlow, withCollider: false);
            Part("FasciaGlowGold", PrimitiveType.Cube, root.transform, new Vector3(0f, 4.62f, -5.65f), new Vector3(24.4f, 0.08f, 0.10f), goldGlow, withCollider: false);
            Part("BackWall", PrimitiveType.Cube, root.transform, new Vector3(0f, 2.45f, 8.1f), new Vector3(24.2f, 4.7f, 0.35f), darkSteel, withCollider: true);
            Part("BackGlassPanel", PrimitiveType.Cube, root.transform, new Vector3(0f, 2.5f, 7.85f), new Vector3(21.0f, 3.6f, 0.12f), glassTint, withCollider: false);

            // 6 Slim Steel Canopy Columns
            float[] colX = { -11.6f, 0f, 11.6f };
            float[] colZ = { -4.8f, 7.6f };
            for (int ix = 0; ix < colX.Length; ix++)
            {
                for (int iz = 0; iz < colZ.Length; iz++)
                {
                    if (ix == 1 && iz == 0) continue; // Keep center front entrance wide open!
                    Part($"Pillar_{ix}_{iz}", PrimitiveType.Cube, root.transform, new Vector3(colX[ix], 2.45f, colZ[iz]), new Vector3(0.42f, 4.7f, 0.42f), chrome, withCollider: true);
                }
            }

            // Crisp Rooftop Signboard ("HAMİDİYE OTO GALERİ")
            GameObject signBoard = Part("SignBoardBg", PrimitiveType.Cube, root.transform, new Vector3(0f, 5.75f, -5.35f), new Vector3(13.6f, 1.25f, 0.28f), darkSteel, withCollider: false);
            GameObject signTextGo = new GameObject("SignText_3D");
            signTextGo.transform.SetParent(signBoard.transform, false);
            signTextGo.transform.localPosition = new Vector3(0f, 0f, -0.56f);
            signTextGo.transform.localScale = new Vector3(1f / 13.6f, 1f / 1.25f, 1f);
            TextMesh tm = signTextGo.AddComponent<TextMesh>();
            tm.text = "ÇINARLI OTO GALERİ";
            tm.fontSize = 72;
            tm.characterSize = 0.115f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(0.97f, 0.80f, 0.28f);

            // 4 Rotating Showroom Display Turntables (SUV, Pickup, Coupe, Turkuaz GT)
            float[] displayX = { -9.2f, -3.2f, 3.2f, 9.2f };
            for (int i = 0; i < 4; i++)
            {
                DealershipCarDef car = Catalog[i + 1];
                GameObject pad = Part($"TurntableBase_{i}", PrimitiveType.Cylinder, root.transform, new Vector3(displayX[i], 0.18f, 1.8f), new Vector3(4.6f, 0.08f, 4.6f), darkSteel, withCollider: true);
                Part($"TurntableRing_{i}", PrimitiveType.Cylinder, root.transform, new Vector3(displayX[i], 0.19f, 1.8f), new Vector3(4.76f, 0.03f, 4.76f), i == 3 ? cyanGlow : goldGlow, withCollider: false);

                GameObject spin = new GameObject($"CarSpinner_{car.Id}");
                spin.transform.SetParent(root.transform, false);
                spin.transform.localPosition = new Vector3(displayX[i], 0.24f, 1.8f);
                spin.transform.localRotation = Quaternion.Euler(0f, -25f + i * 18f, 0f);
                _turntables.Add(spin.transform);

                BuildStylizedShowroomCar(spin.transform, car, sh, glassTint, chrome, tireMat, i == 3 ? cyanGlow : goldGlow);

                // Individual Walk-Up Spec Plaque + Direct Car Interact Trigger right beside each showroom car!
                GameObject plaque = Part($"SpecPlaque_{i}", PrimitiveType.Cube, root.transform, new Vector3(displayX[i], 0.72f, -1.25f), new Vector3(1.45f, 0.85f, 0.08f), darkSteel, withCollider: false);
                GameObject pTxt = new GameObject($"SpecPlaqueText_{i}");
                pTxt.transform.SetParent(plaque.transform, false);
                pTxt.transform.localPosition = new Vector3(0f, 0.02f, -0.58f);
                pTxt.transform.localScale = new Vector3(1f / 1.45f, 1f / 0.85f, 1f);
                TextMesh ptm = pTxt.AddComponent<TextMesh>();
                ptm.text = $"{car.NameTr}\n{car.Price} ₺ · Hız {car.SpeedRating}/10";
                ptm.fontSize = 42;
                ptm.characterSize = 0.032f;
                ptm.anchor = TextAnchor.MiddleCenter;
                ptm.alignment = TextAlignment.Center;
                ptm.fontStyle = FontStyle.Bold;
                ptm.color = new Color(0.96f, 0.84f, 0.34f);

                GameObject carTrigGo = new GameObject($"ShowroomCarTrig_{i + 1}");
                carTrigGo.transform.SetParent(root.transform, false);
                carTrigGo.transform.localPosition = new Vector3(displayX[i], 0.9f, -1.35f);
                SphereCollider sc = carTrigGo.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 2.6f;
                InteractableTrigger cTrig = carTrigGo.AddComponent<InteractableTrigger>();
                cTrig.Configure(InteractableKind.InspectObject, $"auto_dealership_car_{i + 1}", "ui.btn.interact", 3.4f);
                cTrig.SetCustomPrompt(
                    $"{car.NameTr} · İncele & Test Sürüşü ({car.Price} ₺)",
                    $"{car.NameEn} · Inspect & Test Drive ({car.Price} ₺)");
            }

            // Sales Reception Desk + Friendly Manager Kemal Bey right at Center Entry
            Part("SalesDesk", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.56f, -2.0f), new Vector3(2.8f, 1.02f, 0.95f), deskWood, withCollider: true);
            Part("SalesDeskTrim", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.98f, -2.49f), new Vector3(2.84f, 0.10f, 0.05f), cyanGlow, withCollider: false);

            Material skinM = MakeMat(sh, new Color(0.84f, 0.65f, 0.52f), 0.35f, 0f);
            Material suitM = MakeMat(sh, new Color(0.10f, 0.16f, 0.26f), 0.28f, 0.05f);
            Material pantsM = MakeMat(sh, new Color(0.11f, 0.12f, 0.15f), 0.18f, 0f);
            Material hairM = MakeMat(sh, new Color(0.18f, 0.14f, 0.12f), 0.28f, 0f);
            ProceduralHumanoid manager = ProceduralHumanoid.Build(root.transform, skinM, suitM, pantsM, tireMat, hairM, 1.80f);
            manager.name = "NPC_OtoGaleri_KemalBey";
            manager.transform.localPosition = new Vector3(0f, 0.14f, -1.05f);
            manager.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            WorldPhysicsSolidifier.EnsureKinematicActorPhysics(manager.gameObject, radius: 0.34f, height: 1.80f, centerY: 0.90f);
            manager.gameObject.AddComponent<SmartStoryNpcPresence>().Initialize("npc_otogaleri_kemal");

            // Interactive Dealership Trigger
            GameObject trigGo = new GameObject("OtoGaleri_Trigger");
            trigGo.transform.SetParent(root.transform, false);
            trigGo.transform.localPosition = new Vector3(0f, 1.0f, -3.1f);
            BoxCollider bc = trigGo.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(4.2f, 2.4f, 3.2f);
            InteractableTrigger trig = trigGo.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, DeskInteractId, "ui.btn.interact", 3.6f);
            trig.SetCustomPrompt("Çınarlı Oto Galeri · Araç Satın Al & Garaj", "Çınarlı Auto Gallery · Buy Cars & Garage");

            // Warm showroom overhead illumination (single lightweight point light)
            GameObject lgo = new GameObject("Showroom_Light");
            lgo.transform.SetParent(root.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 4.2f, 0.5f);
            Light l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.96f, 0.88f);
            l.range = 24f;
            l.intensity = 4.2f;
            l.shadows = LightShadows.None;

            PlayerModeController.Instance?.RefreshInteractablesCache();
            WorldPlacementValidator.AuditBuilt("AutoDealership", root.transform);
        }

        private static void BuildStylizedShowroomCar(Transform parent, DealershipCarDef car, Shader sh, Material glass, Material chrome, Material tire, Material headGlow)
        {
            Material paint = MakeMat(sh, car.DisplayColor, 0.90f, 0.45f);
            Material darkGlass = MakeMat(sh, new Color(0.06f, 0.09f, 0.14f), 0.95f, 0.25f);
            Material tailGlow = MakeEmissiveMat(sh, new Color(0.95f, 0.12f, 0.14f), 2.0f);

            GameObject carRoot = new GameObject("DisplayCar");
            carRoot.transform.SetParent(parent, false);
            // Real automotive full-size proportion (0.94x) instead of miniature 0.76x toy scale!
            carRoot.transform.localScale = Vector3.Scale(new Vector3(0.94f, 0.94f, 0.94f), car.DisplayScale);
            // Solid rotating showroom car body + kinematic Rigidbody so players cannot walk through display cars!
            WorldPhysicsSolidifier.EnsureBoxCollider(carRoot, new Vector3(0f, 0.72f, 0f), new Vector3(1.90f, 1.28f, 4.28f));
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(carRoot);

            // Real sculpted Blender car FBX (OW_CustomerCar) with glossy automotive PBR paint + real accessories!
            GameObject fbxCar = OurWorldModelLibrary.InstantiateModel("OW_CustomerCar", carRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (fbxCar != null)
            {
                Renderer[] rends = fbxCar.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rends.Length; r++)
                {
                    Material[] ms = rends[r].sharedMaterials;
                    bool mod = false;
                    for (int m = 0; m < ms.Length; m++)
                    {
                        if (ms[m] == null) continue;
                        string mn = ms[m].name;
                        if (mn.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = paint;
                            mod = true;
                        }
                        else if (mn.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 mn.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = darkGlass;
                            mod = true;
                        }
                        else if (mn.IndexOf("Headlight", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = headGlow;
                            mod = true;
                        }
                        else if (mn.IndexOf("Taillight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 mn.IndexOf("Brake", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = tailGlow;
                            mod = true;
                        }
                    }
                    if (mod) rends[r].sharedMaterials = ms;
                }

                if (car.HasSpoiler)
                {
                    OurWorldModelLibrary.InstantiateModel("OW_CarSpoilerSport", carRoot.transform, new Vector3(0f, 0.96f, -1.96f), Quaternion.identity, Vector3.one * 0.92f, removeColliders: true);
                }
                if (car.HasRoofRack)
                {
                    OurWorldModelLibrary.InstantiateModel("OW_CarRoofRack", carRoot.transform, new Vector3(0f, 1.44f, -0.18f), Quaternion.identity, Vector3.one * 0.95f, removeColliders: true);
                }
                return;
            }

            // Fallback primitive silhouette only if FBX resource is missing
            Part("Chassis", PrimitiveType.Cube, carRoot.transform, new Vector3(0f, 0.52f, 0f), new Vector3(1.88f, 0.58f, 4.25f), paint, false);
            Part("Cabin", PrimitiveType.Cube, carRoot.transform, new Vector3(0f, 1.04f, -0.18f), new Vector3(1.62f, 0.56f, 2.18f), paint, false);
            Part("Windshield", PrimitiveType.Cube, carRoot.transform, new Vector3(0f, 1.04f, -0.18f), new Vector3(1.65f, 0.44f, 2.02f), glass, false);
        }

        private static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 lp, Vector3 sc, Material mat, bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = sc;
            Collider c = go.GetComponent<Collider>();
            if (!withCollider && c != null) Destroy(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private static Material MakeMat(Shader sh, Color col, float smooth, float metal)
        {
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            return m;
        }

        private static Material MakeEmissiveMat(Shader sh, Color col, float intensity)
        {
            Material m = MakeMat(sh, col, 0.7f, 0.1f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", col * intensity);
            }
            return m;
        }

        // =====================================================================
        // LIVE 3D SHOWROOM INSPECTOR + TEST DRIVE WITH CRASH DAMAGE PENALTY
        // =====================================================================

        public void ShowModal() => OpenShowroomInspector(1);

        public void OpenShowroomInspector(int carIndex)
        {
            if (_inTestDrive) return;
            EnsureStarterOwned();
            if (_inspectorRoot == null) BuildUi();
            _inspIndex = Mathf.Clamp(carIndex, 0, Catalog.Length - 1);
            _inspOrbitYaw = 26f;
            _inspOrbitSpinDir = 0f;
            _isOpen = true;
            _inspectorRoot.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            _showroomCamera = Camera.main;
            SetShowroomCameraActive(true);
            RefreshInspector();
            GameFeelAudio.PlayUiClick();
        }

        public void CloseModal()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _inspOrbitSpinDir = 0f;
            if (_inspectorRoot != null) _inspectorRoot.SetActive(false);
            SetShowroomCameraActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
        }

        private void SetShowroomCameraActive(bool active)
        {
            if (_camRig == null) _camRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_camRig == null) return;
            _camRig.ExternalCameraControl = active;
            if (!active) _camRig.SnapBehindTargetImmediate();
        }

        private Text _tradeLabel;
        private Camera _showroomCamera;
        private Rigidbody _testBody;
        private float _nextTestHud;

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();

            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 197;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(scaler);
            gameObject.AddComponent<GraphicRaycaster>();
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(transform);

            // 1. Live 3D Showroom Inspector Bottom Dock (upper 75% stays 100% open to inspect the real 3D car!)
            _inspectorRoot = new GameObject("ShowroomInspectorRoot", typeof(RectTransform));
            _inspectorRoot.transform.SetParent(safe, false);
            RectTransform irt = (RectTransform)_inspectorRoot.transform;
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = Vector2.zero; irt.offsetMax = Vector2.zero;

            GameObject dock = new GameObject("ShowroomDock", typeof(RectTransform), typeof(Image));
            dock.transform.SetParent(_inspectorRoot.transform, false);
            RectTransform drt = (RectTransform)dock.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0f);
            drt.pivot = new Vector2(0.5f, 0f);
            drt.anchoredPosition = new Vector2(0f, 18f);
            drt.sizeDelta = new Vector2(1240f, 228f);
            OurWorldUiKit.ApplyRounded(dock.GetComponent<Image>(), OurWorldUiKit.CardSprite, new Color(0.06f, 0.09f, 0.14f, 0.92f));
            OurWorldUiKit.AddHairlineBorder(dock.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.AccentGold);

            _inspTitleText = OurWorldUiKit.CreateText("InspTitle", dock.transform, "", 26, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            _inspTitleText.rectTransform.anchorMin = _inspTitleText.rectTransform.anchorMax = new Vector2(0f, 1f);
            _inspTitleText.rectTransform.pivot = new Vector2(0f, 1f);
            _inspTitleText.rectTransform.anchoredPosition = new Vector2(28f, -14f);
            _inspTitleText.rectTransform.sizeDelta = new Vector2(680f, 38f);

            _inspSpecText = OurWorldUiKit.CreateText("InspSpec", dock.transform, "", 18, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            _inspSpecText.supportRichText = true;
            _inspSpecText.rectTransform.anchorMin = _inspSpecText.rectTransform.anchorMax = new Vector2(0f, 1f);
            _inspSpecText.rectTransform.pivot = new Vector2(0f, 1f);
            _inspSpecText.rectTransform.anchoredPosition = new Vector2(28f, -54f);
            _inspSpecText.rectTransform.sizeDelta = new Vector2(720f, 54f);

            _inspBalanceText = OurWorldUiKit.CreateText("InspBalance", dock.transform, "₺ 0", 22, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleRight);
            _inspBalanceText.rectTransform.anchorMin = _inspBalanceText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _inspBalanceText.rectTransform.pivot = new Vector2(1f, 1f);
            _inspBalanceText.rectTransform.anchoredPosition = new Vector2(-84f, -18f);
            _inspBalanceText.rectTransform.sizeDelta = new Vector2(200f, 34f);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton("Btn_CloseInsp", dock.transform, OurWorldUiKit.IconClose, 44f, 18f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, () => { GameFeelAudio.PlayUiClick(); CloseModal(); });
            RectTransform clRt = (RectTransform)closeBtn.transform;
            clRt.anchorMin = clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-22f, -14f);

            Button prevBtn = OurWorldUiKit.CreatePillButton("Btn_PrevCar", dock.transform, "◀ Önceki", 18,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () => StepInspector(-1));
            PlaceBottomBtn(prevBtn, 28f, 152f);

            Button nextBtn = OurWorldUiKit.CreatePillButton("Btn_NextCar", dock.transform, "Sonraki ▶", 18,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () => StepInspector(1));
            PlaceBottomBtn(nextBtn, 192f, 152f);

            Button spinBtn = OurWorldUiKit.CreatePillButton("Btn_Spin360", dock.transform, "⟲ 360°", 18,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.AccentTeal, OurWorldUiKit.AccentTeal, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    _inspOrbitSpinDir = _inspOrbitSpinDir == 0f ? 1f : 0f;
                });
            PlaceBottomBtn(spinBtn, 356f, 134f);

            _inspTestBtn = OurWorldUiKit.CreatePillButton("Btn_TestDrive", dock.transform, "🚗 TEST SÜRÜŞÜ", 19,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _inspTestLabel, () => StartTestDrive(Catalog[_inspIndex]));
            PlaceBottomBtn(_inspTestBtn, 512f, 336f);

            _inspBuyBtn = OurWorldUiKit.CreatePillButton("Btn_BuyCar", dock.transform, "SATIN AL", 20,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _inspBuyLabel, () => HandleCarAction(Catalog[_inspIndex], LocalizationService.IsEnglish));
            PlaceBottomBtn(_inspBuyBtn, 862f, 350f);

            Button trade = OurWorldUiKit.CreatePillButton("TradeIn", dock.transform, "Takas", 16,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _tradeLabel,
                () => { int value = TradeInActiveCar(); if (value > 0) PlayerModeController.Instance?.RaiseStatusMessage(
                    LocalizationService.IsEnglish ? $"Trade-in: {value} ₺" : $"Takas: {value} ₺"); });
            RectTransform tr = (RectTransform)trade.transform;
            tr.anchorMin = tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(1f, 1f);
            tr.anchoredPosition = new Vector2(-84f, -65f);
            tr.sizeDelta = new Vector2(210f, 40f);
            _inspectorRoot.SetActive(false);

            // 2. Active Test Drive Top-Center HUD Bar
            _testDriveHud = new GameObject("TestDriveHud", typeof(RectTransform), typeof(Image));
            _testDriveHud.transform.SetParent(safe, false);
            RectTransform tdrt = (RectTransform)_testDriveHud.transform;
            tdrt.anchorMin = tdrt.anchorMax = new Vector2(0.5f, 1f);
            tdrt.pivot = new Vector2(0.5f, 1f);
            tdrt.anchoredPosition = new Vector2(0f, -78f);
            tdrt.sizeDelta = new Vector2(780f, 68f);
            OurWorldUiKit.ApplyRounded(_testDriveHud.GetComponent<Image>(), OurWorldUiKit.PillSprite, new Color(0.06f, 0.09f, 0.14f, 0.94f));
            OurWorldUiKit.AddHairlineBorder(_testDriveHud.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.AccentTeal);

            _testDriveHudText = OurWorldUiKit.CreateText("TestHudTxt", _testDriveHud.transform, "", 17, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            _testDriveHudText.rectTransform.anchorMin = Vector2.zero; _testDriveHudText.rectTransform.anchorMax = Vector2.one;
            _testDriveHudText.rectTransform.offsetMin = new Vector2(22f, 6f);
            _testDriveHudText.rectTransform.offsetMax = new Vector2(-340f, -6f);

            _testDriveBuyBtn = OurWorldUiKit.CreatePillButton("Btn_TestBuy", _testDriveHud.transform, "SATIN AL", 16,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _testDriveBuyLabel, BuyCurrentTestDriveCar);
            RectTransform tbrt = (RectTransform)_testDriveBuyBtn.transform;
            tbrt.anchorMin = tbrt.anchorMax = new Vector2(1f, 0.5f); tbrt.pivot = new Vector2(1f, 0.5f);
            tbrt.anchoredPosition = new Vector2(-156f, 0f); tbrt.sizeDelta = new Vector2(174f, 48f);

            Button retBtn = OurWorldUiKit.CreatePillButton("Btn_TestReturn", _testDriveHud.transform, "İade Et", 16,
                OurWorldUiKit.AccentCoral, OurWorldUiKit.InkDark, Color.clear, out _, () => EndTestDrive(purchased: false));
            RectTransform rrt = (RectTransform)retBtn.transform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(1f, 0.5f); rrt.pivot = new Vector2(1f, 0.5f);
            rrt.anchoredPosition = new Vector2(-14f, 0f); rrt.sizeDelta = new Vector2(130f, 48f);

            _testDriveHud.SetActive(false);
        }

        private static void PlaceBottomBtn(Button b, float x, float w)
        {
            RectTransform rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, 22f);
            rt.sizeDelta = new Vector2(w, 64f);
        }

        private void StepInspector(int delta)
        {
            GameFeelAudio.PlayUiClick();
            _inspIndex = (_inspIndex + delta + Catalog.Length) % Catalog.Length;
            RefreshInspector();
        }

        private void RefreshInspector()
        {
            bool en = LocalizationService.IsEnglish;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int money = d != null ? d.money : 0;
            DealershipCarDef car = Catalog[_inspIndex];
            bool owned = car.Price == 0 || (d != null && d.ownedVehicleIds != null && d.ownedVehicleIds.Contains(car.Id));
            bool active = d != null && string.Equals(d.activeOwnedVehicleId, car.Id, StringComparison.Ordinal);

            _inspTitleText.text = $"{(_inspIndex + 1)}/{Catalog.Length} · {(en ? car.NameEn : car.NameTr)}";
            string spec = en ? car.SpecEn : car.SpecTr;
            string stats = en
                ? $"Speed: {car.SpeedRating}/10   ·   Accel: {car.AccelRating}/10   ·   Crash damage fine applies on Test Drive"
                : $"Hız: {car.SpeedRating}/10   ·   İvme: {car.AccelRating}/10   ·   Test sürüşünde kaza hasar cezası uygulanır";
            _inspSpecText.text = $"{spec}\n<color=#24C7B3>{stats}</color>";
            _inspBalanceText.text = $"₺ {money}";
            _tradeLabel.text = (en ? "Trade-in " : "Takas ") + GetTradeInValue(d?.activeOwnedVehicleId) + " ₺";

            _inspTestLabel.text = en ? "🚗 TEST DRIVE (60s)" : "🚗 TEST SÜRÜŞÜ (60 sn)";
            _inspBuyLabel.text = active
                ? (en ? "ACTIVE · DELIVER" : "AKTİF · GETİR")
                : (owned ? (en ? "SELECT & DRIVE" : "SEÇ & SÜR") : (en ? $"BUY · {car.Price} ₺" : $"SATIN AL · {car.Price} ₺"));
        }

        private void StartTestDrive(DealershipCarDef car)
        {
            PlayerModeController pm = PlayerModeController.Instance;
            SedanVehicleController carCtrl = pm != null ? pm.PlayerSedan : null;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (pm == null || carCtrl == null || d == null) return;

            CloseModal();

            _origPaint = d.carPaintIndex;
            _origRim = d.carRimIndex;
            _origHeadlight = d.carHeadlightMode;
            _origSpoiler = d.carHasSpoiler;
            _origRoofRack = d.carHasRoofRack;
            _origSportSusp = d.carHasSportSuspension;

            d.carPaintIndex = car.PaintIndex;
            d.carRimIndex = car.RimIndex;
            d.carHeadlightMode = car.HeadlightMode;
            d.carHasSpoiler = car.HasSpoiler;
            d.carHasRoofRack = car.HasRoofRack;
            d.carHasSportSuspension = car.SportSuspension;
            carCtrl.ApplyTuningFromSave(d);
            carCtrl.SetFuel(1.0f);
            carCtrl.SparklePolishClean();

            Vector3 spawnSpot = SedanVehicleController.FindClearSpot(carCtrl, DeliveryBayPos, Quaternion.Euler(0f, 180f, 0f));
            carCtrl.TeleportAndReset(spawnSpot, Quaternion.Euler(0f, 180f, 0f));
            pm.TryEnterVehicle(carCtrl, snapCamera: true);

            _inTestDrive = true;
            _testCar = car;
            _testDriveTimer = 60f;
            _testDrivePenaltyTl = 0;
            _lastCrashCheckAt = Time.time + 1.5f;
            _prevTestVel = Vector3.zero;
            _testBody = carCtrl.GetComponent<Rigidbody>();
            _nextTestHud = 0f;

            if (_testDriveHud != null) _testDriveHud.SetActive(true);
            RefreshTestDriveHud();

            bool en = LocalizationService.IsEnglish;
            pm.RaiseStatusMessage(en
                ? $"🚗 Test Drive started: {car.NameEn} (60s)! Drive carefully — crashes incur a damage fine!"
                : $"🚗 Test Sürüşü başladı: {car.NameTr} (60 sn)! Dikkatli sür — kaza yaparsan hasar cezası ödersin!");
        }

        private void TickTestDrive(float dt)
        {
            PlayerModeController pm = PlayerModeController.Instance;
            SedanVehicleController carCtrl = pm != null ? pm.PlayerSedan : null;
            if (pm == null || carCtrl == null)
            {
                EndTestDrive(purchased: false);
                return;
            }

            if (!pm.IsDriving && _testDriveTimer < 58.5f)
            {
                EndTestDrive(purchased: false);
                return;
            }

            Rigidbody rb = _testBody;
            if (rb != null)
            {
                Vector3 v = rb.linearVelocity;
                float dv = (v - _prevTestVel).magnitude;
                float prevSpd = _prevTestVel.magnitude;
                _prevTestVel = v;
                if (Time.time >= _lastCrashCheckAt && dv > 4.4f && prevSpd > 3.5f)
                {
                    _lastCrashCheckAt = Time.time + 1.8f;
                    int fine = Mathf.Clamp(Mathf.RoundToInt(dv * 18f), 75, 220);
                    _testDrivePenaltyTl += fine;
                    GameFeelAudio.PlayImpactWrenchBurst();
                    VisualEffectsManager.SpawnFloatingText(
                        carCtrl.transform.position + Vector3.up * 2.2f,
                        LocalizationService.IsEnglish ? $"CRASH FINE +{fine} ₺!" : $"KAZA CEZASI +{fine} ₺!",
                        new Color(1f, 0.28f, 0.24f),
                        scale: 1.25f,
                        duration: 1.4f);
                    pm.RaiseStatusMessage(LocalizationService.IsEnglish
                        ? $"⚠ You crashed the test car! Damage fine: {_testDrivePenaltyTl} ₺"
                        : $"⚠ Test aracına zarar verdin! Toplam kaza cezası: {_testDrivePenaltyTl} ₺");
                }
            }

            _testDriveTimer -= dt;
            if (Time.unscaledTime >= _nextTestHud)
            {
                _nextTestHud = Time.unscaledTime + .25f;
                RefreshTestDriveHud();
            }
            if (_testDriveTimer <= 0f)
            {
                EndTestDrive(purchased: false);
            }
        }

        private void RefreshTestDriveHud()
        {
            if (_testDriveHudText == null || _testCar == null) return;
            bool en = LocalizationService.IsEnglish;
            int secs = Mathf.CeilToInt(Mathf.Max(0f, _testDriveTimer));
            string name = en ? _testCar.NameEn : _testCar.NameTr;
            _testDriveHudText.text = en
                ? $"🏁 TEST: {name} · {secs}s · Fine: {_testDrivePenaltyTl} ₺"
                : $"🏁 TEST: {name} · {secs} sn · Ceza: {_testDrivePenaltyTl} ₺";

            SaveData d = SaveManager.Instance?.Data;
            bool owned = _testCar.Price == 0 || (d != null && d.ownedVehicleIds != null && d.ownedVehicleIds.Contains(_testCar.Id));
            if (_testDriveBuyBtn != null) _testDriveBuyBtn.gameObject.SetActive(!owned);
            if (_testDriveBuyLabel != null) _testDriveBuyLabel.text = en ? $"BUY · {_testCar.Price} ₺" : $"AL · {_testCar.Price} ₺";
        }

        private static void ApplyLook(SaveData d, int paint, int rim, int headlight, bool spoiler, bool rack, bool sport)
        {
            d.carPaintIndex = paint; d.carRimIndex = rim; d.carHeadlightMode = headlight;
            d.carHasSpoiler = spoiler; d.carHasRoofRack = rack; d.carHasSportSuspension = sport;
        }

        private static void SayGarageFull(bool en) => PlayerModeController.Instance?.RaiseStatusMessage(en
            ? "Your garage is full. Buy another space or sell a car in the garage menu at the Auto Service."
            : "Garajın dolu. Oto Servis'teki garaj menüsünden yeni yer al ya da bir araç sat.");

        private void BuyCurrentTestDriveCar()
        {
            if (!_inTestDrive || _testCar == null) return;
            SaveManager sm = SaveManager.Instance;
            bool en = LocalizationService.IsEnglish;
            if (sm == null || sm.Data == null) return;
            if (sm.Data.ownedVehicleIds.Contains(_testCar.Id)) return;
            if (!OurWorld.Automotive.VehicleGarage.HasRoom(sm.Data)) { SayGarageFull(en); return; }
            if (!sm.TrySpend(_testCar.Price))
            {
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"Insufficient funds ({_testCar.Price} ₺ needed)!"
                    : $"Yetersiz bakiye ({_testCar.Price} ₺ gerekli)!");
                return;
            }
            if (!sm.Data.ownedVehicleIds.Contains(_testCar.Id)) { RecordPurchase(sm.Data, _testCar.Id); sm.Data.ownedVehicleIds.Add(_testCar.Id); }
            // The test drive borrowed the shared look fields: put the old car's own look back before storing it.
            SaveData bought = sm.Data;
            ApplyLook(bought, _origPaint, _origRim, _origHeadlight, _origSpoiler, _origRoofRack, _origSportSusp);
            OurWorld.Automotive.VehicleGarage.StoreActive(bought);
            ApplyLook(bought, _testCar.PaintIndex, _testCar.RimIndex, _testCar.HeadlightMode, _testCar.HasSpoiler, _testCar.HasRoofRack, _testCar.SportSuspension);
            bought.activeOwnedVehicleId = _testCar.Id;
            OurWorld.Automotive.VehicleGarage.Ensure(bought);
            PlayerModeController.Instance?.PlayerSedan?.ApplyTuningFromSave(bought);
            sm.Save();
            NeighborhoodReputation.AddReputation(45);
            GameFeelAudio.PlayCoinChime();
            string boughtName = en ? _testCar.NameEn : _testCar.NameTr;
            bool waived = _testDrivePenaltyTl > 0;
            EndTestDrive(purchased: true);
            PlayerModeController.Instance?.RaiseStatusMessage(waived
                ? (en ? $"🎉 Purchased {boughtName}! Damage fine waived since you bought it!" : $"🎉 {boughtName} satın alındı! Aracı aldığın için hasar cezası silindi, hayırlı olsun!")
                : (en ? $"🎉 Purchased {boughtName}! Enjoy your new ride!" : $"🎉 {boughtName} satın alındı! Hayırlı olsun!"));
        }

        private void EndTestDrive(bool purchased)
        {
            if (!_inTestDrive) return;
            _inTestDrive = false;
            if (_testDriveHud != null) _testDriveHud.SetActive(false);

            SaveManager sm = SaveManager.Instance;
            SaveData d = sm != null ? sm.Data : null;
            PlayerModeController pm = PlayerModeController.Instance;
            bool en = LocalizationService.IsEnglish;

            if (!purchased)
            {
                if (_testDrivePenaltyTl > 0 && d != null)
                {
                    int charged = Mathf.Min(d.money, _testDrivePenaltyTl);
                    if (charged > 0)
                    {
                        sm.TrySpend(charged);
                        sm.Save();
                    }
                    GameFeelAudio.PlayCoinChime();
                    pm?.RaiseStatusMessage(en
                        ? $"💸 Test Drive ended — Paid {charged} ₺ crash damage penalty to Çınarlı Auto Gallery!"
                        : $"💸 Test Sürüşü bitti — Test aracına verdiğin hasar için {charged} ₺ kaza cezası tahsil edildi!");
                }
                else
                {
                    pm?.RaiseStatusMessage(en
                        ? "✓ Test Drive ended cleanly — No damage! Returned to Çınarlı Auto Gallery."
                        : "✓ Test Sürüşü hasarsız tamamlandı — Araç Çınarlı Oto Galeri'ye teslim edildi.");
                }

                if (d != null)
                {
                    d.carPaintIndex = _origPaint;
                    d.carRimIndex = _origRim;
                    d.carHeadlightMode = _origHeadlight;
                    d.carHasSpoiler = _origSpoiler;
                    d.carHasRoofRack = _origRoofRack;
                    d.carHasSportSuspension = _origSportSusp;
                    sm.Save();
                    if (pm != null && pm.PlayerSedan != null)
                    {
                        pm.PlayerSedan.ApplyTuningFromSave(d);
                    }
                }
                if (pm != null && pm.IsDriving) pm.TryExitVehicle();
                if (pm != null && pm.FootController != null)
                {
                    pm.FootController.TeleportTo(DealershipCenter + new Vector3(0f, 0.25f, -5.5f), Quaternion.identity);
                }
            }

            _testCar = null;
            _testDrivePenaltyTl = 0;
        }

        private void HandleCarAction(DealershipCarDef car, bool en)
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return;
            SaveData d = sm.Data;
            EnsureStarterOwned();

            bool owned = car.Price == 0 || d.ownedVehicleIds.Contains(car.Id);
            if (!owned)
            {
                if (!OurWorld.Automotive.VehicleGarage.HasRoom(d)) { GameFeelAudio.PlayUiClick(); SayGarageFull(en); return; }
                if (!sm.TrySpend(car.Price))
                {
                    GameFeelAudio.PlayUiClick();
                    PlayerModeController.Instance?.RaiseStatusMessage(en
                        ? $"Insufficient funds ({car.Price} ₺ needed)!"
                        : $"Yetersiz bakiye ({car.Price} ₺ gerekli)!");
                    return;
                }
                RecordPurchase(d, car.Id);
                d.ownedVehicleIds.Add(car.Id);
                NeighborhoodReputation.AddReputation(45);
                GameFeelAudio.PlayCoinChime();
            }
            else
            {
                GameFeelAudio.PlayUiClick();
            }

            // Apply chosen dealership car spec permanently as the player's personal ride!
            TrackMileage(d);
            OurWorld.Automotive.VehicleGarage.StoreActive(d);
            d.activeOwnedVehicleId = car.Id;
            d.carPaintIndex = car.PaintIndex;
            d.carRimIndex = car.RimIndex;
            d.carHeadlightMode = car.HeadlightMode;
            d.carHasSpoiler = car.HasSpoiler;
            d.carHasRoofRack = car.HasRoofRack;
            d.carHasSportSuspension = car.SportSuspension;
            d.missionSedanFuel = 1.0f;
            OurWorld.Automotive.VehicleGarage.Ensure(d);
            sm.Save();

            SedanVehicleController carCtrl = PlayerModeController.Instance != null ? PlayerModeController.Instance.PlayerSedan : null;
            if (carCtrl != null)
            {
                carCtrl.ApplyTuningFromSave(d);
                carCtrl.SetFuel(1.0f);
                carCtrl.SparklePolishClean();
                carCtrl.TeleportAndReset(SedanVehicleController.FindClearSpot(carCtrl, DeliveryBayPos, Quaternion.Euler(0f, 180f, 0f)), Quaternion.Euler(0f, 180f, 0f));
                GameFeelAudio.SpawnBurst(DeliveryBayPos + Vector3.up * 1.4f, car.DisplayColor, 18, 0.9f);
            }

            CloseModal();
            string carName = en ? car.NameEn : car.NameTr;
            PlayerModeController.Instance?.RaiseStatusMessage(owned
                ? (en ? $"{carName} delivered outside Çınarlı Auto Gallery!" : $"{carName} galeri önüne hazırlandı, keyifli sürüşler!")
                : (en ? $"Congratulations! Purchased {carName}! Delivered outside! (+45 XP)" : $"Hayırlı olsun! {carName} satın alındı ve galeri önüne getirildi! (+45 XP)"));
        }
    }
}
