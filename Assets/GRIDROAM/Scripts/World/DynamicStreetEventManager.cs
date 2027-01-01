using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    public enum StreetEventKind
    {
        StrandedDriver = 0,     // Yolda kalan sürücüye akü/çekici yardımı
        LostCatRescue = 1,      // Kaçan kediyi yakala -> sahibine götür
        MarketFlashSale = 2,    // Pazarda anlık %50 indirim saati + sepet
        UrgentPharmacy = 3,     // Acil eczane / kurye teslimatı (süreli)
        StreetMusician = 4,     // Sokak müzisyeni performansı (enerji + moral)
        DroppedGrocery = 5,     // Komşunun düşen pazar poşeti
        LostLuggage = 6
    }

    /// <summary>
    /// Living-city dynamic street events across all Sultanbeyli & Hamidiye avenues:
    /// - Stranded motorist battery jump-start (smoking hood + flashing hazards)
    /// - Escaped stray cat pickup & two-stage return to owner's doorstep
    /// - Market flash-sale hour (active 50% store discount buff + fresh bag)
    /// - Urgent pharmacy medicine courier delivery (two-stage timed run)
    /// - Street musician live acoustic performance (music burst + energy/rep boost)
    /// - Dropped neighborhood grocery help.
    /// </summary>
    public sealed class DynamicStreetEventManager : MonoBehaviour
    {
        public static DynamicStreetEventManager Instance { get; private set; }

        private static readonly Vector3[] SafeSidewalkSpots =
        {
            new Vector3(-52.0f, 0.08f,   4.9f),
            new Vector3( 36.0f, 0.08f,   4.9f),
            new Vector3( 76.0f, 0.08f,  -4.9f),
            new Vector3( 82.0f, 0.08f, -26.5f),
            new Vector3( -6.0f, 0.08f, 131.5f),
            new Vector3( 34.0f, 0.08f, 131.5f),
            new Vector3( 12.0f, 0.08f,  89.6f),
            new Vector3( -8.0f, 0.08f,  51.4f),
            new Vector3(-153.2f,0.08f,  -8.0f),
            new Vector3(-90.2f, 0.08f,  42.0f),
            new Vector3( -8.0f, 0.08f, -71.5f),
            new Vector3(-22.0f, 0.08f,-119.6f),
            new Vector3(  8.0f, 0.08f,-151.4f),
            new Vector3(-18.0f, 0.08f, 180.8f),
            new Vector3( 36.0f, 0.08f, 191.2f),
            new Vector3(-14.0f, 0.08f,-180.8f),
            new Vector3( 34.0f, 0.08f,-191.2f),
            new Vector3(-116.0f,0.08f, -58.0f),
            new Vector3(-164.0f,0.08f,   6.0f),
            new Vector3( 150.0f,0.08f,   4.2f),
            new Vector3( 176.0f,0.12f, 184.0f),
            new Vector3( -12.0f,0.12f, 268.0f),
            new Vector3(-178.0f,0.12f, 190.0f),
            new Vector3(-186.0f,0.12f,-176.0f),
            new Vector3( -48.0f,0.12f,-270.0f),
            new Vector3( 234.0f,0.12f,-142.0f),
            // Outer Sultanbeyli Expansion districts
            new Vector3( 366.0f,0.12f, 352.0f), // Aydos Seyir Tepesi
            new Vector3(-356.0f,0.12f, 354.0f), // Sanayi & Drift Pisti
            new Vector3(-368.0f,0.12f,-358.0f), // Paşaköy Sahil & Marina
            new Vector3( 374.0f,0.12f,-364.0f), // Yavuz Selim Fuar Alanı
            // Istanbul Side districts (Anadolu & Avrupa Yakası!)
            new Vector3(-536.0f,0.12f,-164.0f), // Üsküdar Sahili
            new Vector3(-524.0f,0.12f, 202.0f), // Kadıköy Boğa Meydanı
            new Vector3(-546.0f,0.12f, 272.0f), // Moda Sahili
            new Vector3(-798.0f,0.12f,  96.0f), // Beşiktaş Çarşı
            new Vector3(-844.0f,0.12f, 188.0f), // Galata & İstiklal
            new Vector3(-842.0f,0.12f,-184.0f), // Sultanahmet Meydanı
            new Vector3(-928.0f,0.12f,-195.0f)  // Kapalıçarşı
        };

        private float _cooldown = 25f;
        private StreetEventKind? _previousKind;
        private Transform _owner;
        internal bool Gathering => HasActiveEvent && !_inDeliveryStage &&
            (_activeKind == StreetEventKind.StreetMusician || _activeKind == StreetEventKind.MarketFlashSale);
        internal int EventNumber { get; private set; }
        internal bool WaitingForBag(Transform person) => _owner != null && _owner == person && HasActiveEvent;
        private GameObject _activeEventGo;
        private Transform _activeRingTransform;
        private Renderer _hazardRenderer;
        private Vector3 _activeEventPos;
        private Vector3 _deliveryTargetPos;
        private bool _inDeliveryStage;
        private float _activeTimeLeft;
        private StreetEventKind _activeKind;
        private int _activeReward;
        private float _fxTimer;
        private float _flashSaleRemaining;

        private Material _ringMat;
        private Material _deliveryRingMat;
        private Material _propMat;
        private Material _carBodyMat;
        private Material _hazardOnMat;
        private Material _hazardOffMat;
        private Material _medMat;

        public bool HasActiveEvent => _activeEventGo != null;
        public StreetEventKind ActiveKind => _activeKind;
        public Vector3 ActiveEventTargetPos => _inDeliveryStage ? _deliveryTargetPos : _activeEventPos;
        public float ActiveTimeRemaining => _activeTimeLeft;
        public bool IsFlashSaleActive => _flashSaleRemaining > 0f;
        public float FlashSaleRemaining => _flashSaleRemaining;
        public static float GetMarketDiscountMultiplier() =>
            Instance != null && Instance.IsFlashSaleActive ? 0.5f : 1.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            if (Instance != null) return;
            GameObject go = new GameObject("Hamidiye_DynamicStreetEvents");
            go.AddComponent<DynamicStreetEventManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            _ringMat = MakeMat(sh, new Color(0.20f, 0.90f, 0.84f), new Color(0.16f, 0.82f, 0.78f) * 0.9f);
            _deliveryRingMat = MakeMat(sh, new Color(1.0f, 0.78f, 0.20f), new Color(1.0f, 0.70f, 0.14f) * 1.1f);
            _propMat = MakeMat(sh, new Color(0.92f, 0.56f, 0.20f));
            _carBodyMat = MakeMat(sh, new Color(0.76f, 0.22f, 0.24f));
            _hazardOnMat = MakeMat(sh, new Color(1.0f, 0.66f, 0.08f), new Color(1.0f, 0.55f, 0.05f) * 2.2f);
            _hazardOffMat = MakeMat(sh, new Color(0.32f, 0.20f, 0.08f));
            _medMat = MakeMat(sh, new Color(0.96f, 0.96f, 0.98f), new Color(0.92f, 0.16f, 0.18f) * 0.45f);
        }

        private static Material MakeMat(Shader sh, Color col, Color? emissive = null)
        {
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (emissive.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emissive.Value);
            }
            return m;
        }

        private void OnDestroy()
        {
            if (_ringMat != null) Destroy(_ringMat);
            if (_deliveryRingMat != null) Destroy(_deliveryRingMat);
            if (_propMat != null) Destroy(_propMat);
            if (_carBodyMat != null) Destroy(_carBodyMat);
            if (_hazardOnMat != null) Destroy(_hazardOnMat);
            if (_hazardOffMat != null) Destroy(_hazardOffMat);
            if (_medMat != null) Destroy(_medMat);
            if (Instance == this) Instance = null;
        }

        public string GetActiveEventTitle(bool en)
        {
            if (!HasActiveEvent) return en ? "No active street event" : "Aktif sokak olayı yok";
            return _activeKind switch
            {
                StreetEventKind.LostLuggage => _inDeliveryStage
                    ? (en ? "Return the suitcase" : "Valizi teslim et")
                    : (en ? "Lost suitcase" : "Unutulmuş valiz"),
                StreetEventKind.StrandedDriver => en ? "Stranded Motorist (Battery/Tow Help)" : "Yolda Kalan Sürücü (Akü/Çekici Yardımı)",
                StreetEventKind.LostCatRescue => _inDeliveryStage
                    ? (en ? "Return Lost Cat to Owner" : "Kaçan Kediyi Sahibine Teslim Et")
                    : (en ? "Lost Cat Nearby (Rescue!)" : "Kaçan Kedi Yakında (Kurtar!)"),
                StreetEventKind.MarketFlashSale => en ? "Market 50% Flash Sale Hour!" : "Pazarda Anlık %50 İndirim Saati!",
                StreetEventKind.UrgentPharmacy => _inDeliveryStage
                    ? (en ? "Deliver Urgent Medicine!" : "Acil İlacı Adrese Teslim Et!")
                    : (en ? "Urgent Pharmacy Pickup!" : "Acil Eczane Kuryesi Bekleniyor!"),
                StreetEventKind.StreetMusician => en ? "Street Musician Performance" : "Sokak Müzisyeni Canlı Performansı",
                _ => en ? "Neighbor Dropped Grocery Bag" : "Komşunun Pazar Poşeti Düştü"
            };
        }

        public bool ForceSpawnEventNearPlayer(StreetEventKind? forcedKind = null)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return false;
            ClearActiveEvent();
            return TrySpawnNearbyEvent(mode.ActiveWorldPosition, forcedKind, allowAnyDistance: true);
        }

        private void Update()
        {
            if (_flashSaleRemaining > 0f)
            {
                _flashSaleRemaining = Mathf.Max(0f, _flashSaleRemaining - Time.deltaTime);
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.IsModalLocked) return;

            if (_activeEventGo != null)
            {
                _activeTimeLeft -= Time.deltaTime;
                float pulse = 1.0f + Mathf.Sin(Time.time * 4.5f) * 0.14f;
                if (_activeRingTransform != null)
                {
                    _activeRingTransform.localScale = new Vector3(1.75f * pulse, 0.025f, 1.75f * pulse);
                }

                if (_hazardRenderer != null)
                {
                    bool blink = (Mathf.FloorToInt(Time.time * 3.5f) % 2) == 0;
                    _hazardRenderer.sharedMaterial = blink ? _hazardOnMat : _hazardOffMat;
                }

                _fxTimer -= Time.deltaTime;
                if (_fxTimer <= 0f)
                {
                    _fxTimer = _activeKind == StreetEventKind.StreetMusician ? 0.9f : 1.3f;
                    if (_activeKind == StreetEventKind.StrandedDriver)
                    {
                        GameFeelAudio.SpawnBurst(_activeEventPos + new Vector3(0f, 1.15f, 0.9f), new Color(0.75f, 0.78f, 0.82f), 4, 0.35f);
                    }
                    else if (_activeKind == StreetEventKind.StreetMusician)
                    {
                        GameFeelAudio.SpawnBurst(_activeEventPos + Vector3.up * 1.65f, new Color(0.98f, 0.80f, 0.24f), 5, 0.55f);
                    }
                }

                Vector3 targetPos = ActiveEventTargetPos;
                Vector3 diff = mode.ActiveWorldPosition - targetPos;
                diff.y = 0f;
                if (_owner != null && (!_owner.gameObject.activeInHierarchy ||
                    (_owner.position - targetPos).sqrMagnitude > 4f))
                {
                    _owner = null;
                    PlayerModeController.Instance.RaiseStatusMessage(LocalizationService.IsEnglish
                        ? "They had to leave. Leave the case at the marked meeting point."
                        : "Yolcu ayrılmak zorunda kaldı. Valizi işaretli buluşma noktasına bırak.");
                }
                float reachSq = mode.IsDriving ? 14.5f : 6.25f;
                if (diff.sqrMagnitude <= reachSq && (_activeKind != StreetEventKind.LostLuggage ||
                    (!mode.IsDriving && Mathf.Abs(mode.ActiveWorldPosition.y - targetPos.y) < 2f &&
                     NpcPathPlanner.LineFree(mode.transform, mode.ActiveWorldPosition, targetPos, out _))))
                {
                    HandleReachedEventPoint();
                    return;
                }

                if (_activeTimeLeft <= 0f)
                {
                    ClearActiveEvent();
                    _cooldown = Random.Range(40f, 70f);
                }
                return;
            }

            if (MissionManager.Instance != null && MissionManager.Instance.IsDialoguePlaying) return;
            if (JobManager.Instance != null && JobManager.Instance.HasActiveJob) return;

            _cooldown -= Time.deltaTime;
            if (_cooldown > 0f) return;

            TrySpawnNearbyEvent(mode.ActiveWorldPosition, null, allowAnyDistance: false);
        }

        public static bool Eligible(StreetEventKind kind, StreetEventKind? previous, float hour, bool raining, bool saleActive)
        {
            if (previous == kind) return false;
            if (kind == StreetEventKind.StreetMusician) return !raining && hour >= 10f && hour < 22f;
            if (kind == StreetEventKind.MarketFlashSale && saleActive) return false;
            if (kind == StreetEventKind.MarketFlashSale || kind == StreetEventKind.DroppedGrocery)
                return hour >= 7f && hour < 20f;
            return true;
        }

        private StreetEventKind ChooseEvent()
        {
            float hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;
            bool raining = NeighborhoodWeatherSystem.Instance != null &&
                NeighborhoodWeatherSystem.Instance.CurrentWeather == NeighborhoodWeatherState.SummerShower;
            // Reservoir sampling keeps all eligible events equally likely without a temporary list.
            StreetEventKind choice = StreetEventKind.StrandedDriver;
            int count = 0;
            for (int i = 0; i <= (int)StreetEventKind.LostLuggage; i++)
            {
                var kind = (StreetEventKind)i;
                if (!Eligible(kind, _previousKind, hour, raining, IsFlashSaleActive)) continue;
                if (Random.Range(0, ++count) == 0) choice = kind;
            }
            return choice;
        }

        private bool TrySpawnNearbyEvent(Vector3 playerPos, StreetEventKind? forcedKind, bool allowAnyDistance)
        {
            Vector3 bestSpot = Vector3.zero;
            float bestDist = float.MaxValue;
            bool found = false;

            for (int i = 0; i < SafeSidewalkSpots.Length; i++)
            {
                float d = Vector3.Distance(playerPos, SafeSidewalkSpots[i]);
                float maxD = allowAnyDistance ? 450f : 78f;
                if (d >= 16f && d <= maxD && d < bestDist)
                {
                    bestDist = d;
                    bestSpot = SafeSidewalkSpots[i];
                    found = true;
                }
            }

            // The list covers the squares; everywhere else something can happen on any pavement.
            if (!found) found = NpcPathPlanner.OpenSpot(transform, playerPos, 26f, 60f, out bestSpot);

            if (!found)
            {
                _cooldown = 22f;
                return false;
            }

            _activeKind = forcedKind ?? ChooseEvent();
            _previousKind = _activeKind;
            EventNumber++;
            _inDeliveryStage = false;
            _activeEventPos = bestSpot;
            _activeTimeLeft = 75f;
            _activeReward = _activeKind switch
            {
                StreetEventKind.LostLuggage => 110,
                StreetEventKind.StrandedDriver => 125,
                StreetEventKind.LostCatRescue => 135,
                StreetEventKind.MarketFlashSale => 90,
                StreetEventKind.UrgentPharmacy => 155,
                StreetEventKind.StreetMusician => 45,
                _ => 75
            };

            BuildEventVisual(bestSpot, isDeliveryRing: false);

            bool en = LocalizationService.IsEnglish;
            string msg = _activeKind switch
            {
                StreetEventKind.LostLuggage => en
                    ? "A passenger left a suitcase behind. Pick it up on foot and return it (+110 ₺)."
                    : "Bir yolcu valizini unutmuş. Yaya olarak alıp teslim et (+110 ₺).",
                StreetEventKind.StrandedDriver => en
                    ? "🚗 Street Event: Stranded motorist nearby with smoke & hazards! Give a battery jump (+125 ₺)."
                    : "🚗 Sokak Olayı: Yakında yolda kalmış bir sürücü var! Akü takviyesi & çekici yardımı yap (+125 ₺).",
                StreetEventKind.LostCatRescue => en
                    ? "🐱 Street Event: A runaway house cat was spotted nearby! Rescue and return it (+135 ₺)."
                    : "🐱 Sokak Olayı: Kaçan bir ev kedisi yakında görüldü! Yakalayıp sahibine götür (+135 ₺).",
                StreetEventKind.MarketFlashSale => en
                    ? "🏷️ Flash Sale Hour! Visit the glowing market stall for 2-min 50% off + fresh bag!"
                    : "🏷️ Pazarda Anlık İndirim Saati! Parlayan tezgâha uğra: 2 dk %50 indirim + taze sepet!",
                StreetEventKind.UrgentPharmacy => en
                    ? "💊 Urgent Pharmacy Courier: Pick up the emergency medicine nearby for a timed bonus (+155 ₺)!"
                    : "💊 Acil Eczane Kuryesi: Yakındaki acil ilacı alıp adrese yetiştir (+155 ₺)!",
                StreetEventKind.StreetMusician => en
                    ? "🎸 Street Musician live nearby! Drop by to enjoy the music (+30 Energy & +25 Rep)."
                    : "🎸 Yakında sokak müzisyeni çalıyor! Dinlemek ve bahşiş için uğra (+30 Enerji & +25 Saygınlık).",
                _ => en
                    ? "🛍️ Neighborhood Event: A neighbor dropped a grocery bag nearby! Help out (+75 ₺)."
                    : "🛍️ Mahalle Olayı: Yakında bir komşunun pazar poşeti düştü! Yardım et (+75 ₺)."
            };

            PlayerModeController.Instance?.RaiseStatusMessage(msg);
            PhonePanelController.Instance?.SetCustomWaypoint(bestSpot);
            return true;
        }

        private void BuildEventVisual(Vector3 pos, bool isDeliveryRing)
        {
            if (_activeEventGo != null) Destroy(_activeEventGo);
            _hazardRenderer = null;

            _activeEventGo = new GameObject("DynamicStreetEvent_Active");
            _activeEventGo.transform.SetParent(transform, false);
            _activeEventGo.transform.position = pos;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "EventRing";
            ring.transform.SetParent(_activeEventGo.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            ring.transform.localScale = new Vector3(1.75f, 0.025f, 1.75f);
            _activeRingTransform = ring.transform;
            Destroy(ring.GetComponent<Collider>());
            Renderer rr = ring.GetComponent<Renderer>();
            if (rr != null) { rr.sharedMaterial = isDeliveryRing ? _deliveryRingMat : _ringMat; rr.shadowCastingMode = ShadowCastingMode.Off; }

            if (isDeliveryRing)
            {
                // Tall golden beacon pillar for drop-off point
                GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beacon.transform.SetParent(_activeEventGo.transform, false);
                beacon.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                beacon.transform.localScale = new Vector3(0.26f, 1.4f, 0.26f);
                Destroy(beacon.GetComponent<Collider>());
                beacon.GetComponent<Renderer>().sharedMaterial = _deliveryRingMat;
                return;
            }

            switch (_activeKind)
            {
                case StreetEventKind.StrandedDriver:
                    // Realistic stranded vehicle with roadside hazard warning triangle, jerrycan & blinking amber hazard strip
                    GameObject strandedCar = OurWorld.Vehicle.VehicleRig.Display(
                        _activeEventGo.transform,
                        OurWorld.Vehicle.CoachStyle.Compact,
                        Vector3.zero,
                        Quaternion.identity);
                    if (strandedCar != null)
                    {
                        OurWorldModelLibrary.TintMaterialByKeyword(strandedCar, "BodyPaint", new Color(0.76f, 0.24f, 0.18f));
                        WorldKit.Place("Prop_WarningTriangle", _activeEventGo.transform, new Vector3(0.42f, 0f, -3.15f), 180f);
                        WorldKit.Place("Item_FuelCan", _activeEventGo.transform, new Vector3(1.18f, 0f, 0.85f), 25f);
                    }
                    else
                    {
                        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        body.transform.SetParent(_activeEventGo.transform, false);
                        body.transform.localPosition = new Vector3(0f, 0.56f, 0f);
                        body.transform.localScale = new Vector3(1.75f, 0.62f, 3.65f);
                        Destroy(body.GetComponent<Collider>());
                        body.GetComponent<Renderer>().sharedMaterial = _carBodyMat;
                    }

                    GameObject haz = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    haz.name = "HazardBlinkStrip";
                    haz.transform.SetParent(_activeEventGo.transform, false);
                    haz.transform.localPosition = new Vector3(0f, 0.58f, 2.02f);
                    haz.transform.localScale = new Vector3(1.36f, 0.08f, 0.05f);
                    Destroy(haz.GetComponent<Collider>());
                    _hazardRenderer = haz.GetComponent<Renderer>();
                    _hazardRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _hazardRenderer.sharedMaterial = _hazardOnMat;
                    break;

                case StreetEventKind.LostCatRescue:
                    GameObject cat = OurWorldModelLibrary.InstantiateModel("OW_StreetCat", _activeEventGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, removeColliders: true);
                    if (cat == null)
                    {
                        WorldKit.Place("Prop_PetBowl", _activeEventGo.transform, Vector3.zero, 0f);
                    }
                    break;

                case StreetEventKind.UrgentPharmacy:
                    if (WorldKit.Place("Item_FirstAidCase", _activeEventGo.transform, Vector3.zero, Quaternion.identity, Vector3.one * 1.45f) == null)
                    {
                        GameObject medBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        medBox.transform.SetParent(_activeEventGo.transform, false);
                        medBox.transform.localPosition = new Vector3(0f, 0.34f, 0f);
                        medBox.transform.localScale = new Vector3(0.56f, 0.42f, 0.40f);
                        Destroy(medBox.GetComponent<Collider>());
                        medBox.GetComponent<Renderer>().sharedMaterial = _medMat;
                    }
                    break;

                case StreetEventKind.StreetMusician:
                    if (WorldKit.Place("Street_BuskSet", _activeEventGo.transform, Vector3.zero, 0f) == null)
                    {
                        GameObject amp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        amp.transform.SetParent(_activeEventGo.transform, false);
                        amp.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                        amp.transform.localScale = new Vector3(0.55f, 0.68f, 0.38f);
                        Destroy(amp.GetComponent<Collider>());
                        amp.GetComponent<Renderer>().sharedMaterial = _propMat;
                    }
                    break;

                default:
                    if (WorldKit.Place("Prop_ArrivalLuggage", _activeEventGo.transform, Vector3.zero, 0f) == null)
                    {
                        GameObject prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        prop.transform.SetParent(_activeEventGo.transform, false);
                        prop.transform.localPosition = new Vector3(0f, 0.26f, 0f);
                        prop.transform.localScale = new Vector3(0.48f, 0.38f, 0.38f);
                        Destroy(prop.GetComponent<Collider>());
                        prop.GetComponent<Renderer>().sharedMaterial = _propMat;
                    }
                    break;
            }
        }

        private void HandleReachedEventPoint()
        {
            bool en = LocalizationService.IsEnglish;

            if (!_inDeliveryStage && (_activeKind == StreetEventKind.LostCatRescue || _activeKind == StreetEventKind.UrgentPharmacy || _activeKind == StreetEventKind.LostLuggage))
            {
                _inDeliveryStage = true;
                _activeTimeLeft = 75f;
                string ownerName = null;
                if (_activeKind == StreetEventKind.LostLuggage && IslandCitizensPopulator.Instance != null)
                    _owner = IslandCitizensPopulator.Instance.FindPassenger(_activeEventPos, out ownerName);
                _deliveryTargetPos = _owner != null ? _owner.position : PickDeliverySpot(_activeEventPos);
                if ((_deliveryTargetPos - _activeEventPos).sqrMagnitude < 36f)
                {
                    ClearActiveEvent();
                    _cooldown = 15f;
                    PlayerModeController.Instance?.RaiseStatusMessage(en ? "No safe delivery point nearby." : "Yakında güvenli teslim noktası yok.");
                    return;
                }
                BuildEventVisual(_deliveryTargetPos, isDeliveryRing: true);
                GameFeelAudio.PlayUiClick();
                GameFeelAudio.SpawnBurst(_activeEventPos + Vector3.up * 0.5f, new Color(1.0f, 0.80f, 0.22f), 12, 0.55f);
                PhonePanelController.Instance?.SetCustomWaypoint(_deliveryTargetPos);

                string stageMsg = _activeKind == StreetEventKind.LostCatRescue
                    ? (en ? "🐱 Cat rescued safely! Bring it to the golden owner doorstep beacon!" : "🐱 Kaçan kediyi yakaladın! Şimdi altın işaretteki sahibinin kapısına götür!")
                    : (en ? "💊 Urgent medicine picked up! Rush it to the golden doorstep beacon!" : "💊 Acil ilaç alındı! Altın işaretteki adrese hemen yetiştir!");
                if (_activeKind == StreetEventKind.LostLuggage)
                    stageMsg = _owner != null
                        ? (en ? $"{ownerName} is waiting at the gold marker. Return the case on foot." : $"{ownerName} altın işaretin yanında bekliyor. Valizi yaya olarak teslim et.")
                        : (en ? "Take the case to the marked address on foot." : "Valizi işaretli adrese yaya olarak götür.");
                PlayerModeController.Instance?.RaiseStatusMessage(stageMsg);
                return;
            }

            CompleteEvent();
        }

        private Vector3 PickDeliverySpot(Vector3 from)
        {
            Vector3 best = from;
            float bestScore = float.MaxValue;
            for (int i = 0; i < SafeSidewalkSpots.Length; i++)
            {
                float d = Vector3.Distance(from, SafeSidewalkSpots[i]);
                if (d >= 36f && d <= 95f)
                {
                    float score = Mathf.Abs(d - 55f);
                    if (score < bestScore) { bestScore = score; best = SafeSidewalkSpots[i]; }
                }
            }
            // Out in the districts there was none in reach, and the first of the list, hundreds of metres away in the centre, was taken.
            if (bestScore == float.MaxValue && NpcPathPlanner.OpenSpot(transform, from, 36f, 70f, out Vector3 near)) best = near;
            return best;
        }

        private void CompleteEvent()
        {
            Vector3 burstPos = ActiveEventTargetPos;
            if (_activeKind != StreetEventKind.MarketFlashSale && _activeKind != StreetEventKind.StreetMusician)
                NpcWorldAwareness.NotifyGoodDeed(burstPos, _activeKind.ToString());
            ClearActiveEvent();
            _cooldown = Random.Range(45f, 75f);

            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.Data != null)
            {
                sm.Data.streetEventsHelpedCount++;
                sm.AddMoney(_activeReward);
                sm.Save();
            }

            if (_activeKind == StreetEventKind.MarketFlashSale)
            {
                _flashSaleRemaining = 120f;
                PlayerBackpackInventory.EnsureInstance()?.AddItem("flash_fruit_bag", "İndirim Meyve Sepeti", "Flash Sale Fruit Bag", 1, 24f, 22f, 10f, ConsumeAnimKind.EatFood, ShopPropVisual.FreshFruit);
            }
            else if (_activeKind == StreetEventKind.StreetMusician)
            {
                PlayerNeedsController.Instance?.RestoreEnergy(30f);
            }

            NeighborhoodReputation.AddReputation(25);
            GameFeelAudio.PlayMilestoneFanfare();
            GameFeelAudio.SpawnBurst(burstPos + Vector3.up * 0.45f, new Color(0.24f, 0.92f, 0.82f), count: 16, spread: 0.72f);

            bool en = LocalizationService.IsEnglish;
            string thanks = _activeKind switch
            {
                StreetEventKind.LostLuggage => en
                    ? "Suitcase returned! +110 ₺ and +25 Rep."
                    : "Valizi teslim ettin! +110 ₺ ve +25 saygınlık.",
                StreetEventKind.StrandedDriver => en
                    ? $"🔧 Car battery jump-started! Grateful driver paid +{_activeReward} ₺ & +25 Rep!"
                    : $"🔧 Akü takviyesi başarılı! Sürücü teşekkür edip +{_activeReward} ₺ & +25 Saygınlık verdi!",
                StreetEventKind.LostCatRescue => en
                    ? $"🐱 Cat reunited with its owner! Earned +{_activeReward} ₺ & +25 Rep!"
                    : $"🐱 Kedi sahibine kavuştu! +{_activeReward} ₺ ödül & +25 Saygınlık kazandın!",
                StreetEventKind.MarketFlashSale => en
                    ? $"🏷️ Flash Sale claimed! 50% Market Discount active (2 min) + Fruit Bag +{_activeReward} ₺!"
                    : $"🏷️ İndirim saati aktif! 2 dk boyunca pazar %50 indirimli + Meyve Sepeti +{_activeReward} ₺!",
                StreetEventKind.UrgentPharmacy => en
                    ? $"💊 Urgent medicine delivered on time! +{_activeReward} ₺ & +25 Rep!"
                    : $"💊 Acil ilaç zamanında ulaştırıldı! +{_activeReward} ₺ & +25 Saygınlık!",
                StreetEventKind.StreetMusician => en
                    ? $"🎸 Wonderful Kuzeyyaka Island street acoustic set! +30 Energy, +{_activeReward} ₺ & +25 Rep!"
                    : $"🎸 Harika sokak müziği performansı! +30 Enerji, +{_activeReward} ₺ & +25 Saygınlık!",
                _ => en
                    ? $"🛍️ Helped a neighbor! +{_activeReward} ₺ & +25 Rep!"
                    : $"🛍️ Komşuya yardım ettin! +{_activeReward} ₺ & +25 Saygınlık!"
            };
            PlayerModeController.Instance?.RaiseStatusMessage(thanks);
        }

        private void ClearActiveEvent()
        {
            if (_activeEventGo != null) Destroy(_activeEventGo);
            _owner = null;
            _activeEventGo = null;
            _activeRingTransform = null;
            _hazardRenderer = null;
            _inDeliveryStage = false;
        }
    }
}
