using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Missions
{
    /// <summary>
    /// Grounded GTA-style Sultanbeyli / Hamidiye Mahallesi Neighborhood Story & Realistic Work Chain:
    /// Act I (Core ChainMissionIds — 3 missions):
    ///   1) sb01_esnaf_sevkiyat     — "Selman Sokağı: Esnafın Acil Sevkiyatı" (+350 ₺, Physical Pallet Load + Trunk Cargo)
    ///   2) sb02_kayip_emanet       — "Mürşit Caddesi: Kayıp Emanet Paketi" (+500 ₺, Eyewitness NPC + Bohça + ★1 Alley Evasion)
    ///   3) sb03_komsuyu_yetistir   — "Oto Tamir No:73: Komşuyu Yetiştir" (+750 ₺, Visible Seated Passenger Escort)
    /// Act II ("Alınteri ve Komşuluk Sözü" — unlocks seamlessly right after Act I):
    ///   4) sb04_tas_firin_sabahi   — "Havadis Sokağı: Taş Fırının Sabah Emeği" (+650 ₺, Dawn Bread Run + Moral Choice)
    ///   5) sb05_yol_yardim_ustasi  — "No:73 Oto Tamir: Acil Yol Yardımı" (+800 ₺, Toolbox Grab + Roadside Wrench Repair + Escort)
    ///   6) sb06_esnaf_defteri      — "Sultanbeyli Göleti: Veresiye Defteri ve Alınteri" (+1,100 ₺, Stealth + Brawl + ★2 Evasion + Finale Choice)
    /// </summary>
    public sealed class SultanbeyliGtaChainController : MonoBehaviour
    {
        public static SultanbeyliGtaChainController Instance { get; private set; }

        public const string Mission1Id = "sb01_esnaf_sevkiyat";
        public const string Mission2Id = "sb02_kayip_emanet";
        public const string Mission3Id = "sb03_komsuyu_yetistir";
        public const string Mission4Id = "sb04_tas_firin_sabahi";
        public const string Mission5Id = "sb05_yol_yardim_ustasi";
        public const string Mission6Id = "sb06_esnaf_defteri";

        // Kept strictly at 3 for SultanbeyliGtaLoop smoke-test contract; Act II (4..6) chains seamlessly via AllStoryChainIds!
        public static readonly string[] ChainMissionIds =
        {
            Mission1Id,
            Mission2Id,
            Mission3Id
        };

        public static readonly string[] AllStoryChainIds =
        {
            Mission1Id,
            Mission2Id,
            Mission3Id,
            Mission4Id,
            Mission5Id,
            Mission6Id
        };

        // Verified open sidewalk & road coordinates inside Sultanbeyli / Hamidiye Mahallesi
        private static readonly Vector3 MuratNpcPos       = new Vector3(  5.4f, 0.08f,    4.6f); // Selman Bakkal No:58 sidewalk, clear of the ATM (10.8,5.35) and pizza job board (9,5) — he blocked their prompts
        private static readonly Vector3 SalihNpcPos       = new Vector3( 14.0f, 0.08f,   51.2f); // Mürşit Cd. Çay Köşesi sidewalk
        private static readonly Vector3 SerhatNpcPos      = new Vector3( 28.5f, 0.08f,    4.7f); // Oto Tamir No:73 sidewalk
        private static readonly Vector3 YakupNpcPos       = new Vector3(-20.0f, 0.08f,  180.8f); // Havadis Sokağı · Taş Fırın sidewalk
        private static readonly Vector3 KemalRoadsidePos  = new Vector3( 31.8f, 0.08f,    4.7f); // No:73 Oto Tamir Ustabaşı noktası

        private static readonly Vector3 PetrolRoadPos     = new Vector3(-18.0f, 0.08f,  -76.5f); // Petrol Yolu Cd. stop
        private static readonly Vector3 PetrolCratePos    = new Vector3(-18.0f, 0.08f,  -71.8f); // Petrol Yolu Cd. wholesale crate
        private static readonly Vector3 BakkalDropPos     = new Vector3(  8.0f, 0.08f,    0.4f); // Selman Bakkal No:58 road bay

        private static readonly Vector3 AtaturkCluePos    = new Vector3( 26.0f, 0.08f,   89.8f); // Atatürk Cd. clue stop
        private static readonly Vector3 ClockParcelPos    = new Vector3(-10.5f, 0.08f,  132.2f); // Saat Kulesi Meydanı lost parcel

        private static readonly Vector3 SerhatCarPickup   = new Vector3( 28.5f, 0.08f,    0.2f); // Selman Sokağı pickup lane
        private static readonly Vector3 ZubeydeStopPos    = new Vector3( 14.0f, 0.08f, -146.0f); // Zübeyde Hanım Cd. stop
        private static readonly Vector3 GoletDropPos      = new Vector3(-160.0f, 0.08f,   0.0f); // Sultanbeyli Göleti İskelesi

        // Act II Verified Coordinates
        private static readonly Vector3 FirinCratePos     = new Vector3(-17.8f, 0.08f,  180.8f); // Havadis Taş Fırın bread crates
        private static readonly Vector3 KadifeTeaDropPos  = new Vector3(-14.0f, 0.08f, -184.5f); // Kadife Sokağı Kıraathane road stop
        private static readonly Vector3 GarageToolboxPos  = new Vector3( 33.2f, 0.08f,    5.2f); // No:73 heavy steel toolbox
        private static readonly Vector3 SeyyidBreakdownPos= new Vector3(-88.5f, 0.08f,   62.0f); // Seyyid Kutup Cd. stalled car bay
        private static readonly Vector3 ClinicDropPos     = new Vector3(-26.0f, 0.08f,  -76.0f); // Petrol Yolu Eczane / Klinik
        private static readonly Vector3 BattalgaziSneakPos= new Vector3(-172.0f,0.12f, -172.0f); // Battalgazi ledger hideout
        private static readonly Vector3 LedgerPropPos     = new Vector3(-175.0f,0.12f, -175.5f); // Veresiye Defteri prop
        private static readonly Vector3 GoletPierNpcPos   = new Vector3(-163.5f,0.08f,    3.8f); // Gölet İskelesi finale gathering

        private static readonly Color SerhatShirtCol      = new Color(0.18f, 0.36f, 0.62f);
        private static readonly Color RescuedElderShirtCol= new Color(0.48f, 0.34f, 0.24f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private readonly List<ScriptableObject> _runtimeAssets = new List<ScriptableObject>(48);
        private readonly List<Material> _ownedMats = new List<Material>(16);

        private Material _ringGoldMat;
        private Material _crateWoodMat;
        private Material _strapBlueMat;
        private Material _hazardRedMat;
        private Material _parcelClothMat;
        private Material _toolboxRedMat;
        private Material _steelMat;
        private Material _stalledCarMat;

        private GameObject _missionStartRing;
        private Transform _ringVisualTransform;

        private GameObject _muratNpcObj;
        private InteractableTrigger _muratTrigger;
        private GameObject _salihNpcObj;
        private InteractableTrigger _salihTrigger;
        private GameObject _serhatNpcObj;
        private InteractableTrigger _serhatTrigger;
        private GameObject _yakupNpcObj;
        private InteractableTrigger _yakupTrigger;
        private GameObject _ustabasiNpcObj;
        private InteractableTrigger _ustabasiTrigger;
        private GameObject _witnessNpcObj;
        private GameObject _goletMuratNpcObj;

        private GameObject _wholesaleCrateObj;
        private GameObject _lostParcelObj;
        private GameObject _bakeryCratesObj;
        private GameObject _mechanicToolboxObj;
        private GameObject _stalledSedanPropObj;
        private GameObject _veresiyeLedgerObj;

        private SedanVehicleController _passengerTaggedCar;
        private SedanVehicleController _cargoTaggedCar;
        private bool _wasPassengerAboard;
        private float _steamPuffTimer;

        private bool _subscribed;
        private float _ringPulseClock;
        private float _ringWalkInCooldown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<MissionManager>() == null) return;

            GameObject go = new GameObject("--- SULTANBEYLI_GTA_CHAIN ---");
            go.AddComponent<SultanbeyliGtaChainController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            RegisterBilingualStrings();
        }

        private IEnumerator Start()
        {
            yield return null;

            BuildMaterials();
            SpawnWorldActorsAndAnchors();
            InstallSultanbeyliChainMissions();
            BindEvents();

            MissionManager mm = MissionManager.Instance;
            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (mm != null && save != null && !save.savedInFreeRoam &&
                !string.IsNullOrEmpty(save.savedActiveMissionId) &&
                mm.ActiveMission == null &&
                !SaveManager.Instance.IsMissionCompleted(save.savedActiveMissionId))
            {
                mm.JumpToMissionById(save.savedActiveMissionId);
            }

            SyncWorldState();
            if (mm != null && mm.IsInFreeRoam)
            {
                mm.EnterFreeRoam();
            }
            PlayerModeController.Instance?.RefreshInteractablesCache();
        }

        private void OnDestroy()
        {
            UnbindEvents();
            ClearVehicleAttachments();
            for (int i = 0; i < _runtimeAssets.Count; i++)
            {
                if (_runtimeAssets[i] != null) Destroy(_runtimeAssets[i]);
            }
            _runtimeAssets.Clear();

            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            _ownedMats.Clear();

            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_ringWalkInCooldown > 0f) _ringWalkInCooldown -= dt;

            // Live vehicle passenger & trunk cargo sync for realistic active mission steps!
            UpdateActiveMissionVehicleRealism(dt);

            // Subtle, zero-GC pulse on the active street mission ring
            if (_missionStartRing != null && _missionStartRing.activeSelf && _ringVisualTransform != null)
            {
                _ringPulseClock += dt * 2.8f;
                float s = 2.55f + Mathf.Sin(_ringPulseClock) * 0.14f;
                _ringVisualTransform.localScale = new Vector3(s, 0.035f, s);

                if (_ringWalkInCooldown <= 0f)
                {
                    PlayerModeController mode = PlayerModeController.Instance;
                    MissionManager mm = MissionManager.Instance;
                    if (mode != null && mm != null && mm.IsInFreeRoam && !mm.IsDialoguePlaying && !mode.IsModalLocked &&
                        mode.CurrentMode == ControlMode.OnFoot && !MainMenuActive())
                    {
                        Vector3 d = mode.ActiveWorldPosition - _missionStartRing.transform.position;
                        d.y = 0f;
                        if (d.sqrMagnitude <= 1.35f * 1.35f)
                        {
                            _ringWalkInCooldown = 2.5f;
                            string nextId = GetNextAvailableChainMissionId();
                            if (!string.IsNullOrEmpty(nextId))
                            {
                                StartChainMissionFromContact(nextId);
                            }
                        }
                    }
                }
            }
        }

        private void UpdateActiveMissionVehicleRealism(float dt)
        {
            MissionManager mm = MissionManager.Instance;
            PlayerModeController mode = PlayerModeController.Instance;
            string activeId = (mm != null && mm.ActiveMission != null && !mm.IsInFreeRoam && !mm.IsFailed)
                ? mm.ActiveMission.missionId
                : string.Empty;
            int stepNum = mm != null ? mm.CurrentStepNumber : 0;
            SedanVehicleController car = (mode != null && mode.IsDriving) ? mode.CurrentVehicle : null;

            bool wantPassenger =
                (activeId == Mission3Id && stepNum >= 3) ||
                (activeId == Mission5Id && stepNum == 5);
            Color passengerCol = activeId == Mission3Id ? SerhatShirtCol : RescuedElderShirtCol;

            if (wantPassenger && car != null)
            {
                if (_passengerTaggedCar != car || !_wasPassengerAboard)
                {
                    if (_passengerTaggedCar != null && _passengerTaggedCar != car)
                    {
                        _passengerTaggedCar.SetPassengerSeated(false);
                    }
                    _passengerTaggedCar = car;
                    _passengerTaggedCar.SetPassengerSeated(true, passengerCol);
                    if (!_wasPassengerAboard)
                    {
                        GameFeelAudio.PlayCarDoorOpenAndClose();
                    }
                    _wasPassengerAboard = true;
                }
            }
            else if (_wasPassengerAboard || _passengerTaggedCar != null)
            {
                if (_passengerTaggedCar != null)
                {
                    _passengerTaggedCar.SetPassengerSeated(false);
                    _passengerTaggedCar = null;
                }
                _wasPassengerAboard = false;
            }

            bool wantTrunkCargo =
                (activeId == Mission1Id && stepNum == 5) ||
                (activeId == Mission4Id && (stepNum == 3 || stepNum == 4));

            if (wantTrunkCargo && car != null)
            {
                if (_cargoTaggedCar != car)
                {
                    if (_cargoTaggedCar != null) _cargoTaggedCar.SetTrunkCargoLoaded(false);
                    _cargoTaggedCar = car;
                    _cargoTaggedCar.SetTrunkCargoLoaded(true);
                }
            }
            else if (_cargoTaggedCar != null)
            {
                _cargoTaggedCar.SetTrunkCargoLoaded(false);
                _cargoTaggedCar = null;
            }

            // Overheating radiator steam on the stranded sedan before repair in Mission 5!
            if (_stalledSedanPropObj != null && _stalledSedanPropObj.activeSelf && activeId == Mission5Id && stepNum <= 4)
            {
                _steamPuffTimer -= dt;
                if (_steamPuffTimer <= 0f)
                {
                    _steamPuffTimer = 0.55f;
                    VisualEffectsManager.SpawnFootDust(
                        _stalledSedanPropObj.transform.position + _stalledSedanPropObj.transform.forward * 1.45f + Vector3.up * 0.95f,
                        heavyLanding: false,
                        tintOverride: new Color(0.95f, 0.97f, 1.0f, 1f));
                }
            }
        }

        private void ClearVehicleAttachments()
        {
            if (_passengerTaggedCar != null)
            {
                _passengerTaggedCar.SetPassengerSeated(false);
                _passengerTaggedCar = null;
            }
            if (_cargoTaggedCar != null)
            {
                _cargoTaggedCar.SetTrunkCargoLoaded(false);
                _cargoTaggedCar = null;
            }
            _wasPassengerAboard = false;
        }

        private static bool MainMenuActive() => OurWorld.UI.MainMenuController.IsMenuActive;

        // =====================================================================
        // PUBLIC QUERY FOR MINIMAP, PHONE MAP & FREE-ROAM HUD
        // =====================================================================
        public static bool TryGetAvailableMissionMarker(
            out Vector3 worldPos,
            out string titleTr,
            out string titleEn,
            out string giverPlaceTr,
            out string giverPlaceEn,
            out int rewardMoney)
        {
            worldPos = Vector3.zero;
            titleTr = string.Empty;
            titleEn = string.Empty;
            giverPlaceTr = string.Empty;
            giverPlaceEn = string.Empty;
            rewardMoney = 0;

            MissionManager mm = MissionManager.Instance;
            if (mm == null || !mm.IsInFreeRoam || mm.IsFailed) return false;

            string nextId = GetNextAvailableChainMissionId();
            if (string.IsNullOrEmpty(nextId)) return false;

            switch (nextId)
            {
                case Mission1Id:
                    worldPos = MuratNpcPos;
                    titleTr = "Görev 1: Esnafın Acil Sevkiyatı";
                    titleEn = "Mission 1: Urgent Shop Delivery";
                    giverPlaceTr = "Selman Bakkal No:58";
                    giverPlaceEn = "Selman Market No:58";
                    rewardMoney = 350;
                    return true;
                case Mission2Id:
                    worldPos = SalihNpcPos;
                    titleTr = "Görev 2: Kayıp Emanet Paketi";
                    titleEn = "Mission 2: Lost Neighborhood Parcel";
                    giverPlaceTr = "Mürşit Cd. · Çay Köşesi";
                    giverPlaceEn = "Mürşit Ave · Tea Corner";
                    rewardMoney = 500;
                    return true;
                case Mission3Id:
                    worldPos = SerhatNpcPos;
                    titleTr = "Görev 3: Komşuyu Yetiştir";
                    titleEn = "Mission 3: Neighbor Escort Run";
                    giverPlaceTr = "Selman Sk. · Oto Tamir No:73";
                    giverPlaceEn = "Selman St. · Auto Repair No:73";
                    rewardMoney = 750;
                    return true;
                case Mission4Id:
                    worldPos = YakupNpcPos;
                    titleTr = "Görev 4: Taş Fırının Sabah Emeği";
                    titleEn = "Mission 4: Stone Bakery Dawn Run";
                    giverPlaceTr = "Havadis Sk. · Taş Fırın";
                    giverPlaceEn = "Havadis St. · Stone Bakery";
                    rewardMoney = 650;
                    return true;
                case Mission5Id:
                    worldPos = KemalRoadsidePos;
                    titleTr = "Görev 5: Acil Yol Yardımı";
                    titleEn = "Mission 5: Emergency Roadside Rescue";
                    giverPlaceTr = "Selman Sk. · Oto Tamir No:73";
                    giverPlaceEn = "Selman St. · Auto Repair No:73";
                    rewardMoney = 800;
                    return true;
                case Mission6Id:
                    worldPos = SalihNpcPos;
                    titleTr = "Görev 6: Veresiye Defteri ve Alınteri";
                    titleEn = "Mission 6: The Neighborhood Ledger";
                    giverPlaceTr = "Mürşit Cd. · Çay Köşesi";
                    giverPlaceEn = "Mürşit Ave · Tea Corner";
                    rewardMoney = 1100;
                    return true;
                default:
                    return false;
            }
        }

        public static string GetNextAvailableChainMissionId()
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null || sm.Data.completedMissionIds == null)
            {
                return Mission1Id;
            }

            for (int i = 0; i < AllStoryChainIds.Length; i++)
            {
                if (!sm.Data.completedMissionIds.Contains(AllStoryChainIds[i]))
                {
                    return AllStoryChainIds[i];
                }
            }

            return string.Empty;
        }

        // =====================================================================
        // 1. LOCALIZATION TEXTS (TURKISH PRIMARY + ENGLISH)
        // =====================================================================
        private static void T(string key, string tr, string en) => LocalizationService.RegisterRuntimeText(key, tr, en);

        private static void RegisterBilingualStrings()
        {
            T("npc.sb_murat.name",   "Bakkal Murat Abi",     "Grocer Murat");
            T("npc.sb_salih.name",   "Çaycı Salih Usta",     "Tea Master Salih");
            T("npc.sb_serhat.name",  "Komşu Serhat Abi",     "Neighbor Serhat");
            T("npc.sb_hasan.name",   "Esnaf Hasan Abi",      "Shopkeeper Hasan");
            T("npc.sb_yakup.name",   "Fırıncı Yakup Usta",   "Baker Yakup");
            T("npc.sb_cevdet.name",  "Ustabaşı Cevdet Abi",  "Foreman Cevdet");
            T("npc.sb_necati.name",  "Emekli Necati Amca",   "Retiree Necati");

            // --- GÖREV 1: Selman Sokağı · Esnafın Acil Sevkiyatı ---
            T("sb01.title",   "Selman Sokağı · Esnafın Acil Sevkiyatı", "Selman St · Urgent Shop Delivery");
            T("sb01.summary", "Petrol Yolu'nda hararet yapan toptancıdan Bakkal No:58'in paletli erzak kolilerini yükle ve öğle yoğunluğundan önce hasarsız yetiştir.", "Load Selman Market's stranded wholesale crates on Petrol Yolu Ave and deliver them intact before the midday rush.");
            T("sb01.s1.obj",  "Selman Bakkal No:58 önünde Murat Abi ile konuş", "Talk to Grocer Murat outside Selman Market No:58");
            T("sb01.d1.1",    "Hoş geldin Deniz! Sabah beri gözüm yolda... Toptancının minibüsü Petrol Yolu kavşağında kayış koparmış; çay, şeker ve un kolileri kaldırımda kaldı.", "Good to see you Deniz! Our supplier's van snapped a belt on Petrol Yolu Ave — our tea, sugar, and flour crates are stranded on the curb.");
            T("sb01.d1.2",    "Mahalleden bir araca atla, kolileri sırtlayıp bagaja yükle ve kaza yapmadan dükkânın önüne getir. Emeğinin hakkı 350 ₺ kasada hazır!", "Grab a car, load the crates into the trunk, and bring them back smoothly without crashing. 350 ₺ is ready for your hard work!");
            T("sb01.s2.obj",  "Sevkiyat için yakındaki bir araca bin", "Get into a nearby vehicle for the delivery");
            T("sb01.s3.obj",  "Süre dolmadan araçla Petrol Yolu Caddesi sevkiyat cebine ulaş! (95 sn)", "Drive to the Petrol Yolu Ave pickup bay before time runs out! (95s)");
            T("sb01.s4.obj",  "Araçtan inip paletin üzerindeki Toptancı Kolilerini yükle", "Step out and physically load the Wholesale Crates off the pallet");
            T("sb01.d4.1",    "Koliler sırtlanıp bagaja sağlamca bağlandı! Şimdi çukurlara ve trafiğe dikkat ederek Selman Bakkal No:58'e yetiştirelim.", "Crates strapped tight onto the car! Now let's drive smoothly back to Selman Market No:58 without shaking the load.");
            T("sb01.s5.obj",  "Araca binip kolileri hasarsız şekilde Selman Bakkal No:58 önüne teslim et! (90 sn)", "Deliver the loaded crates cleanly to Selman Market No:58! (90s)");
            T("sb01.d5.1",    "Tek bir paket bile ezilmemiş Deniz, eline koluna sağlık! Buyur alınterin 350 ₺. Bu arada Mürşit Caddesi'nde Çaycı Salih Usta da seni soruyordu!", "Not a single package dented Deniz — fine work! Here's your hard-earned 350 ₺. Tea Master Salih on Mürşit Ave was asking for you too!");

            // --- GÖREV 2: Mürşit Caddesi · Kayıp Emanet Paketi ---
            T("sb02.title",   "Mürşit Caddesi · Kayıp Emanet Paketi", "Mürşit Ave · Lost Neighborhood Parcel");
            T("sb02.summary", "Yanlış durağa bırakılan el emeği nişan bohçasını görgü tanığından öğrenerek bul, devriye ihbarını ara sokaklarda atlat ve Salih Usta'ya ulaştır.", "Track down the handmade wedding parcel via a street witness, shake the patrol alert in the side alleys, and return it to Salih.");
            T("sb02.s1.obj",  "Mürşit Caddesi Çay Köşesi'nde Salih Usta ile konuş", "Talk to Tea Master Salih at Mürşit Ave Tea Corner");
            T("sb02.d1.1",    "Deniz yetiş kardeşim! Yan dükkândaki terzi ablanın göz nuru nişan bohçası kurye telaşında yanlış arabaya verilmiş, kız tarafı kapıda bekliyor!", "Deniz, thank goodness! The tailor's handmade wedding parcel got handed to the wrong courier — the bride's family is waiting!");
            T("sb02.d1.2",    "Atatürk Caddesi durağında Esnaf Hasan Abi bir şey görmüş. Hemen yanına uğra, emaneti bulup sağ salim getir; 500 ₺ ödülün hazır!", "Shopkeeper Hasan by the Atatürk Ave stop saw where it went. Talk to him fast and bring the parcel back safe for 500 ₺!");
            T("sb02.s2.obj",  "Süre dolmadan Atatürk Caddesi durağındaki Esnaf Hasan Abi'ye ulaş! (80 sn)", "Reach Shopkeeper Hasan at the Atatürk Ave stop in time! (80s)");
            T("sb02.d2.1",    "Esnaf Hasan Abi: 'Deniz! Kırmızı kadife bohçayı az önce Fatih Bulvarı Saat Kulesi'ndeki taş bankın yanına bıraktılar, kimse almadan yetiş!'", "Shopkeeper Hasan: 'Deniz! Someone just set that red velvet parcel down beside the Clock Tower bench on Fatih Blvd — hurry!'");
            T("sb02.s3.obj",  "Fatih Bulvarı · Saat Kulesi yanındaki Kadife Nişan Bohçasını al", "Pick up the Velvet Wedding Parcel at Fatih Blvd Clock Tower");
            T("sb02.d3.1",    "Bohça sağlam! Eyvah — meydanda koşturunca bekçi yanlış anlayıp devriyeye anons geçti! Ara sokaklara girip gözden kaybolmalıyım!", "Got the velvet parcel! Uh oh — a guard mistook the rush and radioed a patrol car! Duck into the side streets out of sight!");
            T("sb02.s4.obj",  "Polis devriyesinin görüş alanından çık ve saklanarak takibi atlat! (★1)", "Break line of sight in the alleys and hide until the ★1 patrol ends!");
            T("sb02.d4.1",    "Devriye uzaklaştı, ortalık duruldu! Şimdi bohçayı buruşturmadan Mürşit Caddesi'nde Salih Usta'ya yetiştirelim.", "Patrol moved on, coast is clear! Let's get this wedding parcel straight back to Salih on Mürşit Ave.");
            T("sb02.s5.obj",  "Mürşit Caddesi Çay Köşesi'nde emaneti Salih Usta'ya teslim et", "Deliver the parcel to Tea Master Salih on Mürşit Ave");
            T("sb02.d5.1",    "İki ailenin yüzünü güldürdün Deniz, mahallede adın altın harflerle anılıyor! Buyur 500 ₺. Oto Tamir No:73 önünde Serhat Abi de acil şoför arıyordu!", "You saved the wedding Deniz! Here's your 500 ₺. Neighbor Serhat outside Auto Repair No:73 urgently needs a driver too!");

            // --- GÖREV 3: Oto Tamir No:73 · Komşuyu Yetiştir ---
            T("sb03.title",   "Oto Tamir No:73 · Komşuyu Yetiştir", "Auto Repair No:73 · Neighbor Escort");
            T("sb03.summary", "Aracı tamir liftinde kalan Serhat Abi'yi ön koltuğa al; önce Zübeyde Hanım Caddesi'nden evrakını aldır, sonra Sultanbeyli Göleti'ne yetiştir.", "Pick up stranded neighbor Serhat into your passenger seat, stop on Zübeyde Hanım Ave for his papers, and get him to Sultanbeyli Lake.");
            T("sb03.s1.obj",  "Selman Sokağı · Oto Tamir No:73 önünde Serhat Abi ile konuş", "Talk to Neighbor Serhat outside Auto Repair No:73");
            T("sb03.d1.1",    "Deniz kardeşim, hızır gibi yetiştin! Benim araba No:73 liftinde şanzıman indirdi ama esnaf kooperatifi imzasına yetişmem şart.", "Deniz, right on cue! My car's stuck on the No:73 lift with a transmission job, and I can't miss my cooperative signing.");
            T("sb03.d1.2",    "Önce Zübeyde Hanım Caddesi'nden imza dosyamı alacağız, oradan da Sultanbeyli Göleti İskelesi'ne geçeceğiz. 750 ₺ yol hakkın benden!", "First we stop on Zübeyde Hanım Ave for my folder, then head to Sultanbeyli Lake Pier. 750 ₺ is yours!");
            T("sb03.s2.obj",  "Bir araçla Oto Tamir No:73 önüne yanaşıp Serhat Abi'yi ön koltuğa al", "Pull up in a vehicle outside No:73 so Serhat can hop into the front seat");
            T("sb03.d2.1",    "Serhat Abi: 'Kapıyı kapattım, kemer tamam! İlk durak güneyde Zübeyde Hanım Caddesi — sarsmadan, tatlı tatlı gidelim Deniz!'", "Serhat: 'Door shut, belt buckled! First stop south on Zübeyde Hanım Ave — keep it smooth Deniz!'");
            T("sb03.s3.obj",  "Süre dolmadan araçla Zübeyde Hanım Caddesi evrak noktasına sür! (85 sn)", "Drive Serhat to the Zübeyde Hanım Ave stop in time! (85s)");
            T("sb03.d3.1",    "Serhat Abi: 'Mühürlü dosyayı aldım! Şimdi batıya, Sultanbeyli Göleti İskelesi'ne sür — temiz sürüşle tam vaktinde varalım!'", "Serhat: 'Got the stamped folder! Now head west to Sultanbeyli Lake Pier — clean driving gets us there on the dot!'");
            T("sb03.s4.obj",  "Serhat Abi'yi süre dolmadan güvenli şekilde Sultanbeyli Göleti İskelesi'ne ulaştır! (95 sn)", "Drive Serhat safely to Sultanbeyli Lake Pier before time runs out! (95s)");
            T("sb03.d4.1",    "Serhat Abi: 'Usta şoförlük budur Deniz, sarsmadan dakikasında yetiştirdin! Buyur 750 ₺ — Havadis Sokağı'ndaki Taş Fırın'da Yakup Usta da sabah dağıtımına adam arıyordu!'", "Serhat: 'Masterclass driving Deniz, smooth and right on time! Here's 750 ₺ — Baker Yakup on Havadis St also needs a hand at the Stone Bakery!'");

            // --- GÖREV 4 (ACT II): Havadis Sokağı · Taş Fırının Sabah Emeği (+650 ₺, Dawn 06:45 + Moral Choice!) ---
            T("sb04.title",   "Havadis Sokağı · Taş Fırının Sabah Emeği", "Havadis St · Stone Bakery Dawn Run");
            T("sb04.summary", "Sabah seherinde bileği yanan Fırıncı Yakup Usta'nın sıcak ekmek kasalarını yükle; soğumadan Selman Bakkal ve Kadife Kıraathanesi'ne dağıt.", "At dawn, load injured Baker Yakup's hot bread crates and deliver them warm to Selman Market and Kadife Coffeehouse.");
            T("sb04.s1.obj",  "Havadis Sokağı Taş Fırın önünde Yakup Usta ile konuş", "Talk to Baker Yakup outside Havadis St Stone Bakery");
            T("sb04.d1.1",    "Bereketli sabahlar Deniz... İlk kürek pideleri fırından çekerken sağ bileğimi yaktım, çırak Mert'in de ehliyeti yok.", "Blessed morning Deniz... I burned my wrist pulling the first trays from the stone oven, and young apprentice Mert can't drive.");
            T("sb04.d1.2",    "Sıcak ekmek ve pide kasaları kapıda bekliyor. Buğusu üstündeyken önce Selman Bakkal'a, sonra Kadife Sokağı Kıraathanesi'ne yetiştirir misin?", "The steaming bread crates are waiting outside. Can you load them and deliver to Selman Market and Kadife Coffeehouse while they're piping hot?");
            T("sb04.s2.obj",  "Taş Fırın önündeki Sıcak Ekmek Kasalarını sırtlayıp yükle", "Lift and load the Hot Bread Crates outside the Stone Bakery");
            T("sb04.d2.1",    "Taze susam ve sıcak ekmek kokusu bütün sokağı sardı! Hemen bir araca binip kasaları sarsmadan dağıtalım.", "Fresh sesame and warm bread fill the morning air! Let's hop in a car and deliver them smoothly.");
            T("sb04.s3.obj",  "Araçla ilk parti sıcak ekmekleri Selman Bakkal No:58 önüne yetiştir! (85 sn)", "Deliver the first batch of hot bread by car to Selman Market No:58! (85s)");
            T("sb04.d3.1",    "Bakkal Murat Abi: 'Ooo dumanı üstünde taş fırın ekmeği! Sağ olasın Deniz, şimdi güneyde Kadife Kıraathanesi sabah çayına bekliyor!'", "Grocer Murat: 'Piping hot stone-oven bread! Thanks Deniz — now Kadife Coffeehouse down south is waiting for morning tea!'");
            T("sb04.s4.obj",  "Araçla kalan sıcak pideleri Kadife Sokağı Kıraathanesi'ne ulaştır! (85 sn)", "Deliver the remaining warm loaves by car to Kadife St Coffeehouse! (85s)");
            T("sb04.d4.1",    "Kıraathane esnafı sıcak pideleri kapıştı! Şimdi Havadis Sokağı'na dönüp Yakup Usta'ya kasaların hesabını verelim.", "The coffeehouse regulars loved the warm bread! Let's head back to Havadis St and settle up with Baker Yakup.");
            T("sb04.s5.obj",  "Havadis Sokağı Taş Fırın'da Yakup Usta'ya dön", "Return to Baker Yakup at Havadis St Stone Bakery");
            T("sb04.d5.1",    "Yakup Usta: 'Hızır gibi yetiştin Deniz, sabah tezgâhını kurtardın! İşte söz verdiğim 650 ₺ alınteri hakkın.'", "Baker Yakup: 'You saved our morning bake Deniz! Here is the 650 ₺ you earned fair and square.'");
            T("sb04.c1.lbl",  "Sağ olasın Yakup Usta, geçmiş olsun — bereket versin!", "Thank you Master Yakup, wishing your wrist a fast recovery!");
            T("sb04.c1.f1",   "Yakup Usta: 'Helali hoş olsun evladım! No:73 Oto Tamir'de Cevdet Usta da acil yol yardımına seni çağırıyordu!'", "Baker Yakup: 'Every lira well deserved my son! Foreman Cevdet at Auto Repair No:73 was calling for roadside help too!'");
            T("sb04.c2.lbl",  "Usta, içinden Çırak Mert'in okul harçlığını da ayır — komşuluk budur!", "Master Yakup, set some aside for apprentice Mert's school books — neighbors look out for each other!");
            T("sb04.c2.f1",   "Yakup Usta: 'Gönlü zengin evladım benim! Bütün Havadis Sokağı duacın olsun. Bu arada No:73 Oto Tamir'de Cevdet Usta seni bekler!'", "Baker Yakup: 'What a heart of gold! All of Havadis Street salutes you. Foreman Cevdet at No:73 Auto Repair needs your hand next!'");

            // --- GÖREV 5 (ACT II): No:73 Oto Tamir · Acil Yol Yardımı (+800 ₺, Toolbox + Roadside Hood Repair + Escort!) ---
            T("sb05.title",   "No:73 Oto Tamir · Acil Yol Yardımı", "Auto Repair No:73 · Roadside Rescue");
            T("sb05.summary", "Takım çantasını yükle, Seyyid Kutup Caddesi'nde hararet yapıp yolda kalan emekli komşunun aracını kaput altında onar ve kliniğe yetiştir.", "Grab the heavy steel toolbox, repair a retiree's overheated sedan under the hood on Seyyid Kutup Ave, and escort him to the clinic.");
            T("sb05.s1.obj",  "Selman Sokağı · No:73 Oto Tamir önünde Ustabaşı Cevdet Abi ile konuş", "Talk to Foreman Cevdet outside Auto Repair No:73");
            T("sb05.d1.1",    "Deniz usta, yetiş! Emekli Necati Amca'nın emektar sedanı Seyyid Kutup Caddesi'nde radyatör hortumu patlatmış, dumanlar çıkıyor!", "Deniz, urgent call! Retiree Necati's old sedan burst a radiator hose on Seyyid Kutup Ave — steam's pouring out of the hood!");
            T("sb05.d1.2",    "Lift dolu olduğu için dükkândan ayrılamıyorum. Tezgâhın yanındaki Çelik Takım Çantasını al, yerinde onar ve amcayı Petrol Yolu Eczane'ye yetiştir!", "My lift is tied up here. Grab the Steel Mechanic Toolbox beside the bay, fix his engine on-site, and drive him to Petrol Yolu Pharmacy!");
            T("sb05.s2.obj",  "No:73 yanındaki Ağır Çelik Takım Çantasını al", "Pick up the Heavy Steel Mechanic Toolbox beside No:73");
            T("sb05.d2.1",    "Lokma takımı, yedek kelepçe ve anahtarlar tamam! Hemen bir araçla Seyyid Kutup Caddesi'ne yetişelim.", "Socket set, hose clamps, and impact wrench packed! Let's drive straight to Seyyid Kutup Ave.");
            T("sb05.s3.obj",  "Süre dolmadan araçla Seyyid Kutup Caddesi arıza noktasına yetiş! (80 sn)", "Reach the breakdown spot on Seyyid Kutup Ave before time runs out! (80s)");
            T("sb05.s4.obj",  "Araçtan in ve duman tüten Kaputun Altında Motor Onarımını yap", "Step out and repair the steaming engine under the hood");
            T("sb05.d4.1",    "Hortum kelepçelendi, bijon ve kayış sıkıldı — motor saat gibi çalıştı! Necati Amca yan koltuğa geçti, şimdi kliniğe/eczaneye yetiştirelim!", "Hose clamped and belt torqued — engine purrs again! Elder Necati hopped into your passenger seat; let's get him to the pharmacy!");
            T("sb05.s5.obj",  "Aracına binip Necati Amca'yı sarsmadan Petrol Yolu Eczane noktasına ulaştır! (85 sn)", "Drive Elder Necati smoothly to Petrol Yolu Pharmacy! (85s)");
            T("sb05.d5.1",    "Necati Amca: 'Elim ayağım titriyordu evladım, hem arabamı kurtardın hem ilacıma yetiştirdin! Al bu 800 ₺ helal hakkındır. Çay Köşesi'nde Salih Usta'ya da acil uğra!'", "Elder Necati: 'You saved both my car and my health my boy! Take this 800 ₺ with my blessing — and hurry to Salih at Tea Corner, trouble's brewing!'");

            // --- GÖREV 6 (ACT II FINALE): Sultanbeyli Göleti · Veresiye Defteri ve Alınteri (+1,100 ₺!) ---
            T("sb06.title",   "Sultanbeyli Göleti · Veresiye Defteri", "Sultanbeyli Lake · The Neighborhood Ledger");
            T("sb06.summary", "Mahallenin dar gelirli ailelerini sıkıştırmak için Bakkal'ın veresiye defterine el koyan tefeci tahsildarları durdur ve Gölet'te son sözü söyle.", "Stop the loan-shark collectors who seized the neighborhood credit ledger to squeeze local families, and decide its fate at the Lake.");
            T("sb06.s1.obj",  "Akşamüstü Mürşit Caddesi Çay Köşesi'nde Salih Usta ile buluş", "Meet Tea Master Salih at Mürşit Ave Tea Corner at dusk");
            T("sb06.d1.1",    "Deniz, yüzüm bembeyaz oldu dinle... Vural denen bir komisyoncu, eski toptan borcunu bahane edip Murat Abi'nin Veresiye Defterini zorla alıp gitti!", "Deniz, listen closely... A shady collector named Vural used an old supplier note as an excuse to seize Grocer Murat's neighborhood credit ledger!");
            T("sb06.d1.2",    "O defterde yirmi dar gelirli ailenin kışlık erzak borcu yazıyor; iki katı faizle kapılarına dayanacaklar! Battalgazi tarafına çekilmişler, yetiş!", "Twenty working families have winter grocery tabs in that book — he'll extort them double! His crew pulled back to Battalgazi, stop them!");
            T("sb06.s2.obj",  "Süre dolmadan araçla Battalgazi buluşma sokağına ulaş ve yakınında in! (85 sn)", "Drive to Battalgazi before Vural's crew leaves! (85s)");
            T("sb06.s3.obj",  "Eğilerek (C / Eğil) tahsildarların yanına sessizce yaklaş", "Crouch (C) and sneak up quietly on the collectors' spot");
            T("sb06.d3.1",    "Tahsildar: 'Bakkalın defterini temize çekin, yarın sabah tek tek tahsilata çıkıyoruz!' — Hey, kim var orada?!", "Collector: 'Copy every family name from the grocer's book, we collect double tomorrow!' — Hey, who's there?!");
            T("sb06.s4.obj",  "Veresiye Defterini korumak için 2 Tahsildar Korumasını dövüşte bayılt!", "Knock out Vural's 2 Enforcers in hand-to-hand combat!");
            T("sb06.d4.1",    "İkisi de yerde! Hemen masanın üzerindeki Mahalle Veresiye Defterini geri alalım!", "Both enforcers down! Grab the Neighborhood Credit Ledger before backup arrives!");
            T("sb06.s5.obj",  "Yerdeki Mahalle Veresiye Defterini kurtar", "Recover the Neighborhood Credit Ledger");
            T("sb06.d5.1",    "Defter elimizde! Kavga sesine ekip otoları siren açtı — ara sokaklarda izimizi kaybettirip Sultanbeyli Göleti İskelesi'ne geçelim!", "Ledger secured! Sirens just lit up from the brawl — lose the ★2 pursuit in the side streets and head to Sultanbeyli Lake Pier!");
            T("sb06.s6.obj",  "Polis takibini (★2) ara sokaklarda saklanarak atlat!", "Lose the ★2 police pursuit by hiding out of sight!");
            T("sb06.s7.obj",  "Veresiye Defterini Sultanbeyli Göleti İskelesi'nde Murat Abi'ye götür", "Bring the Ledger to Grocer Murat at Sultanbeyli Lake Pier");
            T("sb06.d7.1",    "Bakkal Murat Abi: 'Deniz kardeşim, mahallenin namusunu kurtardın! Şimdi söyle bakalım, bu defteri ve içindeki senetleri ne yapalım?'", "Grocer Murat: 'Deniz, you saved our street's honor! Tell me brother — what should we do with these unfair notes and the ledger?'");
            T("sb06.c1.lbl",  "Zor durumdaki komşuların sayfasını sil Murat Abi — mahalle dayanışmayla yaşar!", "Wipe the struggling families' winter tabs Murat — solidarity keeps our street alive!");
            T("sb06.c1.f1",   "Murat Abi: 'Helal olsun sana Deniz! Biz aç kalmayız ama komşumuz ezilmesin. İşte esnaf birliğinden 1.100 ₺ ödülün!'", "Grocer Murat: 'Spoken like a true neighbor Deniz! No family on our street stands alone. Here's 1,100 ₺ from the merchants' guild!'");
            T("sb06.c2.lbl",  "Sahte senetleri Avukat Tarık'a verelim — Vural hukuk önünde hesap versin!", "Hand Vural's forged notes to Lawyer Tarık — make him answer in court!");
            T("sb06.c2.f1",   "Murat Abi: 'Hem komşuyu koruduk hem zorbalığın kökünü kazıdık Deniz! Buyur 1.100 ₺ alınteri ödülün!'", "Grocer Murat: 'Protected our neighbors and shut those sharks down for good Deniz! Here's your 1,100 ₺ reward!'");
        }

        // =====================================================================
        // 2. INSTALL ALL 6 SULTANBEYLİ MISSIONS INTO MISSION CATALOG
        // =====================================================================
        private void InstallSultanbeyliChainMissions()
        {
            MissionManager mm = MissionManager.Instance;
            if (mm == null || mm.Catalog == null || mm.Catalog.missions == null) return;
            if (mm.Catalog.GetById(Mission1Id) != null) return;

            // --- GÖREV 1 (5 Steps · +350 ₺ · Physical Pallet Load + Trunk Cargo) ---
            MissionData m1 = MakeMission(Mission1Id, "sb01.title", "sb01.summary", 350, Mission2Id, "retry_sb01_p", "retry_sb01_v");
            m1.steps.Add(MakeTalk("sb01.s1.obj", "npc_sb_murat", MakeDlg(("npc.sb_murat.name", "sb01.d1.1"), ("npc.sb_murat.name", "sb01.d1.2"))));
            m1.steps.Add(new MissionStepData
            {
                stepType = MissionStepType.EnterVehicle,
                objectiveKey = "sb01.s2.obj",
                targetAnchorId = "retry_sb01_v",
                unlocksVehicleKeys = true
            });
            m1.steps.Add(MakeReach("sb01.s3.obj", "sb01_petrol_bay", radius: 10.5f, requiresVehicle: true, timeLimit: 95f));
            m1.steps.Add(MakeInspect("sb01.s4.obj", "sb01_wholesale_crate", MakeDlg(("npc.player.name", "sb01.d4.1"))));
            m1.steps.Add(MakeDeliver("sb01.s5.obj", "sb01_bakkal_dropoff", radius: 9.5f, requiresVehicle: true, requiresClearWanted: true, timeLimit: 90f,
                MakeDlg(("npc.sb_murat.name", "sb01.d5.1"))));

            // --- GÖREV 2 (5 Steps · +500 ₺ · Eyewitness NPC + Velvet Bohça + ★1 Police Evasion) ---
            MissionData m2 = MakeMission(Mission2Id, "sb02.title", "sb02.summary", 500, Mission3Id, "retry_sb02_p", "retry_sb02_v");
            m2.steps.Add(MakeTalk("sb02.s1.obj", "npc_sb_salih", MakeDlg(("npc.sb_salih.name", "sb02.d1.1"), ("npc.sb_salih.name", "sb02.d1.2"))));
            m2.steps.Add(MakeReach("sb02.s2.obj", "sb02_ataturk_clue", radius: 9.5f, requiresVehicle: false, timeLimit: 80f,
                MakeDlg(("npc.sb_hasan.name", "sb02.d2.1"))));
            m2.steps.Add(MakeInspect("sb02.s3.obj", "sb02_lost_parcel", MakeDlg(("npc.player.name", "sb02.d3.1"))));
            m2.steps.Add(new MissionStepData
            {
                stepType = MissionStepType.EvadePolice,
                objectiveKey = "sb02.s4.obj",
                targetAnchorId = string.Empty,
                wantedStarsToTrigger = 1,
                dialogueAsset = MakeDlg(("npc.player.name", "sb02.d4.1"))
            });
            m2.steps.Add(MakeTalk("sb02.s5.obj", "npc_sb_salih", MakeDlg(("npc.sb_salih.name", "sb02.d5.1"))));

            // --- GÖREV 3 (4 Steps · +750 ₺ · Visible Seated Passenger Escort) ---
            MissionData m3 = MakeMission(Mission3Id, "sb03.title", "sb03.summary", 750, Mission4Id, "retry_sb03_p", "retry_sb03_v");
            m3.steps.Add(MakeTalk("sb03.s1.obj", "npc_sb_serhat", MakeDlg(("npc.sb_serhat.name", "sb03.d1.1"), ("npc.sb_serhat.name", "sb03.d1.2"))));
            m3.steps.Add(MakeReach("sb03.s2.obj", "sb03_serhat_pickup", radius: 8.5f, requiresVehicle: true, timeLimit: 0f,
                MakeDlg(("npc.sb_serhat.name", "sb03.d2.1"))));
            m3.steps.Add(MakeReach("sb03.s3.obj", "sb03_zubeyde_stop", radius: 10.0f, requiresVehicle: true, timeLimit: 85f,
                MakeDlg(("npc.sb_serhat.name", "sb03.d3.1"))));
            m3.steps.Add(MakeDeliver("sb03.s4.obj", "sb03_golet_dropoff", radius: 11.0f, requiresVehicle: true, requiresClearWanted: true, timeLimit: 95f,
                MakeDlg(("npc.sb_serhat.name", "sb03.d4.1"))));

            // --- GÖREV 4 (5 Steps · +650 ₺ · Dawn 06:45 Stone Bakery Run + Moral Choice!) ---
            MissionData m4 = MakeMission(Mission4Id, "sb04.title", "sb04.summary", 650, Mission5Id, "retry_sb04_p", "retry_sb04_v");
            MissionStepData m4s1 = MakeTalk("sb04.s1.obj", "npc_sb_yakup", MakeDlg(("npc.sb_yakup.name", "sb04.d1.1"), ("npc.sb_yakup.name", "sb04.d1.2")));
            m4s1.setTimeOfDayHours = 6.75f;
            m4.steps.Add(m4s1);
            m4.steps.Add(MakeInspect("sb04.s2.obj", "sb04_bakery_crates", MakeDlg(("npc.player.name", "sb04.d2.1"))));
            m4.steps.Add(MakeDeliver("sb04.s3.obj", "sb01_bakkal_dropoff", radius: 9.5f, requiresVehicle: true, requiresClearWanted: false, timeLimit: 85f,
                MakeDlg(("npc.sb_murat.name", "sb04.d3.1"))));
            m4.steps.Add(MakeDeliver("sb04.s4.obj", "sb04_kadife_dropoff", radius: 10.5f, requiresVehicle: true, requiresClearWanted: true, timeLimit: 85f,
                MakeDlg(("npc.player.name", "sb04.d4.1"))));
            DialogueData m4EndDlg = MakeDlg(("npc.sb_yakup.name", "sb04.d5.1"));
            m4EndDlg.choices.Add(new DialogueChoice
            {
                choiceId = "sb04_full_pay",
                labelKey = "sb04.c1.lbl",
                followUpDialogue = MakeDlg(("npc.sb_yakup.name", "sb04.c1.f1"))
            });
            m4EndDlg.choices.Add(new DialogueChoice
            {
                choiceId = "sb04_share_apprentice",
                labelKey = "sb04.c2.lbl",
                followUpDialogue = MakeDlg(("npc.sb_yakup.name", "sb04.c2.f1"))
            });
            m4.steps.Add(MakeTalk("sb04.s5.obj", "npc_sb_yakup", m4EndDlg));

            // --- GÖREV 5 (5 Steps · +800 ₺ · Toolbox Grab + Roadside Under-Hood Wrench Repair + Escort!) ---
            MissionData m5 = MakeMission(Mission5Id, "sb05.title", "sb05.summary", 800, Mission6Id, "retry_sb03_p", "retry_sb03_v");
            m5.steps.Add(MakeTalk("sb05.s1.obj", "npc_sb_cevdet", MakeDlg(("npc.sb_cevdet.name", "sb05.d1.1"), ("npc.sb_cevdet.name", "sb05.d1.2"))));
            m5.steps.Add(MakeInspect("sb05.s2.obj", "sb05_toolbox_crate", MakeDlg(("npc.player.name", "sb05.d2.1"))));
            m5.steps.Add(MakeReach("sb05.s3.obj", "sb05_breakdown_bay", radius: 11.0f, requiresVehicle: true, timeLimit: 80f));
            m5.steps.Add(MakeInspect("sb05.s4.obj", "sb05_stalled_repair_car", MakeDlg(("npc.player.name", "sb05.d4.1"))));
            m5.steps.Add(MakeDeliver("sb05.s5.obj", "sb05_clinic_dropoff", radius: 10.5f, requiresVehicle: true, requiresClearWanted: true, timeLimit: 85f,
                MakeDlg(("npc.sb_necati.name", "sb05.d5.1"))));

            // --- GÖREV 6 (7 Steps · +1,100 ₺ · Dusk 18:30 Stealth + Brawl + ★2 Evasion + Pier Choice!) ---
            MissionData m6 = MakeMission(Mission6Id, "sb06.title", "sb06.summary", 1100, string.Empty, "retry_sb02_p", "retry_sb02_v");
            MissionStepData m6s1 = MakeTalk("sb06.s1.obj", "npc_sb_salih", MakeDlg(("npc.sb_salih.name", "sb06.d1.1"), ("npc.sb_salih.name", "sb06.d1.2")));
            m6s1.setTimeOfDayHours = 18.4f;
            m6.steps.Add(m6s1);
            m6.steps.Add(MakeReach("sb06.s2.obj", "sb06_battalgazi_approach", radius: 12.0f, requiresVehicle: false, timeLimit: 85f));
            m6.steps.Add(new MissionStepData
            {
                stepType = MissionStepType.StealthReach,
                objectiveKey = "sb06.s3.obj",
                targetAnchorId = "sb06_stealth_spot",
                triggerRadius = 5.5f,
                dialogueAsset = MakeDlg(("npc.player.name", "sb06.d3.1"))
            });
            m6.steps.Add(new MissionStepData
            {
                stepType = MissionStepType.DefeatHostiles,
                objectiveKey = "sb06.s4.obj",
                targetAnchorId = "sb06_stealth_spot",
                hostileCount = 2,
                dialogueAsset = MakeDlg(("npc.player.name", "sb06.d4.1"))
            });
            m6.steps.Add(MakeInspect("sb06.s5.obj", "sb06_veresiye_box", MakeDlg(("npc.player.name", "sb06.d5.1"))));
            m6.steps.Add(new MissionStepData
            {
                stepType = MissionStepType.EvadePolice,
                objectiveKey = "sb06.s6.obj",
                targetAnchorId = string.Empty,
                wantedStarsToTrigger = 2
            });
            DialogueData m6EndDlg = MakeDlg(("npc.sb_murat.name", "sb06.d7.1"));
            m6EndDlg.choices.Add(new DialogueChoice
            {
                choiceId = "sb06_forgive_tabs",
                labelKey = "sb06.c1.lbl",
                followUpDialogue = MakeDlg(("npc.sb_murat.name", "sb06.c1.f1"))
            });
            m6EndDlg.choices.Add(new DialogueChoice
            {
                choiceId = "sb06_legal_justice",
                labelKey = "sb06.c2.lbl",
                followUpDialogue = MakeDlg(("npc.sb_murat.name", "sb06.c2.f1"))
            });
            m6.steps.Add(MakeTalk("sb06.s7.obj", "npc_sb_murat_golet", m6EndDlg));

            // Insert at the front of runtime catalog so Sultanbeyli Chain missions appear cleanly in order 1..6
            mm.Catalog.missions.Insert(0, m6);
            mm.Catalog.missions.Insert(0, m5);
            mm.Catalog.missions.Insert(0, m4);
            mm.Catalog.missions.Insert(0, m3);
            mm.Catalog.missions.Insert(0, m2);
            mm.Catalog.missions.Insert(0, m1);
        }

        private MissionData MakeMission(string id, string titleKey, string summaryKey, int reward, string nextId, string retryPlayerAnchor, string retryVehicleAnchor)
        {
            MissionData m = ScriptableObject.CreateInstance<MissionData>();
            m.name = id;
            m.missionId = id;
            m.titleKey = titleKey;
            m.summaryKey = summaryKey;
            m.rewardMoney = reward;
            m.nextMissionId = nextId;
            m.autoStartNextMission = false;
            m.retryPlayerAnchorId = retryPlayerAnchor;
            m.retryVehicleAnchorId = retryVehicleAnchor;
            _runtimeAssets.Add(m);
            return m;
        }

        private static MissionStepData MakeTalk(string obj, string anchor, DialogueData dlg) => new MissionStepData
        {
            stepType = MissionStepType.TalkToNpc,
            objectiveKey = obj,
            targetAnchorId = anchor,
            dialogueAsset = dlg
        };

        private static MissionStepData MakeInspect(string obj, string anchor, DialogueData dlg) => new MissionStepData
        {
            stepType = MissionStepType.InspectTarget,
            objectiveKey = obj,
            targetAnchorId = anchor,
            dialogueAsset = dlg
        };

        private static MissionStepData MakeReach(string obj, string anchor, float radius, bool requiresVehicle, float timeLimit, DialogueData dlg = null) => new MissionStepData
        {
            stepType = MissionStepType.ReachLocation,
            objectiveKey = obj,
            targetAnchorId = anchor,
            triggerRadius = radius,
            requiresVehicle = requiresVehicle,
            timeLimitSeconds = timeLimit,
            dialogueAsset = dlg
        };

        private static MissionStepData MakeDeliver(string obj, string anchor, float radius, bool requiresVehicle, bool requiresClearWanted, float timeLimit, DialogueData dlg = null) => new MissionStepData
        {
            stepType = MissionStepType.DeliverToZone,
            objectiveKey = obj,
            targetAnchorId = anchor,
            triggerRadius = radius,
            requiresVehicle = requiresVehicle,
            requiresClearWanted = requiresClearWanted,
            timeLimitSeconds = timeLimit,
            dialogueAsset = dlg
        };

        private DialogueData MakeDlg(params (string speakerKey, string textKey)[] lines)
        {
            DialogueData d = ScriptableObject.CreateInstance<DialogueData>();
            for (int i = 0; i < lines.Length; i++)
            {
                d.lines.Add(new DialogueLine { speakerKey = lines[i].speakerKey, textKey = lines[i].textKey });
            }
            _runtimeAssets.Add(d);
            return d;
        }

        // =====================================================================
        // 3. WORLD ACTORS, DETAILED PROPS & VERIFIED RETRY ANCHORS
        // =====================================================================
        private Material MakeMat(Shader sh, Color col, Color? emission = null)
        {
            Material m = new Material(sh);
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, col);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, col);
            if (emission.HasValue && m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, emission.Value);
            }
            _ownedMats.Add(m);
            return m;
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            if (lit == null) return;
            _ringGoldMat = MakeMat(lit, new Color(1.0f, 0.80f, 0.18f), new Color(1.0f, 0.72f, 0.12f) * 1.6f);
            _crateWoodMat = MakeMat(lit, new Color(0.68f, 0.48f, 0.26f));
            _strapBlueMat = MakeMat(lit, new Color(0.14f, 0.46f, 0.74f));
            _hazardRedMat = MakeMat(lit, new Color(0.92f, 0.22f, 0.14f), new Color(0.85f, 0.18f, 0.10f) * 0.8f);
            _parcelClothMat = MakeMat(lit, new Color(0.82f, 0.18f, 0.24f), new Color(0.35f, 0.08f, 0.10f));
            _toolboxRedMat = MakeMat(lit, new Color(0.78f, 0.16f, 0.16f));
            _steelMat = MakeMat(lit, new Color(0.76f, 0.80f, 0.84f));
            _stalledCarMat = MakeMat(lit, new Color(0.34f, 0.42f, 0.52f));
        }

        private void SpawnWorldActorsAndAnchors()
        {
            Transform root = new GameObject("SultanbeyliChain_Actors").transform;
            root.SetParent(transform, false);

            // Neighborhood Mission Contacts (Mixamo-skinned via RealisticCharacterFactory)
            _muratNpcObj = SpawnContactNpc(root, "npc_sb_murat", "Bakkal Murat Abi", "Grocer Murat", MuratNpcPos, 180f,
                CharacterArchetype.Worker, new Color(0.18f, 0.48f, 0.30f), new Color(0.18f, 0.22f, 0.28f), out _muratTrigger);
            _salihNpcObj = SpawnContactNpc(root, "npc_sb_salih", "Çaycı Salih Usta", "Tea Master Salih", SalihNpcPos, 200f,
                CharacterArchetype.Worker, new Color(0.66f, 0.20f, 0.18f), new Color(0.16f, 0.18f, 0.22f), out _salihTrigger);
            _serhatNpcObj = SpawnContactNpc(root, "npc_sb_serhat", "Komşu Serhat Abi", "Neighbor Serhat", SerhatNpcPos, 180f,
                CharacterArchetype.CasualMale, SerhatShirtCol, new Color(0.22f, 0.24f, 0.28f), out _serhatTrigger);
            _yakupNpcObj = SpawnContactNpc(root, "npc_sb_yakup", "Fırıncı Yakup Usta", "Baker Yakup", YakupNpcPos, 180f,
                CharacterArchetype.Worker, new Color(0.92f, 0.90f, 0.84f), new Color(0.24f, 0.22f, 0.20f), out _yakupTrigger);
            _ustabasiNpcObj = SpawnContactNpc(root, "npc_sb_cevdet", "Ustabaşı Cevdet Abi", "Foreman Cevdet", KemalRoadsidePos, 180f,
                CharacterArchetype.Worker, new Color(0.16f, 0.32f, 0.54f), new Color(0.14f, 0.16f, 0.20f), out _ustabasiTrigger);

            // Mission 2 Eyewitness Shopkeeper at Atatürk Cd. & Mission 6 Pier Contact
            _witnessNpcObj = SpawnContactNpc(root, "npc_sb_hasan_witness", "Esnaf Hasan Abi", "Shopkeeper Hasan", AtaturkCluePos + new Vector3(1.2f, 0f, 0.8f), 210f,
                CharacterArchetype.ElderMale, new Color(0.46f, 0.38f, 0.26f), new Color(0.22f, 0.22f, 0.24f), out _);
            _witnessNpcObj.SetActive(false);

            _goletMuratNpcObj = SpawnContactNpc(root, "npc_sb_murat_golet", "Bakkal Murat Abi", "Grocer Murat", GoletPierNpcPos, 90f,
                CharacterArchetype.Worker, new Color(0.18f, 0.48f, 0.30f), new Color(0.18f, 0.22f, 0.28f), out _);
            _goletMuratNpcObj.SetActive(false);

            // Reusable Golden GTA Street Mission Start Ring
            _missionStartRing = new GameObject("Sultanbeyli_MissionStartRing");
            _missionStartRing.transform.SetParent(root, false);
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "GoldenStreetDisc";
            disc.transform.SetParent(_missionStartRing.transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            disc.transform.localScale = new Vector3(2.55f, 0.035f, 2.55f);
            Collider dc = disc.GetComponent<Collider>();
            if (dc != null) Destroy(dc);
            MeshRenderer dmr = disc.GetComponent<MeshRenderer>();
            if (dmr != null)
            {
                dmr.sharedMaterial = _ringGoldMat;
                dmr.shadowCastingMode = ShadowCastingMode.Off;
            }
            _ringVisualTransform = disc.transform;

            // Detailed Multi-Part Mission Props
            _wholesaleCrateObj = SpawnDetailedPalletProp(
                root, "sb01_wholesale_crate", PetrolCratePos,
                "Toptancı Kolilerini Sırtla & Yükle", "Lift & Load Wholesale Crates");

            _lostParcelObj = SpawnVelvetBohcaProp(
                root, "sb02_lost_parcel", ClockParcelPos,
                "Kadife Nişan Bohçasını Al", "Pick Up Velvet Wedding Parcel");

            _bakeryCratesObj = SpawnDetailedPalletProp(
                root, "sb04_bakery_crates", FirinCratePos,
                "Sıcak Ekmek Kasalarını Yükle", "Load Hot Bread Crates");

            _mechanicToolboxObj = SpawnToolboxProp(
                root, "sb05_toolbox_crate", GarageToolboxPos,
                "Çelik Takım Çantasını Al", "Pick Up Steel Mechanic Toolbox");

            _stalledSedanPropObj = SpawnStalledBreakdownCarProp(
                root, "sb05_stalled_repair_car", SeyyidBreakdownPos,
                "Kaput Altında Motoru Onar", "Repair Engine Under Hood");

            _veresiyeLedgerObj = SpawnLedgerProp(
                root, "sb06_veresiye_box", LedgerPropPos,
                "Mahalle Veresiye Defterini Al", "Recover Neighborhood Credit Ledger");

            // Mission Step & Retry Anchors
            SpawnAnchor(root, "sb01_petrol_bay",         PetrolRoadPos,       10.5f);
            SpawnAnchor(root, "sb01_bakkal_dropoff",     BakkalDropPos,        9.5f);
            SpawnAnchor(root, "sb02_ataturk_clue",       AtaturkCluePos,       9.5f);
            SpawnAnchor(root, "sb03_serhat_pickup",      SerhatCarPickup,      8.5f);
            SpawnAnchor(root, "sb03_zubeyde_stop",       ZubeydeStopPos,      10.0f);
            SpawnAnchor(root, "sb03_golet_dropoff",      GoletDropPos,        11.0f);
            SpawnAnchor(root, "sb04_kadife_dropoff",     KadifeTeaDropPos,    10.5f);
            SpawnAnchor(root, "sb05_breakdown_bay",      SeyyidBreakdownPos + new Vector3(0f, 0f, -5.5f), 11.0f);
            SpawnAnchor(root, "sb05_clinic_dropoff",     ClinicDropPos,       10.5f);
            SpawnAnchor(root, "sb06_battalgazi_approach",BattalgaziSneakPos + new Vector3(14f, 0f, 12f), 12.0f);
            SpawnAnchor(root, "sb06_stealth_spot",       BattalgaziSneakPos,   5.5f);

            SpawnAnchor(root, "retry_sb01_p", new Vector3(  6.5f, 0.12f,   4.6f), 4f);
            SpawnAnchor(root, "retry_sb01_v", new Vector3( 12.5f, 0.28f,   0.0f), 5f);
            SpawnAnchor(root, "retry_sb02_p", new Vector3( 11.5f, 0.12f,  51.0f), 4f);
            SpawnAnchor(root, "retry_sb02_v", new Vector3(  8.5f, 0.28f,  46.0f), 5f);
            SpawnAnchor(root, "retry_sb03_p", new Vector3( 25.5f, 0.12f,   4.6f), 4f);
            SpawnAnchor(root, "retry_sb03_v", new Vector3( 24.5f, 0.28f,   0.0f), 5f);
            SpawnAnchor(root, "retry_sb04_p", new Vector3(-22.5f, 0.12f, 180.8f), 4f);
            SpawnAnchor(root, "retry_sb04_v", new Vector3(-20.0f, 0.28f, 185.5f), 5f);
        }

        private GameObject SpawnContactNpc(
            Transform parent,
            string anchorId,
            string displayNameTr,
            string displayNameEn,
            Vector3 pos,
            float yaw,
            CharacterArchetype archetype,
            Color shirtCol,
            Color pantsCol,
            out InteractableTrigger triggerOut)
        {
            triggerOut = null;
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            ProceduralHumanoid hum = null;
            if (template != null)
            {
                hum = RealisticCharacterFactory.BuildCharacter(
                    parent,
                    archetype,
                    template,
                    shirtCol,
                    pantsCol,
                    RealisticCharacterFactory.DiverseHairPalette[0],
                    RealisticCharacterFactory.DiverseSkinPalette[1],
                    height: 1.77f);
                if (hum == null) hum = ProceduralHumanoid.CloneVisible(template, parent);
            }

            GameObject go = hum != null ? hum.gameObject : new GameObject(anchorId);
            if (hum == null) go.transform.SetParent(parent, false);
            go.name = $"StoryNPC_SB_{anchorId}";
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            Collider[] oldCols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < oldCols.Length; i++) Destroy(oldCols[i]);
            CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
            cap.radius = 0.32f;
            cap.height = 1.76f;
            cap.center = new Vector3(0f, 0.88f, 0f);
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(go);
            hum?.SetLocomotion(0f, true, 0f);

            WorldAnchor anchor = go.AddComponent<WorldAnchor>();
            anchor.Configure(anchorId, 3.4f, Vector3.zero);
            InteractableTrigger trig = go.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.Npc, anchorId, "ui.btn.talk", 3.5f);
            trig.SetCustomPrompt($"Konuş: {displayNameTr}", $"Talk: {displayNameEn}");
            triggerOut = trig;
            return go;
        }

        private GameObject SpawnDetailedPalletProp(Transform parent, string anchorId, Vector3 pos, string promptTr, string promptEn)
        {
            GameObject go = CreateMissionPropShell(parent, anchorId, pos, InteractableKind.PickupPackage, promptTr, promptEn);
            AddPart("PalletBase", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.05f, 0f), new Vector3(1.02f, 0.08f, 0.84f), _crateWoodMat);
            AddPart("CrateBottomL", PrimitiveType.Cube, go.transform, new Vector3(-0.22f, 0.25f, 0f), new Vector3(0.44f, 0.32f, 0.62f), _crateWoodMat);
            AddPart("CrateBottomR", PrimitiveType.Cube, go.transform, new Vector3( 0.24f, 0.23f, 0.02f), new Vector3(0.42f, 0.28f, 0.58f), _crateWoodMat);
            AddPart("CrateTop", PrimitiveType.Cube, go.transform, new Vector3(-0.02f, 0.52f, 0f), new Vector3(0.50f, 0.24f, 0.48f), _crateWoodMat);
            AddPart("CargoStrap", PrimitiveType.Cube, go.transform, new Vector3(-0.02f, 0.36f, 0f), new Vector3(0.94f, 0.58f, 0.045f), _strapBlueMat);
            AddPart("HazardTriangle", PrimitiveType.Cube, go.transform, new Vector3(0.68f, 0.18f, 0.36f), new Vector3(0.24f, 0.28f, 0.04f), _hazardRedMat);
            go.SetActive(false);
            return go;
        }

        private GameObject SpawnVelvetBohcaProp(Transform parent, string anchorId, Vector3 pos, string promptTr, string promptEn)
        {
            GameObject go = CreateMissionPropShell(parent, anchorId, pos, InteractableKind.PickupPackage, promptTr, promptEn);
            AddPart("VelvetBundle", PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.56f, 0.36f, 0.50f), _parcelClothMat);
            AddPart("GoldRibbonA", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.23f, 0f), new Vector3(0.58f, 0.37f, 0.055f), _ringGoldMat);
            AddPart("GoldRibbonB", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.23f, 0f), new Vector3(0.055f, 0.37f, 0.52f), _ringGoldMat);
            AddPart("TopKnot", PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.42f, 0f), new Vector3(0.16f, 0.10f, 0.16f), _ringGoldMat);
            go.SetActive(false);
            return go;
        }

        private GameObject SpawnToolboxProp(Transform parent, string anchorId, Vector3 pos, string promptTr, string promptEn)
        {
            GameObject go = CreateMissionPropShell(parent, anchorId, pos, InteractableKind.PickupPackage, promptTr, promptEn);
            AddPart("ToolboxChest", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.19f, 0f), new Vector3(0.58f, 0.28f, 0.30f), _toolboxRedMat);
            AddPart("SteelHandle", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.36f, 0f), new Vector3(0.32f, 0.04f, 0.04f), _steelMat);
            AddPart("LatchL", PrimitiveType.Cube, go.transform, new Vector3(-0.16f, 0.22f, 0.155f), new Vector3(0.05f, 0.08f, 0.02f), _steelMat);
            AddPart("LatchR", PrimitiveType.Cube, go.transform, new Vector3( 0.16f, 0.22f, 0.155f), new Vector3(0.05f, 0.08f, 0.02f), _steelMat);
            go.SetActive(false);
            return go;
        }

        private GameObject SpawnStalledBreakdownCarProp(Transform parent, string anchorId, Vector3 pos, string promptTr, string promptEn)
        {
            GameObject go = CreateMissionPropShell(parent, anchorId, pos, InteractableKind.InspectObject, promptTr, promptEn, radius: 4.2f);
            AddPart("Chassis", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.52f, 0f), new Vector3(1.78f, 0.56f, 3.85f), _stalledCarMat, withCollider: true);
            AddPart("Cabin", PrimitiveType.Cube, go.transform, new Vector3(0f, 1.06f, -0.22f), new Vector3(1.56f, 0.56f, 2.05f), _stalledCarMat);
            // Open raised hood so Deniz works directly on the exposed engine block!
            GameObject openHood = AddPart("RaisedHood", PrimitiveType.Cube, go.transform, new Vector3(0f, 1.18f, 1.25f), new Vector3(1.62f, 0.06f, 1.15f), _stalledCarMat);
            openHood.transform.localRotation = Quaternion.Euler(-42f, 0f, 0f);
            AddPart("EngineBlock", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.72f, 1.35f), new Vector3(0.88f, 0.34f, 0.76f), _steelMat);
            AddPart("HazardTriangleRear", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.18f, -2.65f), new Vector3(0.28f, 0.28f, 0.04f), _hazardRedMat);
            go.SetActive(false);
            return go;
        }

        private GameObject SpawnLedgerProp(Transform parent, string anchorId, Vector3 pos, string promptTr, string promptEn)
        {
            GameObject go = CreateMissionPropShell(parent, anchorId, pos, InteractableKind.PickupPackage, promptTr, promptEn);
            AddPart("CrateStand", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.62f, 0.42f, 0.48f), _crateWoodMat);
            AddPart("LedgerCover", PrimitiveType.Cube, go.transform, new Vector3(0f, 0.46f, 0f), new Vector3(0.34f, 0.06f, 0.44f), _parcelClothMat);
            AddPart("BrassSpine", PrimitiveType.Cube, go.transform, new Vector3(-0.16f, 0.46f, 0f), new Vector3(0.04f, 0.065f, 0.44f), _ringGoldMat);
            go.SetActive(false);
            return go;
        }

        private GameObject CreateMissionPropShell(
            Transform parent,
            string anchorId,
            Vector3 pos,
            InteractableKind kind,
            string promptTr,
            string promptEn,
            float radius = 3.5f)
        {
            GameObject go = new GameObject($"MissionProp_{anchorId}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "HighlightRing";
            pad.transform.SetParent(go.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            pad.transform.localScale = new Vector3(1.35f, 0.025f, 1.35f);
            Collider pc = pad.GetComponent<Collider>();
            if (pc != null) Destroy(pc);
            MeshRenderer pmr = pad.GetComponent<MeshRenderer>();
            if (pmr != null)
            {
                pmr.sharedMaterial = _ringGoldMat;
                pmr.shadowCastingMode = ShadowCastingMode.Off;
            }

            WorldAnchor anchor = go.AddComponent<WorldAnchor>();
            anchor.Configure(anchorId, radius, Vector3.zero);
            InteractableTrigger trig = go.AddComponent<InteractableTrigger>();
            trig.Configure(kind, anchorId, "ui.btn.interact", radius);
            trig.SetCustomPrompt(promptTr, promptEn);
            return go;
        }

        private static GameObject AddPart(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool withCollider = false)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;
            p.transform.localScale = localScale;
            if (!withCollider)
            {
                Collider c = p.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            MeshRenderer mr = p.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return p;
        }

        private static void SpawnAnchor(Transform parent, string id, Vector3 pos, float radius)
        {
            GameObject go = new GameObject($"Anchor_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            WorldAnchor a = go.AddComponent<WorldAnchor>();
            a.Configure(id, radius, Vector3.zero);
        }

        // =====================================================================
        // 4. EVENT SYNC — CONSISTENT PROPS, WITNESSES, PASSENGERS & MARKERS
        // =====================================================================
        private void BindEvents()
        {
            if (_subscribed) return;
            MissionManager mm = MissionManager.Instance;
            if (mm != null)
            {
                mm.OnObjectiveChanged += HandleObjectiveChanged;
                mm.OnEnteredFreeRoam += HandleStateReset;
                mm.OnMissionCancelled += HandleMissionCancelledOrRetried;
                mm.OnMissionRetried += HandleMissionCancelledOrRetried;
                mm.OnMissionCompleted += HandleMissionCompleted;
            }
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandlePlayerInteracted;
            }
            _subscribed = true;
        }

        private void UnbindEvents()
        {
            if (!_subscribed) return;
            MissionManager mm = MissionManager.Instance;
            if (mm != null)
            {
                mm.OnObjectiveChanged -= HandleObjectiveChanged;
                mm.OnEnteredFreeRoam -= HandleStateReset;
                mm.OnMissionCancelled -= HandleMissionCancelledOrRetried;
                mm.OnMissionRetried -= HandleMissionCancelledOrRetried;
                mm.OnMissionCompleted -= HandleMissionCompleted;
            }
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandlePlayerInteracted;
            }
            _subscribed = false;
        }

        private void HandleObjectiveChanged(MissionData _, MissionStepData __) => SyncWorldState();
        private void HandleStateReset()
        {
            ClearVehicleAttachments();
            SyncWorldState();
        }
        private void HandleMissionCancelledOrRetried(MissionData _)
        {
            ClearVehicleAttachments();
            SyncWorldState();
        }
        private void HandleMissionCompleted(MissionData _)
        {
            ClearVehicleAttachments();
            SyncWorldState();
        }

        private void HandlePlayerInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            MissionManager mm = MissionManager.Instance;
            if (mm == null || mm.IsDialoguePlaying || mm.IsFailed) return;

            if (mm.IsInFreeRoam)
            {
                if (trig == _muratTrigger)
                {
                    StartOrChatWithContact(Mission1Id, "Bakkal Murat Abi",
                        "Sağ olasın Deniz, raflar dolup taştı! Komşularımız her zaman senin iyiliğini konuşuyor.",
                        "Thanks again Deniz, our shelves are full! Neighbors all down the street speak highly of you.");
                }
                else if (trig == _salihTrigger)
                {
                    if (!SaveManager.Instance.IsMissionCompleted(Mission1Id))
                    {
                        mm.ShowQuickNpcDialogue("Çaycı Salih Usta",
                            LocalizationService.IsEnglish
                                ? "Welcome Deniz! Help Grocer Murat at Bakkal No:58 first, then swing by my tea stand!"
                                : "Hoş geldin Deniz! Önce Selman Bakkal No:58 önünde Murat Abi'nin acil sevkiyatına el at, sonra çayımı içmeye gel!");
                        return;
                    }
                    if (!SaveManager.Instance.IsMissionCompleted(Mission2Id))
                    {
                        StartChainMissionFromContact(Mission2Id);
                        return;
                    }
                    if (SaveManager.Instance.IsMissionCompleted(Mission5Id) && !SaveManager.Instance.IsMissionCompleted(Mission6Id))
                    {
                        StartChainMissionFromContact(Mission6Id);
                        return;
                    }
                    mm.ShowQuickNpcDialogue("Çaycı Salih Usta",
                        LocalizationService.IsEnglish
                            ? "You stood up for every family on this street Deniz — tea is on the house forever!"
                            : "Bu mahallenin alınterine sahip çıktın Deniz, semaver kaynadıkça çayın benden!");
                }
                else if (trig == _serhatTrigger)
                {
                    if (!SaveManager.Instance.IsMissionCompleted(Mission2Id))
                    {
                        mm.ShowQuickNpcDialogue("Komşu Serhat Abi",
                            LocalizationService.IsEnglish
                                ? "Hey Deniz! My car's still on the lift — finish helping Murat and Salih first, then I'll need a lift!"
                                : "Selam Deniz! Usta arabayı henüz indirmedi; önce Murat Abi ile Salih Usta'nın işini hallet, sonra beni yetiştirirsin!");
                        return;
                    }
                    StartOrChatWithContact(Mission3Id, "Komşu Serhat Abi",
                        "Sayende kooperatif evrakını da Gölet buluşmasını da dakikasında yetiştirdik Deniz, var olasın!",
                        "Thanks to you I made both the cooperative signing and the Lake meeting right on time Deniz!");
                }
                else if (trig == _yakupTrigger)
                {
                    if (!SaveManager.Instance.IsMissionCompleted(Mission3Id))
                    {
                        mm.ShowQuickNpcDialogue("Fırıncı Yakup Usta",
                            LocalizationService.IsEnglish
                                ? "Morning Deniz! Finish helping our neighbors on Selman St first, then come by the Stone Bakery!"
                                : "Hayırlı günler Deniz! Önce Selman Sokağı'ndaki esnafın acil işlerini tamamla, sonra Taş Fırın'a uğra!");
                        return;
                    }
                    StartOrChatWithContact(Mission4Id, "Fırıncı Yakup Usta",
                        "Sabah tezgâhını kurtardığın günü hiç unutmayacağız Deniz — sıcak pidemiz her zaman hazır!",
                        "We'll never forget how you saved our morning bake Deniz — fresh bread's always waiting for you!");
                }
                else if (trig == _ustabasiTrigger)
                {
                    if (!SaveManager.Instance.IsMissionCompleted(Mission4Id))
                    {
                        mm.ShowQuickNpcDialogue("Ustabaşı Cevdet Abi",
                            LocalizationService.IsEnglish
                                ? "Hey Deniz! Once you help Baker Yakup on Havadis St, come back to No:73 for roadside duty!"
                                : "Kolay gelsin Deniz! Havadis Sokağı'nda Fırıncı Yakup Usta'ya el attıktan sonra No:73'e gel, yol yardım işi var!");
                        return;
                    }
                    StartOrChatWithContact(Mission5Id, "Ustabaşı Cevdet Abi",
                        "Seyyid Kutup'ta kaput altında çıkardığın ustalık dillere destan Deniz, helal olsun!",
                        "That roadside engine repair you pulled off on Seyyid Kutup Ave was pure craftsmanship Deniz!");
                }
            }
        }

        private void StartOrChatWithContact(string missionId, string speaker, string doneTr, string doneEn)
        {
            MissionManager mm = MissionManager.Instance;
            if (mm == null) return;

            if (SaveManager.Instance != null && SaveManager.Instance.IsMissionCompleted(missionId))
            {
                mm.ShowQuickNpcDialogue(speaker, LocalizationService.IsEnglish ? doneEn : doneTr);
                return;
            }

            StartChainMissionFromContact(missionId);
        }

        public void StartChainMissionFromContact(string missionId)
        {
            MissionManager mm = MissionManager.Instance;
            if (mm == null) return;

            if (OurWorld.Jobs.JobManager.Instance != null && OurWorld.Jobs.JobManager.Instance.HasActiveJob)
            {
                OurWorld.Jobs.JobManager.Instance.CancelActiveJob(silent: true);
            }

            if (!mm.JumpToMissionById(missionId)) return;

            GameFeelAudio.PlayUiClick();
            SyncWorldState();

            MissionStepData step = mm.CurrentStep;
            if (step != null && step.stepType == MissionStepType.TalkToNpc)
            {
                InteractableTrigger contactTrig = missionId == Mission1Id ? _muratTrigger
                    : (missionId == Mission2Id || missionId == Mission6Id ? _salihTrigger
                    : (missionId == Mission3Id ? _serhatTrigger
                    : (missionId == Mission4Id ? _yakupTrigger : _ustabasiTrigger)));

                if (contactTrig != null && PlayerModeController.Instance != null)
                {
                    float dist = Vector3.Distance(PlayerModeController.Instance.ActiveWorldPosition, contactTrig.transform.position);
                    if (dist <= 5.5f && step.dialogueAsset != null)
                    {
                        mm.TryTriggerStepInteraction(contactTrig);
                    }
                }
            }
        }

        private void SyncWorldState()
        {
            MissionManager mm = MissionManager.Instance;
            string activeId = (mm != null && mm.ActiveMission != null && !mm.IsInFreeRoam) ? mm.ActiveMission.missionId : string.Empty;
            int stepNum = mm != null ? mm.CurrentStepNumber : 0;

            SetActiveSafe(_wholesaleCrateObj, activeId == Mission1Id && stepNum >= 3 && stepNum <= 4);
            SetActiveSafe(_witnessNpcObj,     activeId == Mission2Id && stepNum == 2);
            SetActiveSafe(_lostParcelObj,     activeId == Mission2Id && stepNum >= 2 && stepNum <= 3);
            SetActiveSafe(_bakeryCratesObj,   activeId == Mission4Id && stepNum == 2);
            SetActiveSafe(_mechanicToolboxObj,activeId == Mission5Id && stepNum == 2);
            SetActiveSafe(_stalledSedanPropObj, activeId == Mission5Id && stepNum >= 3 && stepNum <= 5);
            SetActiveSafe(_veresiyeLedgerObj, activeId == Mission6Id && stepNum >= 3 && stepNum <= 5);
            SetActiveSafe(_goletMuratNpcObj,  activeId == Mission6Id && stepNum >= 6);

            // Hide Serhat Abi on sidewalk while he is seated inside the player's car!
            bool serhatAboardCar = activeId == Mission3Id && stepNum >= 3;
            SetActiveSafe(_serhatNpcObj, !serhatAboardCar);

            // Golden street Mission Start Ring + dynamic prompts in Free Roam
            bool inFreeRoam = mm != null && mm.IsInFreeRoam && !mm.IsFailed;
            string nextChainId = inFreeRoam ? GetNextAvailableChainMissionId() : string.Empty;

            if (_missionStartRing != null)
            {
                if (!string.IsNullOrEmpty(nextChainId))
                {
                    Vector3 ringPos = nextChainId == Mission1Id ? MuratNpcPos
                        : (nextChainId == Mission2Id || nextChainId == Mission6Id ? SalihNpcPos
                        : (nextChainId == Mission3Id ? SerhatNpcPos
                        : (nextChainId == Mission4Id ? YakupNpcPos : KemalRoadsidePos)));
                    _missionStartRing.transform.position = new Vector3(ringPos.x, 0.05f, ringPos.z);
                    if (!_missionStartRing.activeSelf) _missionStartRing.SetActive(true);
                }
                else if (_missionStartRing.activeSelf)
                {
                    _missionStartRing.SetActive(false);
                }
            }

            if (_muratTrigger != null)
            {
                if (nextChainId == Mission1Id)
                    _muratTrigger.SetCustomPrompt("★ Görevi Başlat: Acil Sevkiyat (+350 ₺)", "★ Start Mission: Urgent Delivery (+350 ₺)");
                else
                    _muratTrigger.SetCustomPrompt("Konuş: Bakkal Murat Abi", "Talk: Grocer Murat");
            }

            if (_salihTrigger != null)
            {
                if (nextChainId == Mission2Id)
                    _salihTrigger.SetCustomPrompt("★ Görevi Başlat: Kayıp Emanet (+500 ₺)", "★ Start Mission: Lost Parcel (+500 ₺)");
                else if (nextChainId == Mission6Id)
                    _salihTrigger.SetCustomPrompt("★ Görevi Başlat: Veresiye Defteri (+1100 ₺)", "★ Start Mission: Neighborhood Ledger (+1100 ₺)");
                else
                    _salihTrigger.SetCustomPrompt("Konuş: Çaycı Salih Usta", "Talk: Tea Master Salih");
            }

            if (_serhatTrigger != null)
            {
                if (nextChainId == Mission3Id)
                    _serhatTrigger.SetCustomPrompt("★ Görevi Başlat: Komşuyu Yetiştir (+750 ₺)", "★ Start Mission: Neighbor Escort (+750 ₺)");
                else
                    _serhatTrigger.SetCustomPrompt("Konuş: Komşu Serhat Abi", "Talk: Neighbor Serhat");
            }

            if (_yakupTrigger != null)
            {
                if (nextChainId == Mission4Id)
                    _yakupTrigger.SetCustomPrompt("★ Görevi Başlat: Taş Fırının Sabah Emeği (+650 ₺)", "★ Start Mission: Stone Bakery Dawn Run (+650 ₺)");
                else
                    _yakupTrigger.SetCustomPrompt("Konuş: Fırıncı Yakup Usta", "Talk: Baker Yakup");
            }

            if (_ustabasiTrigger != null)
            {
                if (nextChainId == Mission5Id)
                    _ustabasiTrigger.SetCustomPrompt("★ Görevi Başlat: Acil Yol Yardımı (+800 ₺)", "★ Start Mission: Roadside Rescue (+800 ₺)");
                else
                    _ustabasiTrigger.SetCustomPrompt("Konuş: Ustabaşı Cevdet Abi", "Talk: Foreman Cevdet");
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }
    }
}
