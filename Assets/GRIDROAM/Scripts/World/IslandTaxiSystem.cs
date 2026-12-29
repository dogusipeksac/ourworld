using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Live roaming yellow Istanbul Taxi ("34 TKS 131") cruising Hamidiye & Sultanbeyli avenues.
    /// - Drives smoothly around the city loop with illuminated "TAKSİ" roof sign, checkered side trim & obstacle braking.
    /// - Players can walk up to the live taxi to hop into the driver's seat and immediately start a Taxi shift!
    /// - If the player starts a Taxi job from the Job Board or Phone while driving their own car,
    ///   a magnetic illuminated "TAKSİ" roof sign + checkered taxi trim snaps onto their vehicle until the shift ends!
    /// </summary>
    public sealed partial class IslandTaxiSystem : MonoBehaviour
    {
        public static IslandTaxiSystem Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private static readonly Vector3[] CityRoute =
        {
            new Vector3( -76.0f, 0.25f,   1.6f), // Selman Sk. West
            new Vector3(  36.0f, 0.25f,   1.6f), // Selman Sk. East
            new Vector3(  76.0f, 0.25f,   1.6f), // Selman / East turn
            new Vector3(  76.0f, 0.25f,  44.4f), // Mürşit Cd. East
            new Vector3( -83.4f, 0.25f,  44.4f), // Mürşit / Seyyid Kutup
            new Vector3( -83.4f, 0.25f, -76.2f), // Seyyid Kutup South -> Petrol Yolu Cd.
            new Vector3(-146.4f, 0.25f, -76.2f), // Petrol Yolu Cd. West (south of Atlas AVM, outside parking!)
            new Vector3(-146.4f, 0.25f,   1.6f)  // Eyyubi Cd. North -> Return to Selman Sk.
        };

        private static readonly RaycastHit[] ObstacleHits = new RaycastHit[8];

        private SedanVehicleController _liveTaxi;
        private Rigidbody _liveTaxiRb;
        private GameObject _aiDriverVisual;
        private InteractableTrigger _boardTrigger;
        private int _routeIdx = 1;
        private float _aiSpeed;
        private float _resumeAiTimer;
        private bool _playerDrivingLiveTaxi;

        // Magnetic roof topper attached to player's own car if they start a taxi job in a non-taxi vehicle
        private GameObject _tempPlayerCarTopper;
        private SedanVehicleController _tempTopperHost;

        private readonly List<Material> _mats = new List<Material>(8);
        private Material _taxiYellowMat;
        private Material _taxiBlackMat;
        private Material _taxiGlowMat;
        private bool _subscribed;

        public TransportShift Meter { get; } = new TransportShift();
        private float _fareHour, _expectedKm;
        private SedanVehicleController _meterVehicle;
        private int _customerTier;
        private string _meterText = "";
        private float _nextMeterRefresh;
        private int _shownFare = -1, _shownRating = -1;
        public string MeterText => _meterText;
        public static bool VipUnlocked => SaveManager.Instance?.Data != null &&
            SaveManager.Instance.Data.transportTaxiShifts >= 15 &&
            SaveManager.Instance.Data.transportTaxiRating >= 4.4f;
        public static bool LongDistanceUnlocked => VipUnlocked &&
            SaveManager.Instance.Data.transportTaxiShifts >= 35;

        public void BeginMeter(SedanVehicleController car, Vector3 destination)
        {
            if (car == null) return;
            _meterVehicle = car;
            Meter.Begin(car.transform.position, car);
            _fareHour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;
            _expectedKm = Vector3.Distance(car.transform.position, destination) * 1.45f / 1000f;
            _customerTier = LongDistanceUnlocked && _expectedKm > 0.7f ? 2 :
                VipUnlocked && Random.value < 0.35f ? 1 : 0;
            _shownFare = _shownRating = -1;
            RefreshMeter();
        }

        public int MeterFare => TransportShift.TaxiFare(
            Mathf.Min(Meter.Km, _expectedKm * 1.6f + 0.1f),
            Mathf.Min(Meter.WaitingSeconds, 180f), _fareHour);

        private void RefreshMeter()
        {
            int fare = MeterFare;
            int rating = Mathf.RoundToInt(Meter.Rating * 10f);
            if (fare == _shownFare && rating == _shownRating) return;
            _shownFare = fare;
            _shownRating = rating;
            bool en = LocalizationService.IsEnglish;
            string customer = _customerTier == 2 ? (en ? "Long-distance" : "Uzun mesafe") :
                _customerTier == 1 ? "VIP" : (en ? "Standard" : "Standart");
            string mood = rating >= 43 ? (en ? "Happy" : "Memnun") :
                rating >= 30 ? (en ? "Uneasy" : "Tedirgin") : (en ? "Upset" : "Rahatsız");
            _meterText = en ? $"{customer} · Meter {fare} ₺ · {mood} ★{rating / 10f:0.0}" :
                $"{customer} · Taksimetre {fare} ₺ · {mood} ★{rating / 10f:0.0}";
        }

        public int QuoteCompletedFare()
        {
            if (!Meter.Active) return 0;
            if (Meter.Km > _expectedKm * 1.35f + 0.08f)
                Meter.AdjustRating(-Mathf.Min(2f, (Meter.Km - _expectedKm) * 3f));
            int tip = Meter.Rating >= 4.5f ? 18 + _customerTier * 20 :
                Meter.Rating >= 3.5f ? 8 : 0;
            return Mathf.Clamp(MeterFare + tip, 55, 260);
        }

        public string CompleteMeter(int actualGross)
        {
            if (!Meter.Active) return "";
            Meter.RecordGross(actualGross);
            string summary = Meter.Finish(CareerSystem.Taxi, 8f);
            _meterText = "";
            _meterVehicle = null;
            return summary;
        }

        public SedanVehicleController LiveTaxi => _liveTaxi;

        public static IslandTaxiSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("Istanbul_LivingTaxiSystem");
            Instance = go.AddComponent<IslandTaxiSystem>();
            return Instance;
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
            BuildMaterials();
            SpawnLiveCityTaxi();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            Meter.EndTracking();
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
            RemoveTempPlayerTopper();
            for (int i = 0; i < _mats.Count; i++)
            {
                if (_mats[i] != null) Destroy(_mats[i]);
            }
            _mats.Clear();
            if (Instance == this) Instance = null;
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Sprites/Default");

            _taxiYellowMat = new Material(lit) { name = "MAT_IstanbulTaxiYellow" };
            if (_taxiYellowMat.HasProperty("_BaseColor")) _taxiYellowMat.SetColor("_BaseColor", new Color(0.96f, 0.72f, 0.04f));
            if (_taxiYellowMat.HasProperty("_Smoothness")) _taxiYellowMat.SetFloat("_Smoothness", 0.78f);
            if (_taxiYellowMat.HasProperty("_Metallic")) _taxiYellowMat.SetFloat("_Metallic", 0.22f);
            _mats.Add(_taxiYellowMat);

            _taxiBlackMat = new Material(lit) { name = "MAT_IstanbulTaxiCheck" };
            if (_taxiBlackMat.HasProperty("_BaseColor")) _taxiBlackMat.SetColor("_BaseColor", new Color(0.08f, 0.08f, 0.10f));
            if (_taxiBlackMat.HasProperty("_Smoothness")) _taxiBlackMat.SetFloat("_Smoothness", 0.45f);
            _mats.Add(_taxiBlackMat);

            _taxiGlowMat = new Material(lit) { name = "MAT_IstanbulTaxiSignGlow" };
            if (_taxiGlowMat.HasProperty("_BaseColor")) _taxiGlowMat.SetColor("_BaseColor", new Color(1.0f, 0.84f, 0.18f));
            if (_taxiGlowMat.HasProperty("_EmissionColor"))
            {
                _taxiGlowMat.EnableKeyword("_EMISSION");
                _taxiGlowMat.SetColor("_EmissionColor", new Color(1.0f, 0.80f, 0.14f) * 1.45f);
            }
            _mats.Add(_taxiGlowMat);
        }

        private void SpawnLiveCityTaxi()
        {
            if (_liveTaxi != null) return;

            SedanVehicleController template = FindAnyObjectByType<SedanVehicleController>();
            if (template == null) return;

            GameObject taxiGo = Instantiate(template.gameObject, CityRoute[0], Quaternion.Euler(0f, 90f, 0f));
            taxiGo.name = "Istanbul_YellowTaxi_34TKS131";
            taxiGo.transform.SetParent(transform, false);

            _liveTaxi = taxiGo.GetComponent<SedanVehicleController>();
            _liveTaxiRb = taxiGo.GetComponent<Rigidbody>();

            // Paint body iconic Istanbul Taxi Yellow!
            PaintCarIstanbulTaxiYellow(taxiGo);

            // Attach illuminated "TAKSİ" roof topper + side checkered strips
            AttachTaxiRoofAndCheckers(taxiGo.transform, "LiveTaxiSign");

            // Simple driver silhouette inside cabin (hidden when player drives!)
            _aiDriverVisual = new GameObject("AiTaxiDriver");
            _aiDriverVisual.transform.SetParent(taxiGo.transform, false);
            _aiDriverVisual.transform.localPosition = new Vector3(-0.36f, 0.92f, 0.05f);
            MakePart(PrimitiveType.Sphere, "Head", _aiDriverVisual.transform, new Vector3(0f, 0.34f, 0f), new Vector3(0.24f, 0.26f, 0.24f), _taxiBlackMat);
            MakePart(PrimitiveType.Cube, "Torso", _aiDriverVisual.transform, new Vector3(0f, 0.06f, 0f), new Vector3(0.36f, 0.36f, 0.22f), _taxiBlackMat);

            // Replace cloned vehicle's default enter triggers with dedicated Taxi Shift trigger
            InteractableTrigger[] existingTrigs = taxiGo.GetComponentsInChildren<InteractableTrigger>(true);
            for (int i = 0; i < existingTrigs.Length; i++)
            {
                if (existingTrigs[i] != null)
                {
                    Destroy(existingTrigs[i]);
                }
            }

            _boardTrigger = taxiGo.AddComponent<InteractableTrigger>();
            _boardTrigger.Configure(InteractableKind.InspectObject, "istanbul_live_taxi_board", "ui.btn.interact", 4.2f);
            _boardTrigger.SetCustomPrompt(
                "🚖 Sarı Taksiye Bin & Taksicilik Yap (34 TKS 131)",
                "🚖 Drive Yellow Taxi & Start Taxi Shift (34 TKS 131)");

            if (_liveTaxiRb != null)
            {
                _liveTaxiRb.isKinematic = true;
            }
        }

        private void Update()
        {
            if (RideActive) { UpdateRide(); return; }
            PlayerModeController driver = PlayerModeController.Instance;
            if (Meter.Active && driver != null && driver.IsDriving && driver.CurrentVehicle == _meterVehicle && _meterVehicle != null)
            {
                Meter.Sample(driver.CurrentVehicle.transform.position, driver.CurrentVehicle.SpeedKmh, Time.deltaTime);
                if (Time.unscaledTime >= _nextMeterRefresh)
                {
                    _nextMeterRefresh = Time.unscaledTime + 0.25f;
                    RefreshMeter();
                }
            }
            if (_liveTaxi == null) return;

            PlayerModeController mode = PlayerModeController.Instance;
            bool isPlayerInThisTaxi = mode != null && mode.IsDriving && mode.CurrentVehicle == _liveTaxi;

            if (isPlayerInThisTaxi)
            {
                if (!_playerDrivingLiveTaxi)
                {
                    _playerDrivingLiveTaxi = true;
                    if (_aiDriverVisual != null) _aiDriverVisual.SetActive(false);
                    if (_boardTrigger != null) _boardTrigger.enabled = false;
                    if (_liveTaxiRb != null) _liveTaxiRb.isKinematic = false;
                }
                _resumeAiTimer = 6.0f;
                return;
            }

            if (_playerDrivingLiveTaxi)
            {
                // Player just exited the live taxi
                _playerDrivingLiveTaxi = false;
                if (_boardTrigger != null) _boardTrigger.enabled = true;
                _resumeAiTimer = 5.0f;
            }

            // Wait a few seconds after player exits before AI driver takes the wheel again
            if (_resumeAiTimer > 0f)
            {
                _resumeAiTimer -= Time.deltaTime;
                if (_resumeAiTimer <= 0f)
                {
                    Vector3 taxiPos = _liveTaxi.transform.position;
                    bool offRouteOrInParking = IsInsideMallParkingZone(taxiPos) || DistanceToRouteSq(taxiPos) > 18f * 18f;
                    if (offRouteOrInParking)
                    {
                        // Never auto-drive through AVM parking lots, B1 garage, or across buildings!
                        // Keep parked cleanly until player moves > 75m away, then respawn on Selman Sk.
                        float playerDistSq = mode != null
                            ? (mode.ActiveWorldPosition - taxiPos).sqrMagnitude
                            : float.MaxValue;
                        if (playerDistSq < 75f * 75f)
                        {
                            _resumeAiTimer = 2.0f;
                            return;
                        }

                        if (_liveTaxiRb != null)
                        {
                            _liveTaxiRb.linearVelocity = Vector3.zero;
                            _liveTaxiRb.angularVelocity = Vector3.zero;
                            _liveTaxiRb.isKinematic = true;
                        }
                        _liveTaxi.transform.SetPositionAndRotation(CityRoute[0], Quaternion.Euler(0f, 90f, 0f));
                        _routeIdx = 1;
                        _aiSpeed = 0f;
                        if (_aiDriverVisual != null) _aiDriverVisual.SetActive(true);
                        return;
                    }

                    if (_aiDriverVisual != null) _aiDriverVisual.SetActive(true);
                    if (_liveTaxiRb != null)
                    {
                        _liveTaxiRb.linearVelocity = Vector3.zero;
                        _liveTaxiRb.angularVelocity = Vector3.zero;
                        _liveTaxiRb.isKinematic = true;
                    }
                    // Snap to nearest route waypoint ahead
                    _routeIdx = FindNearestWaypointIndex(taxiPos);
                }
                return;
            }

            UpdateAiCityCruise(Time.deltaTime, mode);
        }

        private void UpdateAiCityCruise(float dt, PlayerModeController mode)
        {
            if (dt <= 0f) return;
            Transform tr = _liveTaxi.transform;
            Vector3 pos = tr.position;

            // Safety net: if taxi ever ends up inside AVM parking or underground, pause AI until player leaves
            if (IsInsideMallParkingZone(pos))
            {
                _aiSpeed = 0f;
                _resumeAiTimer = 2.0f;
                return;
            }

            // Politely stop if player is nearby on foot (so player can hail & board easily!)
            bool yieldForPlayer = false;
            if (mode != null)
            {
                Vector3 toPlayer = mode.ActiveWorldPosition - pos;
                toPlayer.y = 0f;
                float distSq = toPlayer.sqrMagnitude;
                if (distSq < 7.5f * 7.5f && mode.CurrentMode == ControlMode.OnFoot)
                {
                    yieldForPlayer = true;
                }
                else if (distSq < 10.5f * 10.5f && Vector3.Dot(tr.forward, toPlayer.normalized) > 0.55f)
                {
                    yieldForPlayer = true;
                }
            }

            // Brake cleanly if another vehicle, barrier, or obstacle is directly ahead (zero-GC BoxCastNonAlloc)
            bool blockedAhead = !yieldForPlayer && IsBlockedAhead(tr, pos);

            bool shouldStop = yieldForPlayer || blockedAhead;
            float targetSpeed = shouldStop ? 0f : 7.8f; // ~28 km/h relaxed city taxi cruise
            _aiSpeed = Mathf.MoveTowards(_aiSpeed, targetSpeed, (shouldStop ? 16f : 5.5f) * dt);

            Vector3 target = CityRoute[_routeIdx];
            Vector3 delta = target - pos;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 2.2f)
            {
                _routeIdx = (_routeIdx + 1) % CityRoute.Length;
                target = CityRoute[_routeIdx];
                delta = target - pos;
                delta.y = 0f;
                dist = delta.magnitude;
            }

            if (_aiSpeed > 0.05f && dist > 0.05f)
            {
                Vector3 dir = delta / dist;
                Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
                tr.rotation = Quaternion.Slerp(tr.rotation, desiredRot, dt * 4.5f);
                Vector3 nextPos = pos + tr.forward * (_aiSpeed * dt);
                nextPos.y = 0.25f;
                if (!IsInsideMallParkingZone(nextPos))
                {
                    tr.position = nextPos;
                }
                else
                {
                    _aiSpeed = 0f;
                }
            }
        }

        private static bool IsBlockedAhead(Transform taxiTransform, Vector3 pos)
        {
            Vector3 origin = pos + Vector3.up * 0.85f;
            Vector3 halfExtents = new Vector3(0.95f, 0.62f, 0.40f);
            int hitCount = Physics.BoxCastNonAlloc(
                origin,
                halfExtents,
                taxiTransform.forward,
                ObstacleHits,
                taxiTransform.rotation,
                7.2f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = ObstacleHits[i].collider;
                if (col == null) continue;
                if (col.transform == taxiTransform || col.transform.IsChildOf(taxiTransform)) continue;
                if (ObstacleHits[i].normal.y > 0.65f) continue; // Ignore road/ground surface
                return true;
            }
            return false;
        }

        private static bool IsInsideMallParkingZone(Vector3 p)
        {
            // Hamidiye Atlas AVM building + front/rear outdoor parking lots + B1 underground garage/ramp
            return p.y < -0.9f ||
                   (p.x >= -142.0f && p.x <= -90.0f && p.z >= -66.0f && p.z <= -4.0f);
        }

        private static float DistanceToRouteSq(Vector3 p)
        {
            Vector2 pt = new Vector2(p.x, p.z);
            float bestSq = float.MaxValue;
            int n = CityRoute.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 a3 = CityRoute[i];
                Vector3 b3 = CityRoute[(i + 1) % n];
                Vector2 a = new Vector2(a3.x, a3.z);
                Vector2 b = new Vector2(b3.x, b3.z);
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(pt - a, ab) / lenSq) : 0f;
                Vector2 proj = a + ab * t;
                float dSq = (pt - proj).sqrMagnitude;
                if (dSq < bestSq) bestSq = dSq;
            }
            return bestSq;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null || trig.InteractableId != "istanbul_live_taxi_board") return;
            EnterLiveTaxiAndStartShift();
        }

        public void EnterLiveTaxiAndStartShift()
        {
            if (RideActive) return;
            if (_liveTaxi == null) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (_aiDriverVisual != null) _aiDriverVisual.SetActive(false);
            if (_boardTrigger != null) _boardTrigger.enabled = false;
            if (_liveTaxiRb != null)
            {
                _liveTaxiRb.isKinematic = false;
                _liveTaxiRb.linearVelocity = Vector3.zero;
                _liveTaxiRb.angularVelocity = Vector3.zero;
            }

            mode.TryEnterVehicle(_liveTaxi, snapCamera: true);

            // Auto-start Taxi Job if no job is currently active!
            if (JobManager.Instance != null && !JobManager.Instance.HasActiveJob)
            {
                JobManager.Instance.TryStartJob(JobType.Taxi);
            }
            else
            {
                bool en = LocalizationService.IsEnglish;
                mode.RaiseStatusMessage(en
                    ? "🚖 You're driving Yellow Taxi 34 TKS 131!"
                    : "🚖 Sarı Kuzeyyaka Adası Taksisi (34 TKS 131) direksiyonundasın!");
            }
        }

        /// <summary>
        /// Called by JobManager.BeginTaxiJob() so whenever the player starts a Taxi shift
        /// (whether from the job board, phone, or live taxi), they become a real Istanbul Taxi!
        /// </summary>
        public void OnPlayerStartedTaxiJob()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (mode.IsDriving && mode.CurrentVehicle != null)
            {
                if (mode.CurrentVehicle == _liveTaxi) return; // Already in the live yellow taxi!
                AttachTempTopperToPlayerCar(mode.CurrentVehicle);
            }
            else if (_liveTaxi != null)
            {
                // Player started Taxi shift on foot -> pull the live yellow taxi right up beside them & put them behind the wheel!
                Vector3 p = mode.ActiveWorldPosition;
                Vector3 fwd = mode.FootController != null ? mode.FootController.transform.forward : Vector3.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();

                if (_liveTaxiRb != null) _liveTaxiRb.isKinematic = false;
                _liveTaxi.transform.SetPositionAndRotation(new Vector3(p.x, 0.25f, p.z) + fwd * 2.2f, Quaternion.LookRotation(fwd, Vector3.up));
                if (_liveTaxiRb != null)
                {
                    _liveTaxiRb.position = _liveTaxi.transform.position;
                    _liveTaxiRb.rotation = _liveTaxi.transform.rotation;
                    _liveTaxiRb.linearVelocity = Vector3.zero;
                    _liveTaxiRb.angularVelocity = Vector3.zero;
                }
                if (_aiDriverVisual != null) _aiDriverVisual.SetActive(false);
                if (_boardTrigger != null) _boardTrigger.enabled = false;
                mode.TryEnterVehicle(_liveTaxi, snapCamera: true);
            }
        }

        public void OnPlayerEndedTaxiJob()
        {
            if (Meter.Active) Meter.Finish(CareerSystem.Taxi, 8f);
            _meterText = "";
            _meterVehicle = null;
            RemoveTempPlayerTopper();
        }

        private void AttachTempTopperToPlayerCar(SedanVehicleController car)
        {
            RemoveTempPlayerTopper();
            if (car == null) return;
            _tempTopperHost = car;
            _tempPlayerCarTopper = AttachTaxiRoofAndCheckers(car.transform, "TempPlayerTaxiTopper");
        }

        private void RemoveTempPlayerTopper()
        {
            if (_tempPlayerCarTopper != null)
            {
                Destroy(_tempPlayerCarTopper);
                _tempPlayerCarTopper = null;
            }
            _tempTopperHost = null;
        }

        private void PaintCarIstanbulTaxiYellow(GameObject carGo)
        {
            Renderer[] rends = carGo.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("wheel") || rn.Contains("tire") || rn.Contains("glass") || rn.Contains("window") ||
                    rn.Contains("light") || rn.Contains("lamp") || rn.Contains("bumper") || rn.Contains("grille") ||
                    rn.Contains("interior") || rn.Contains("seat") || rn.Contains("mirror") || rn.Contains("exhaust"))
                {
                    continue;
                }

                Material[] mats = r.materials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    string mn = mats[m].name.ToLowerInvariant();
                    if (mn.Contains("body") || mn.Contains("paint") || mn.Contains("car") || mn.Contains("chassis") || mn.Contains("hood") || mn.Contains("door"))
                    {
                        mats[m] = _taxiYellowMat;
                        changed = true;
                    }
                }
                if (changed) r.materials = mats;
            }
        }

        private GameObject AttachTaxiRoofAndCheckers(Transform carRoot, string name)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(carRoot, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            // Illuminated "TAKSİ" Roof Sign
            MakePart(PrimitiveType.Cube, "TaxiSignBase", root.transform, new Vector3(0f, 1.48f, -0.05f), new Vector3(0.56f, 0.05f, 0.20f), _taxiBlackMat);
            MakePart(PrimitiveType.Cube, "TaxiSignGlow", root.transform, new Vector3(0f, 1.59f, -0.05f), new Vector3(0.50f, 0.18f, 0.16f), _taxiGlowMat);

            CreateTaxiSignText("TAKSİ", root.transform, new Vector3(0f, 1.59f,  0.045f), Quaternion.Euler(0f, 180f, 0f));
            CreateTaxiSignText("TAKSİ", root.transform, new Vector3(0f, 1.59f, -0.145f), Quaternion.identity);

            // Classic black-and-yellow checkered taxi strips on left & right doors
            for (int side = -1; side <= 1; side += 2)
            {
                for (int c = 0; c < 8; c++)
                {
                    float cz = -0.82f + c * 0.22f;
                    MakePart(PrimitiveType.Cube, $"Check_{side}_{c}", root.transform,
                        new Vector3(side * 0.92f, 0.68f, cz),
                        new Vector3(0.03f, 0.09f, 0.18f),
                        (c % 2 == 0) ? _taxiBlackMat : _taxiYellowMat);
                }
            }
            return root;
        }

        private void CreateTaxiSignText(string text, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject("TaxiText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 42;
            tm.characterSize = 0.024f;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.06f, 0.06f, 0.08f);
        }

        private static void MakePart(PrimitiveType prim, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(prim);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static int FindNearestWaypointIndex(Vector3 pos)
        {
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < CityRoute.Length; i++)
            {
                float dSq = (CityRoute[i] - pos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = i;
                }
            }
            return (best + 1) % CityRoute.Length;
        }
    }
}
