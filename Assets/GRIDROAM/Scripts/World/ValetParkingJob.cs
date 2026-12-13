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
    /// Hamidiye Atlas AVM valet shift. Customers drop their cars at the entrance; the player parks each one in a
    /// lit bay, and brings it back to the entrance when the owner asks for it.
    ///   • Fee per car depends on the car's class: Economy 10–35 ₺, Family 40–80 ₺, Premium 85–140 ₺, Luxury 150–200 ₺.
    ///     It is paid when the car is parked.
    ///   • Tip is paid when the car is handed back: fast parking, a centred & straight park, a fast return and a car
    ///     without a scratch all raise it. Bumping the car cuts the tip; real damage costs the player money instead.
    ///   • Joyriding a customer's car out of the mall area loses that customer and costs a penalty.
    /// Start / end the shift at the valet kiosk next to the mall entrance (also on the phone map as "🅿️ Vale").
    /// </summary>
    public sealed class ValetParkingJob : MonoBehaviour
    {
        // ---------------------------------------------------------------- layout (world space)
        private static readonly Vector3 Mall = new Vector3(-116f, 0f, -34f);
        /// <summary>Valet kiosk beside the AVM entrance driveway.</summary>
        public static readonly Vector3 StandPosition = new Vector3(-108.5f, 0.1f, -69.0f);
        private static readonly Vector3 DropOff = new Vector3(-116f, 0.1f, -70.2f);
        private const float DropOffRadius = 3.6f;
        private static readonly float[] BayOffsetsX = { -17.35f, -14.45f, -11.55f, -8.65f, 8.65f, 11.55f, 14.45f, 17.35f };
        private const float BayZ = -58.5f;
        private const float BayHalfWidth = 0.95f;   // tolerance across the bay (bay is 2.9 m)
        private const float BayHalfLength = 1.7f;   // tolerance along the bay (bay is 5.4 m)
        private const float LeashWarnMeters = 70f;
        private const float LeashLoseMeters = 130f;
        private const float LotSpeedLimitKmh = 30f;

        private enum Tier { Economy, Family, Premium, Luxury }
        private enum CarState { WaitingPark, Parked, Requested, Delivered }

        private sealed class ValetCar
        {
            public int Id;
            public Tier Tier;
            public int Fee;
            public string NameTr, NameEn;
            public SedanVehicleController Car;
            public ValetImpactProbe Probe;
            public VehicleDamageSystem Damage;
            public float HealthAtStart = 1f;
            public CarState State;
            public int Bay = -1;
            public float ArrivedAt, ParkedAt, RequestAt;
            public float ReturnAfter;
            public float ParkPrecision; // 0..1
            public float MaxLotSpeed;
            public TextMesh Label;
            public float DespawnAt = -1f;
            public float SettleCheckAt = -1f; // player stepped out: judge the park once the car has settled
        }

        public static ValetParkingJob Instance { get; private set; }
        public bool IsShiftActive { get; private set; }

        private readonly List<ValetCar> _cars = new List<ValetCar>(8);
        private readonly ValetCar[] _bayOwner = new ValetCar[8];
        private readonly GameObject[] _bayMarkers = new GameObject[8];
        private readonly List<Material> _mats = new List<Material>(6);
        private Material _bayIdleMat, _bayTargetMat, _dropMat;
        private GameObject _dropMarker;
        private InteractableTrigger _kioskTrigger;
        private bool _subscribed;
        private float _nextArrival;
        private int _carCounter;
        private float _endConfirmUntil;
        private float _leashWarnCooldown;
        private ValetCar _lastExited;

        // shift stats
        private int _shiftParked, _shiftDelivered, _shiftFees, _shiftTips, _shiftPenalties;
        private float _shiftStarSum;

        // HUD
        private GameObject _hud;
        private Text _hudText;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null || Instance != null) return;
            new GameObject("AVM_ValetParkingJob").AddComponent<ValetParkingJob>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildKioskAndMarkers();
            BuildHud();
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.OnInteracted += HandleInteracted;
                mode.OnExitedVehicle += HandleExitedVehicle;
                mode.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
                PlayerModeController.Instance.OnExitedVehicle -= HandleExitedVehicle;
            }
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        // ================================================================= world build
        private Material MakeMat(Color c, float emit)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = "MAT_RuntimeValet" };
            m.SetColor("_BaseColor", c);
            m.color = c;
            if (emit > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emit);
            }
            _mats.Add(m);
            return m;
        }

        private static GameObject Box(string name, Transform parent, Vector3 worldPos, Vector3 size, Material mat, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!collider) Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static TextMesh Label(Transform parent, Vector3 localPos, string text, float size, Color col)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = size;
            tm.fontSize = 48;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            return tm;
        }

        private void BuildKioskAndMarkers()
        {
            _bayIdleMat = MakeMat(new Color(0.85f, 0.88f, 0.92f, 1f), 0.15f);
            _bayTargetMat = MakeMat(new Color(0.20f, 0.95f, 0.45f, 1f), 1.8f);
            _dropMat = MakeMat(new Color(1.0f, 0.72f, 0.18f, 1f), 1.6f);
            Material kioskMat = MakeMat(new Color(0.10f, 0.13f, 0.18f), 0f);
            Material signMat = MakeMat(new Color(0.98f, 0.80f, 0.26f), 1.2f);

            Transform root = transform;
            GameObject kiosk = Box("ValetKiosk", root, StandPosition + new Vector3(0f, 0.6f, 0f), new Vector3(0.9f, 1.2f, 0.6f), kioskMat, collider: true);
            Box("ValetKioskSign", kiosk.transform, StandPosition + new Vector3(0f, 2.15f, 0f), new Vector3(1.6f, 0.55f, 0.08f), signMat, collider: false);
            Box("ValetKioskPole", kiosk.transform, StandPosition + new Vector3(0f, 1.55f, 0f), new Vector3(0.08f, 0.8f, 0.08f), kioskMat, collider: false);
            TextMesh sign = Label(root, Vector3.zero, "VALE · VALET", 0.055f, new Color(0.06f, 0.07f, 0.10f));
            sign.transform.position = StandPosition + new Vector3(0f, 2.15f, -0.06f);

            _kioskTrigger = kiosk.AddComponent<InteractableTrigger>();
            _kioskTrigger.Configure(InteractableKind.InspectObject, "valet_kiosk", "ui.btn.talk", 3.2f);
            RefreshKioskPrompt();

            for (int i = 0; i < BayOffsetsX.Length; i++)
            {
                Vector3 c = BayCenter(i);
                _bayMarkers[i] = Box($"ValetBay_{i + 1}", root, c + new Vector3(0f, 0.07f, 0f), new Vector3(2.5f, 0.02f, 4.8f), _bayIdleMat, collider: false);
                TextMesh num = Label(_bayMarkers[i].transform, Vector3.zero, $"P{i + 1}", 0.12f, new Color(0.10f, 0.12f, 0.16f));
                num.transform.SetParent(root, true);
                num.transform.SetPositionAndRotation(c + new Vector3(0f, 0.09f, -1.6f), Quaternion.Euler(90f, 0f, 0f));
                num.transform.SetParent(_bayMarkers[i].transform, true);
                _bayMarkers[i].SetActive(false);
            }
            _dropMarker = Box("ValetDropOff", root, DropOff + new Vector3(0f, 0.07f, 0f), new Vector3(3.2f, 0.02f, 5.2f), _dropMat, collider: false);
            _dropMarker.SetActive(false);
        }

        private static Vector3 BayCenter(int i) => new Vector3(Mall.x + BayOffsetsX[i], 0.05f, BayZ);

        private void BuildHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_ValetHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cGo.transform.SetParent(transform, false);
            Canvas canvas = cGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _hud = new GameObject("ValetHud", typeof(RectTransform), typeof(Image));
            _hud.transform.SetParent(cGo.transform, false);
            RectTransform rt = (RectTransform)_hud.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -132f);
            rt.sizeDelta = new Vector2(620f, 74f);
            Image bg = _hud.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(bg, OurWorldUiKit.PillSprite, new Color(0.05f, 0.08f, 0.13f, 0.88f));
            bg.raycastTarget = false;
            _hudText = OurWorldUiKit.CreateStretchText("Text", _hud.transform, "", 19, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _hudText.raycastTarget = false;
            _hudText.lineSpacing = 1.1f;
            _hud.SetActive(false);
        }

        // ================================================================= shift control
        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null || trig != _kioskTrigger) return;
            if (!IsShiftActive) StartShift();
            else TryEndShift();
        }

        private void RefreshKioskPrompt()
        {
            if (_kioskTrigger == null) return;
            if (IsShiftActive) _kioskTrigger.SetCustomPrompt("🅿️ Vale vardiyasını bitir", "🅿️ End valet shift");
            else _kioskTrigger.SetCustomPrompt("🅿️ Vale işi: araç başı 10–200 ₺ + bahşiş", "🅿️ Valet job: 10–200 ₺ per car + tips");
        }

        public void StartShift()
        {
            if (IsShiftActive) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            if (OpenWorldDispatchJobs.IsBusy)
            {
                mode.RaiseStatusMessage(En ? "Finish your current shift first." : "Önce elindeki vardiyayı bitir.");
                return;
            }
            if (AmbientTrafficManager.Instance == null || AmbientTrafficManager.Instance.DrivableCarPrefab == null)
            {
                mode.RaiseStatusMessage(En ? "Valet desk is closed right now." : "Vale masası şu an kapalı.");
                return;
            }
            IsShiftActive = true;
            _shiftParked = _shiftDelivered = _shiftFees = _shiftTips = _shiftPenalties = 0;
            _shiftStarSum = 0f;
            _nextArrival = Time.time + 2.5f;
            _hud.SetActive(true);
            RefreshKioskPrompt();
            GameFeelAudio.PlayCoinChime();
            mode.RaiseStatusMessage(En
                ? "🅿️ Valet shift started! Park customers' cars in the green bay, bring them back when the owner calls. Gentle & fast = big tips!"
                : "🅿️ Vale vardiyası başladı! Müşteri arabalarını yeşil park yerine bırak, sahibi isteyince girişe getir. Dikkatli ve hızlı ol, bahşiş büyür!");
        }

        private void TryEndShift()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            int inCustody = 0;
            foreach (ValetCar v in _cars) if (v.State != CarState.Delivered) inCustody++;
            if (inCustody > 0 && Time.time > _endConfirmUntil)
            {
                _endConfirmUntil = Time.time + 6f;
                mode?.RaiseStatusMessage(En
                    ? $"🅿️ {inCustody} customer car(s) still with you — their tips will be lost. Press again to end anyway."
                    : $"🅿️ Hâlâ {inCustody} müşteri aracı sende — bahşişleri yanar. Yine de bitirmek için tekrar bas.");
                return;
            }
            EndShift();
        }

        public void EndShift()
        {
            if (!IsShiftActive) return;
            IsShiftActive = false;
            PlayerModeController mode = PlayerModeController.Instance;
            for (int i = _cars.Count - 1; i >= 0; i--) RemoveCar(_cars[i]);
            for (int i = 0; i < _bayMarkers.Length; i++) _bayMarkers[i].SetActive(false);
            _dropMarker.SetActive(false);
            _hud.SetActive(false);
            RefreshKioskPrompt();
            float avg = _shiftDelivered > 0 ? _shiftStarSum / _shiftDelivered : 0f;
            int net = _shiftFees + _shiftTips - _shiftPenalties;
            if (_shiftDelivered > 0) GameFeelAudio.PlayMilestoneFanfare();
            mode?.RaiseStatusMessage(En
                ? $"🅿️ Valet shift over · Parked {_shiftParked} · Returned {_shiftDelivered} · Fees {_shiftFees} ₺ · Tips {_shiftTips} ₺{(_shiftPenalties > 0 ? $" · Damages -{_shiftPenalties} ₺" : "")} · Net {net} ₺ · ★{avg:0.0}"
                : $"🅿️ Vale vardiyası bitti · Park {_shiftParked} · Teslim {_shiftDelivered} · Ücret {_shiftFees} ₺ · Bahşiş {_shiftTips} ₺{(_shiftPenalties > 0 ? $" · Hasar -{_shiftPenalties} ₺" : "")} · Net {net} ₺ · ★{avg:0.0}");
        }

        // ================================================================= customers
        private static (Tier tier, int fee, string tr, string en, Color paint, string chassis) RollCustomer()
        {
            float r = Random.value;
            if (r < 0.34f)
            {
                Color[] c = { new Color(0.78f, 0.78f, 0.76f), new Color(0.62f, 0.12f, 0.12f), new Color(0.92f, 0.90f, 0.86f) };
                return (Tier.Economy, Random.Range(10, 36), "Ekonomik Hatchback", "Economy Hatchback", c[Random.Range(0, c.Length)], null);
            }
            if (r < 0.66f)
            {
                Color[] c = { new Color(0.16f, 0.30f, 0.56f), new Color(0.28f, 0.30f, 0.32f), new Color(0.88f, 0.88f, 0.90f) };
                return (Tier.Family, Random.Range(40, 81), "Aile Sedanı", "Family Sedan", c[Random.Range(0, c.Length)], null);
            }
            if (r < 0.88f)
            {
                Color[] c = { new Color(0.06f, 0.07f, 0.09f), new Color(0.20f, 0.34f, 0.24f), new Color(0.55f, 0.56f, 0.58f) };
                return (Tier.Premium, Random.Range(85, 141), "Premium SUV", "Premium SUV", c[Random.Range(0, c.Length)], "car_aydos_suv");
            }
            Color[] lux = { new Color(0.85f, 0.08f, 0.10f), new Color(0.02f, 0.02f, 0.03f), new Color(0.86f, 0.66f, 0.20f), new Color(0.05f, 0.62f, 0.66f) };
            return (Tier.Luxury, Random.Range(150, 201), "Lüks Spor Araba", "Luxury Sports Car", lux[Random.Range(0, lux.Length)], "car_turkuaz_gt");
        }

        private int FreeBayCount()
        {
            int n = 0;
            for (int i = 0; i < _bayOwner.Length; i++) if (_bayOwner[i] == null) n++;
            return n;
        }

        private void SpawnCustomer()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            GameObject prefab = AmbientTrafficManager.Instance != null ? AmbientTrafficManager.Instance.DrivableCarPrefab : null;
            if (prefab == null || mode == null) return;
            // keep the drop-off clear: wait if anything solid is parked on it
            if (Physics.CheckBox(DropOff + Vector3.up * 1f, new Vector3(1.2f, 0.7f, 2.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                _nextArrival = Time.time + 4f;
                return;
            }

            var roll = RollCustomer();
            _carCounter++;
            GameObject go = Instantiate(prefab, DropOff + Vector3.up * 0.25f, Quaternion.identity);
            go.name = $"ValetCustomerCar_{_carCounter:00}";
            go.SetActive(true);
            SedanVehicleController car = go.GetComponent<SedanVehicleController>();
            if (car == null) { Destroy(go); return; }
            if (!string.IsNullOrEmpty(roll.chassis)) car.ApplyDealershipChassisFromId(roll.chassis);
            car.SetFuel(Random.Range(0.45f, 0.95f));
            TintPaint(car, roll.paint);

            InteractableTrigger trig = go.GetComponent<InteractableTrigger>() ?? go.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.TownVehicle, $"valet_car_{_carCounter:00}", "ui.btn.drive", 4.2f);
            trig.SetCustomPrompt($"🅿️ {roll.tr} sür ({roll.fee} ₺)", $"🅿️ Drive {roll.en} ({roll.fee} ₺)");

            var v = new ValetCar
            {
                Id = _carCounter, Tier = roll.tier, Fee = roll.fee, NameTr = roll.tr, NameEn = roll.en, Car = car,
                Probe = go.AddComponent<ValetImpactProbe>(),
                Damage = go.GetComponent<VehicleDamageSystem>(),
                State = CarState.WaitingPark, ArrivedAt = Time.time
            };
            v.HealthAtStart = v.Damage != null ? v.Damage.HealthNormalized : 1f;
            v.Label = Label(go.transform, new Vector3(0f, 2.3f, 0f), "", 0.07f, new Color(1f, 0.86f, 0.30f));
            _cars.Add(v);
            UpdateCarLabel(v);
            mode.RefreshInteractablesCache();

            GameFeelAudio.SpawnBurst(DropOff + Vector3.up * 1.2f, roll.paint, 12, 0.8f);
            RealWorldDetailsSystem.PlayCarAlarmChirp(DropOff, highTone: false);
            mode.RaiseStatusMessage(En
                ? $"🚗 New customer at the entrance: {roll.en} — {roll.fee} ₺. Park it in the green bay!"
                : $"🚗 Girişe yeni müşteri geldi: {roll.tr} — {roll.fee} ₺. Yeşil park yerine bırak!");
        }

        private static void TintPaint(SedanVehicleController car, Color paint)
        {
            Transform root = car.BodyVisualRoot != null ? car.BodyVisualRoot : car.transform;
            var mpb = new MaterialPropertyBlock();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.sharedMaterial == null) continue;
                string n = r.sharedMaterial.name;
                if (n.IndexOf("Paint", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Body", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", paint);
                mpb.SetColor("_Color", paint);
                r.SetPropertyBlock(mpb);
            }
        }

        private void RemoveCar(ValetCar v)
        {
            if (v.Bay >= 0 && _bayOwner[v.Bay] == v) _bayOwner[v.Bay] = null;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.IsDriving && mode.CurrentVehicle == v.Car) mode.TryExitVehicle();
            if (v.Car != null) Destroy(v.Car.gameObject);
            _cars.Remove(v);
            mode?.RefreshInteractablesCache();
        }

        private void UpdateCarLabel(ValetCar v)
        {
            if (v.Label == null) return;
            string tierName = En ? v.NameEn : v.NameTr;
            switch (v.State)
            {
                case CarState.WaitingPark:
                    v.Label.text = $"{tierName}\n{v.Fee} TL · {(En ? "PARK ME" : "PARK ET")}{(v.Bay >= 0 ? $" → P{v.Bay + 1}" : "")}";
                    v.Label.color = new Color(1f, 0.86f, 0.30f);
                    break;
                case CarState.Parked:
                    v.Label.text = $"P{v.Bay + 1}";
                    v.Label.color = new Color(0.75f, 0.85f, 0.95f);
                    break;
                case CarState.Requested:
                    v.Label.text = En ? $"OWNER WAITING!\nBring to entrance" : $"SAHİBİ BEKLİYOR!\nGirişe getir";
                    v.Label.color = new Color(1f, 0.55f, 0.20f);
                    break;
                case CarState.Delivered:
                    v.Label.text = En ? "Thank you!" : "Teşekkürler!";
                    v.Label.color = new Color(0.40f, 1f, 0.55f);
                    break;
            }
        }

        // ================================================================= loop
        private void Update()
        {
            if (!IsShiftActive) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            float now = Time.time;

            // new arrivals: one waiting at a time, while bays are free
            int waiting = 0, custody = 0;
            foreach (ValetCar v in _cars)
            {
                if (v.State == CarState.WaitingPark) waiting++;
                if (v.State != CarState.Delivered) custody++;
            }
            if (waiting == 0 && custody < 6 && FreeBayCount() > 0 && now >= _nextArrival)
            {
                SpawnCustomer();
                _nextArrival = now + Random.Range(16f, 28f);
            }

            SedanVehicleController driving = mode.IsDriving ? mode.CurrentVehicle : null;
            bool anyRequested = false;
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                ValetCar v = _cars[i];
                if (v.Car == null) { _cars.RemoveAt(i); continue; }

                if (v.Label != null && Camera.main != null)
                    v.Label.transform.rotation = Quaternion.LookRotation(v.Label.transform.position - Camera.main.transform.position);

                if (v.State == CarState.Delivered)
                {
                    if (now >= v.DespawnAt) RemoveCar(v);
                    continue;
                }

                bool playerHasIt = driving == v.Car;
                if (v.SettleCheckAt > 0f)
                {
                    if (playerHasIt) v.SettleCheckAt = -1f;               // got back in: cancel
                    else if (now >= v.SettleCheckAt && v.Car.SpeedKmh < 3f) { v.SettleCheckAt = -1f; JudgeAfterExit(v); }
                    else if (now >= v.SettleCheckAt + 4f) { v.SettleCheckAt = -1f; JudgeAfterExit(v); }
                    if (v.State == CarState.Delivered || v.Car == null) continue;
                }
                if (playerHasIt)
                {
                    v.MaxLotSpeed = Mathf.Max(v.MaxLotSpeed, v.Car.SpeedKmh);
                    if (v.State == CarState.WaitingPark && v.Bay < 0) ReserveBay(v);
                    if (CheckLeash(v)) continue;
                }

                if (v.State == CarState.Parked && now - v.ParkedAt >= v.ReturnAfter)
                {
                    v.State = CarState.Requested;
                    v.RequestAt = now;
                    UpdateCarLabel(v);
                    GameFeelAudio.PlayUiClick();
                    mode.RaiseStatusMessage(En
                        ? $"🔔 The owner of the {v.NameEn} (P{v.Bay + 1}) wants the car back — bring it to the entrance!"
                        : $"🔔 {v.NameTr} sahibi aracını istiyor (P{v.Bay + 1}) — girişe getir!");
                }
                if (v.State == CarState.Requested) anyRequested = true;
            }

            // markers: the bay of the car the player is parking glows green; drop-off glows when a car is requested
            ValetCar parkingNow = null;
            foreach (ValetCar v in _cars) if (v.State == CarState.WaitingPark && driving == v.Car) parkingNow = v;
            for (int b = 0; b < _bayMarkers.Length; b++)
            {
                bool target = parkingNow != null && parkingNow.Bay == b;
                bool free = _bayOwner[b] == null;
                _bayMarkers[b].SetActive(target || (free && parkingNow != null));
                Renderer r = _bayMarkers[b].GetComponent<Renderer>();
                r.sharedMaterial = target ? _bayTargetMat : _bayIdleMat;
            }
            ValetCar deliveringNow = null;
            foreach (ValetCar v in _cars) if (v.State == CarState.Requested && driving == v.Car) deliveringNow = v;
            _dropMarker.SetActive(anyRequested);

            RefreshHud(parkingNow, deliveringNow);
        }

        private void ReserveBay(ValetCar v)
        {
            int best = -1;
            float bestD = float.MaxValue;
            Vector3 p = v.Car.transform.position;
            for (int i = 0; i < _bayOwner.Length; i++)
            {
                if (_bayOwner[i] != null) continue;
                float d = (BayCenter(i) - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) return;
            v.Bay = best;
            _bayOwner[best] = v;
            UpdateCarLabel(v);
            PlayerModeController.Instance?.RaiseStatusMessage(En
                ? $"🅿️ Park the {v.NameEn} in bay P{best + 1} (green), then step out."
                : $"🅿️ {v.NameTr} aracını P{best + 1} park yerine (yeşil) bırak, sonra arabadan in.");
        }

        /// <summary>Returns true when the car was lost (driven off with).</summary>
        private bool CheckLeash(ValetCar v)
        {
            Vector3 p = v.Car.transform.position;
            float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(Mall.x, Mall.z - 26f));
            PlayerModeController mode = PlayerModeController.Instance;
            if (d > LeashLoseMeters)
            {
                int penalty = Mathf.Max(25, v.Fee);
                ApplyPenalty(penalty);
                mode?.RaiseStatusMessage(En
                    ? $"🚨 You drove off with a customer's {v.NameEn}! The owner called the mall security. -{penalty} ₺"
                    : $"🚨 Müşterinin {v.NameTr} aracıyla gezmeye çıktın! Sahibi AVM güvenliğini aradı. -{penalty} ₺");
                RemoveCar(v);
                return true;
            }
            _leashWarnCooldown -= Time.deltaTime;
            if (d > LeashWarnMeters && _leashWarnCooldown <= 0f)
            {
                _leashWarnCooldown = 6f;
                mode?.RaiseStatusMessage(En
                    ? "⚠️ This is a customer's car — head back to the AVM lot!"
                    : "⚠️ Bu müşterinin arabası — AVM otoparkına geri dön!");
            }
            return false;
        }

        // ================================================================= park / deliver on exit
        private void HandleExitedVehicle(SedanVehicleController car)
        {
            if (!IsShiftActive || car == null) return;
            ValetCar v = _cars.Find(c => c.Car == car);
            if (v == null) return;
            PlayerModeController mode = PlayerModeController.Instance;

            if (v.State == CarState.WaitingPark || v.State == CarState.Requested)
            {
                // The car may still be rolling the moment the player steps out; judge it once it has settled.
                v.SettleCheckAt = Time.time + 1.1f;
                return;
            }

            if (v.State == CarState.Parked && v.Bay >= 0 && !IsInBay(v, out _, out _))
            {
                // moved a parked car around: treat it as waiting again so it gets re-parked
                v.State = CarState.WaitingPark;
                UpdateCarLabel(v);
            }
        }

        private void JudgeAfterExit(ValetCar v)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (v.State == CarState.WaitingPark)
            {
                if (v.Bay < 0 || !IsInBay(v, out float centreErr, out float yawErr))
                {
                    if (_lastExited != v || Time.time - v.ArrivedAt > 3f)
                        mode?.RaiseStatusMessage(En
                            ? $"🅿️ Not parked yet — leave the car inside the green bay{(v.Bay >= 0 ? $" P{v.Bay + 1}" : "")}."
                            : $"🅿️ Henüz park etmedin — arabayı yeşil park yerinin{(v.Bay >= 0 ? $" (P{v.Bay + 1})" : "")} içine bırak.");
                    _lastExited = v;
                    return;
                }
                v.State = CarState.Parked;
                v.ParkedAt = Time.time;
                v.ReturnAfter = Random.Range(40f, 75f);
                v.ParkPrecision = Mathf.Clamp01(1f - centreErr / 1.0f) * Mathf.Clamp01(1f - yawErr / 25f);
                _shiftParked++;
                _shiftFees += v.Fee;
                CareerSystem.Pay(CareerSystem.Valet, v.Fee);
                UpdateCarLabel(v);
                GameFeelAudio.PlayCoinChime();
                string grade = v.ParkPrecision > 0.8f ? (En ? "Perfect park!" : "Kusursuz park!")
                             : v.ParkPrecision > 0.45f ? (En ? "Good park." : "Güzel park.")
                             : (En ? "Parked a bit crooked." : "Biraz yamuk park ettin.");
                mode?.RaiseStatusMessage(En
                    ? $"✅ {grade} +{v.Fee} ₺ fee. The owner will call for the car later."
                    : $"✅ {grade} +{v.Fee} ₺ ücret. Sahibi birazdan aracını isteyecek.");
                return;
            }

            if (v.State == CarState.Requested)
            {
                Vector3 p = v.Car.transform.position;
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(DropOff.x, DropOff.z)) > DropOffRadius)
                {
                    mode?.RaiseStatusMessage(En
                        ? "🅿️ Bring the car right up to the glowing entrance spot."
                        : "🅿️ Arabayı girişteki parlayan teslim noktasına getir.");
                    return;
                }
                Deliver(v);
            }
        }

        private bool IsInBay(ValetCar v, out float centreErr, out float yawErr)
        {
            Vector3 c = BayCenter(v.Bay);
            Vector3 p = v.Car.transform.position;
            float dx = Mathf.Abs(p.x - c.x), dz = Mathf.Abs(p.z - c.z);
            centreErr = new Vector2(dx, dz).magnitude;
            float yaw = Mathf.Abs(Mathf.DeltaAngle(v.Car.transform.eulerAngles.y, 0f));
            yawErr = Mathf.Min(yaw, 180f - yaw); // nose-in or reversed in are both fine
            return dx <= BayHalfWidth && dz <= BayHalfLength && yawErr <= 30f && v.Car.SpeedKmh < 3f;
        }

        private void Deliver(ValetCar v)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            float parkTime = v.ParkedAt - v.ArrivedAt;
            float returnTime = Time.time - v.RequestAt;
            float healthLoss = v.Damage != null ? Mathf.Max(0f, v.HealthAtStart - v.Damage.HealthNormalized) : 0f;
            float damage = Mathf.Max(healthLoss, v.Probe != null ? v.Probe.ImpactScore / 60f : 0f);

            float parkSpeed = parkTime < 20f ? 1f : parkTime < 40f ? 0.6f : parkTime < 70f ? 0.3f : 0f;
            float returnSpeed = returnTime < 25f ? 1f : returnTime < 45f ? 0.6f : returnTime < 75f ? 0.25f : 0f;
            float tipRate = 0.05f + 0.15f * parkSpeed + 0.15f * v.ParkPrecision + 0.15f * returnSpeed;
            float tierMult = v.Tier == Tier.Luxury ? 1.25f : v.Tier == Tier.Premium ? 1.1f : 1f;

            List<string> notes = new List<string>(3);
            int penalty = 0;
            float strict = v.Tier == Tier.Luxury ? 0.6f : 1f; // luxury owners notice smaller scratches
            if (damage > 0.15f * strict)
            {
                tipRate = 0f;
                penalty = Mathf.RoundToInt(v.Fee * Mathf.Clamp01(damage));
                notes.Add(En ? $"damaged the car (-{penalty} ₺)" : $"arabaya hasar verdin (-{penalty} ₺)");
            }
            else if (damage > 0.03f * strict)
            {
                tipRate *= 0.4f;
                notes.Add(En ? "small scratch" : "ufak çizik");
            }
            if (v.MaxLotSpeed > LotSpeedLimitKmh)
            {
                tipRate *= 0.5f;
                notes.Add(En ? $"too fast ({v.MaxLotSpeed:0} km/h)" : $"çok hızlı sürdün ({v.MaxLotSpeed:0} km/s)");
            }

            int tip = Mathf.RoundToInt(v.Fee * tipRate * tierMult);
            float stars = Mathf.Clamp(1f + 4f * (tipRate / 0.5f), 1f, 5f);
            if (penalty > 0) stars = 1f;

            if (tip > 0) CareerSystem.Pay(CareerSystem.Valet, tip, countsAsJob: false);
            if (penalty > 0) ApplyPenalty(penalty);
            _shiftTips += tip;
            _shiftDelivered++;
            _shiftStarSum += stars;

            v.State = CarState.Delivered;
            v.DespawnAt = Time.time + 2.5f;
            if (v.Bay >= 0 && _bayOwner[v.Bay] == v) _bayOwner[v.Bay] = null;
            UpdateCarLabel(v);
            if (tip > 0) GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(v.Car.transform.position + Vector3.up * 1.4f, new Color(0.4f, 1f, 0.55f), 10, 0.7f);

            string starStr = new string('★', Mathf.RoundToInt(stars)) + new string('☆', 5 - Mathf.RoundToInt(stars));
            string why = notes.Count > 0 ? " · " + string.Join(", ", notes) : "";
            mode?.RaiseStatusMessage(En
                ? $"🤝 Car returned {starStr} · Tip +{tip} ₺{why}"
                : $"🤝 Araç teslim edildi {starStr} · Bahşiş +{tip} ₺{why}");
        }

        private void ApplyPenalty(int amount)
        {
            if (amount <= 0) return;
            SaveManager sm = SaveManager.Instance;
            if (sm != null)
            {
                int take = Mathf.Min(amount, Mathf.Max(0, sm.Data.money));
                if (take > 0) sm.TrySpend(take);
            }
            _shiftPenalties += amount;
        }

        private void RefreshHud(ValetCar parking, ValetCar delivering)
        {
            if (_hudText == null) return;
            int waiting = 0, parked = 0, requested = 0;
            foreach (ValetCar v in _cars)
            {
                if (v.State == CarState.WaitingPark) waiting++;
                else if (v.State == CarState.Parked) parked++;
                else if (v.State == CarState.Requested) requested++;
            }
            string task;
            if (parking != null) task = En ? $"Park in P{parking.Bay + 1} · {parking.Car.SpeedKmh:0} km/h" : $"P{parking.Bay + 1} yerine park et · {parking.Car.SpeedKmh:0} km/s";
            else if (delivering != null) task = En ? "Bring the car to the entrance" : "Arabayı girişe getir";
            else if (requested > 0) task = En ? $"{requested} owner(s) waiting at the entrance!" : $"{requested} müşteri girişte bekliyor!";
            else if (waiting > 0) task = En ? "A car is waiting at the entrance" : "Girişte park bekleyen araç var";
            else task = En ? "Waiting for the next customer…" : "Sıradaki müşteri bekleniyor…";
            _hudText.text = (En
                ? $"🅿️ VALET · Earned {_shiftFees} ₺ + tips {_shiftTips} ₺ · Parked {parked}"
                : $"🅿️ VALE · Kazanç {_shiftFees} ₺ + bahşiş {_shiftTips} ₺ · Parkta {parked}") + "\n" + task;
        }
    }

    /// <summary>Sums hard impacts on a valet customer's car (used to cut the tip / charge damages).</summary>
    public sealed class ValetImpactProbe : MonoBehaviour
    {
        public float ImpactScore { get; private set; }

        private void OnCollisionEnter(Collision c)
        {
            if (c == null || c.contactCount == 0) return;
            if (c.GetContact(0).normal.y > 0.6f) return; // landing on the ground isn't a crash
            float v = c.relativeVelocity.magnitude;
            if (v > 2.2f) ImpactScore += v;
        }
    }
}
