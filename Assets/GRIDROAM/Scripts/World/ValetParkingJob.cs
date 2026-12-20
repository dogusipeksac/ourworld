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
        public static readonly Vector3 StandPosition = new Vector3(-106f, 0.1f, -69.0f);
        // Separate inbound and handover lanes, so an arriving customer can't block a return.
        private static readonly Vector3 Arrival = Mall + new Vector3(3.32f, .09f, -35.6f);
        private static readonly Vector3 DropOff = Mall + new Vector3(-3.32f, .09f, -35.6f);
        private static readonly float[] BayOffsetsX = { -17.35f, -14.45f, -11.55f, -8.65f, 8.65f, 11.55f, 14.45f, 17.35f };
        private const float BayZ = -58.5f;
        private const float StopSpeed = 1.5f;
        private const float LeashWarnMeters = 70f;
        private const float LeashLoseMeters = 130f;
        private const float LotSpeedLimitKmh = 30f;

        private enum Tier { Economy, Family, Premium, Luxury }
        private enum CarState { WaitingPark, Parked, Requested, Delivered }

        private sealed class ValetCar
        {
            public int Id;
            public BoxCollider Body;
            public bool FeePaid;
            public Tier Tier;
            public int Fee;
            public string NameTr, NameEn;
            public SedanVehicleController Car;
            public ValetImpactProbe Probe;
            public VehicleDamageSystem Damage;
            public float HealthAtStart = 1f;
            public bool Accepted;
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

        public static void GetValetCareerLevel(out int level, out int curXp, out int nextXp)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int xp = d != null ? Mathf.Max(0, d.valetCareerXp) : 0;
            level = 1; nextXp = 100;
            while (level < 10 && xp >= nextXp) { xp -= nextXp; level++; nextXp += 65; }
            curXp = level >= 10 ? nextXp : xp;
        }

        private readonly List<ValetCar> _cars = new List<ValetCar>(8);
        private readonly ValetCar[] _bayOwner = new ValetCar[8];
        private readonly GameObject[] _bayMarkers = new GameObject[8];
        private readonly List<Material> _mats = new List<Material>(6);
        private Material _bayTargetMat, _dropMat;
        private float _nextGuide, _nextBayCheck;
        private Camera _labelCamera;
        private Mesh _bayOutline, _returnOutline;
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
        private int _flawlessStreak;
        private float _shiftStarSum;

        // HUD
        private GameObject _hud;
        private Text _hudText;
        private Image _hudAlignFill;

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
            if (_bayOutline) Destroy(_bayOutline);
            if (_returnOutline) Destroy(_returnOutline);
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

        // One thin frame per destination. Nothing covers the asphalt or painted numbers.
        static Mesh Outline(float width,float length)
        {
            var m = new SceneryMesh();
            for(int side=-1;side<=1;side+=2)
            {
                m.Box(Vector3.right*(side*width*.5f),new(.095f,.018f,length),Color.white);
                m.Box(Vector3.forward*(side*length*.5f),new(width,.018f,.095f),Color.white);
            }
            return m.Finish("Valet target");
        }

        GameObject Marker(string label,Vector3 at,Mesh mesh,Material mat)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform,false);
            go.transform.position = new Vector3(at.x,.104f,at.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go;
        }

        private void BuildKioskAndMarkers()
        {
            _bayTargetMat = MakeMat(new Color(0.20f, 0.95f, 0.45f, 1f), 1.8f);
            _dropMat = MakeMat(new Color(1.0f, 0.72f, 0.18f, 1f), 1.6f);
            Material kioskMat = MakeMat(new Color(0.10f, 0.13f, 0.18f), 0f);
            Material signMat = MakeMat(new Color(0.98f, 0.80f, 0.26f), 1.2f);

            Transform root = transform;
            GameObject kiosk = Box("ValetKiosk", root, StandPosition + new Vector3(0f, 0.6f, 0f), new Vector3(0.9f, 1.2f, 0.6f), kioskMat, collider: true);
            Box("ValetCounterTrim", root, StandPosition + Vector3.up*1.21f, new Vector3(1.16f,.08f,.86f), signMat, false);
            var red = MakeMat(new Color(.66f,.04f,.09f),0);
            Box("ValetDeskRoof", root, StandPosition + Vector3.up*2.66f, new Vector3(2.38f,.14f,1.92f), red, false);
            Box("ValetKioskSign", root, StandPosition + new Vector3(0,2.37f,-.86f), new Vector3(2.22f,.46f,.12f), kioskMat, false);
            for(int side=-1;side<=1;side+=2)
                Box("ValetKioskPole",root,StandPosition+new Vector3(.44f*side,1.9f,.24f),new Vector3(.074f,1.42f,.074f),kioskMat,false);
            TextMesh sign = Label(root, Vector3.zero, "VALE", .078f, new Color(1f,.86f,.46f));
            sign.transform.position = StandPosition + new Vector3(0f,2.37f,-.95f);

            _kioskTrigger = kiosk.AddComponent<InteractableTrigger>();
            _kioskTrigger.Configure(InteractableKind.InspectObject, "valet_kiosk", "ui.btn.talk", 3.2f);
            RefreshKioskPrompt();

            _bayOutline=Outline(2.76f,5.28f);
            _returnOutline=Outline(3.4f,5.8f);
            for(int i=0;i<BayOffsetsX.Length;i++)
                _bayMarkers[i]=Marker($"ValetBay_{i+1}",BayCenter(i),_bayOutline,_bayTargetMat);
            _dropMarker=Marker("ValetDropOff",DropOff,_returnOutline,_dropMat);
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
            rt.sizeDelta = new Vector2(670f, 84f);
            Image bg = _hud.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(bg, OurWorldUiKit.PillSprite, new Color(0.05f, 0.08f, 0.13f, 0.88f));
            bg.raycastTarget = false;
            _hudText = OurWorldUiKit.CreateStretchText("Text", _hud.transform, "", 18, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _hudText.raycastTarget = false;
            _hudText.lineSpacing = 1.1f;

            // Live parking alignment / precision gauge along bottom edge of Valet HUD
            GameObject aBg = new GameObject("AlignBg", typeof(RectTransform), typeof(Image));
            aBg.transform.SetParent(_hud.transform, false);
            RectTransform aBgRt = (RectTransform)aBg.transform;
            aBgRt.anchorMin = new Vector2(0.06f, 0.06f); aBgRt.anchorMax = new Vector2(0.94f, 0.14f);
            aBgRt.offsetMin = Vector2.zero; aBgRt.offsetMax = Vector2.zero;
            aBg.GetComponent<Image>().color = new Color(0.10f, 0.14f, 0.22f, 0.90f);
            aBg.GetComponent<Image>().raycastTarget = false;

            GameObject aFill = new GameObject("AlignFill", typeof(RectTransform), typeof(Image));
            aFill.transform.SetParent(aBg.transform, false);
            RectTransform aFillRt = (RectTransform)aFill.transform;
            aFillRt.anchorMin = Vector2.zero; aFillRt.anchorMax = new Vector2(0f, 1f);
            aFillRt.offsetMin = Vector2.zero; aFillRt.offsetMax = Vector2.zero;
            _hudAlignFill = aFill.GetComponent<Image>();
            _hudAlignFill.color = new Color(0.24f, 0.90f, 0.56f, 1f);
            _hudAlignFill.raycastTarget = false;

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
            _labelCamera = Camera.main;
            IsShiftActive = true;
            _shiftParked = _shiftDelivered = _shiftFees = _shiftTips = _shiftPenalties = 0;
            _flawlessStreak = 0;
            _shiftStarSum = 0f;
            _nextGuide = _nextBayCheck = 0f;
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
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                ValetCar car = _cars[i];
                if (car.Accepted && car.State != CarState.Delivered)
                {
                    int damageCharge = DamageCharge(car, DamageAmount(car));
                    ApplyPenalty(damageCharge);
                    RecordReview(1f);
                }
                RemoveCar(car);
            }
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
            // keep the arrival clear: wait if anything solid is parked on it
            if (Physics.CheckBox(Arrival + Vector3.up * 1f, new Vector3(1.2f, 0.7f, 2.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                _nextArrival = Time.time + 4f;
                return;
            }

            var roll = RollCustomer();
            _carCounter++;
            GameObject go = Instantiate(prefab, Arrival + Vector3.up * 0.25f, Quaternion.identity);
            go.name = $"ValetCustomerCar_{_carCounter:00}";
            go.SetActive(true);
            SedanVehicleController car = go.GetComponent<SedanVehicleController>();
            if (car == null) { Destroy(go); return; }
            car.HoldBrakeUntilRelease = true;
            if (!string.IsNullOrEmpty(roll.chassis)) car.ApplyDealershipChassisFromId(roll.chassis);
            car.SetFuel(Random.Range(0.45f, 0.95f));
            TintPaint(car, roll.paint);

            InteractableTrigger trig = go.GetComponent<InteractableTrigger>() ?? go.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.TownVehicle, $"valet_car_{_carCounter:00}", "ui.btn.drive", 4.2f);
            trig.SetCustomPrompt($"🅿️ {roll.tr} sür ({roll.fee} ₺)", $"🅿️ Drive {roll.en} ({roll.fee} ₺)");

            var v = new ValetCar
            {
                Body = go.GetComponent<BoxCollider>(), Id = _carCounter, Tier = roll.tier, Fee = roll.fee, NameTr = roll.tr, NameEn = roll.en, Car = car,
                Probe = go.AddComponent<ValetImpactProbe>(),
                Damage = go.GetComponent<VehicleDamageSystem>(),
                State = CarState.WaitingPark, ArrivedAt = Time.time
            };
            v.HealthAtStart = v.Damage != null ? v.Damage.HealthNormalized : 1f;
            v.Label = Label(go.transform, new Vector3(0f, 2.3f, 0f), "", 0.07f, new Color(1f, 0.86f, 0.30f));
            _cars.Add(v);
            UpdateCarLabel(v);
            mode.RefreshInteractablesCache();

            GameFeelAudio.SpawnBurst(Arrival + Vector3.up * 1.2f, roll.paint, 12, 0.8f);
            RealWorldDetailsSystem.PlayCarAlarmChirp(Arrival, highTone: false);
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
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int s = 0; s < mats.Length; s++)
                {
                    if (mats[s] == null) continue;
                    string n = mats[s].name;
                    if (n.IndexOf("Paint", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                        n.IndexOf("Body", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    r.GetPropertyBlock(mpb, s);
                    mpb.SetColor("_BaseColor", paint);
                    mpb.SetColor("_Color", paint);
                    r.SetPropertyBlock(mpb, s);
                }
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
                _nextArrival = now + Random.Range(16f, 28f);
                SpawnCustomer();
            }

            SedanVehicleController driving = mode.IsDriving ? mode.CurrentVehicle : null;
            bool anyRequested = false;
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                ValetCar v = _cars[i];
                if (v.Car == null)
                {
                    if (v.Bay >= 0 && _bayOwner[v.Bay] == v) _bayOwner[v.Bay] = null;
                    _cars.RemoveAt(i);
                    continue;
                }

                if (v.Label != null && _labelCamera != null)
                    v.Label.transform.rotation = Quaternion.LookRotation(v.Label.transform.position - _labelCamera.transform.position);

                if (v.State == CarState.Delivered)
                {
                    if (now >= v.DespawnAt) RemoveCar(v);
                    continue;
                }

                bool playerHasIt = driving == v.Car;
                if (v.SettleCheckAt > 0f)
                {
                    if (playerHasIt) v.SettleCheckAt = -1f;               // got back in: cancel
                    else if (now >= v.SettleCheckAt && v.Car.SpeedKmh < StopSpeed) { v.SettleCheckAt = -1f; JudgeAfterExit(v); }
                    else if (now >= v.SettleCheckAt + 4f) { v.SettleCheckAt = -1f; JudgeAfterExit(v); }
                    if (v.State == CarState.Delivered || v.Car == null) continue;
                }
                if (playerHasIt)
                {
                    v.Accepted = true;
                    v.MaxLotSpeed = Mathf.Max(v.MaxLotSpeed, v.Car.SpeedKmh);
                    if (v.State == CarState.WaitingPark && now >= _nextBayCheck)
                    {
                        _nextBayCheck = now + .55f;
                        if (v.Bay < 0 || Occupied(v.Bay, v.Car)) ReserveBay(v);
                    }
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

            ValetCar parkingNow = null;
            foreach (ValetCar v in _cars) if (v.State == CarState.WaitingPark && driving == v.Car) parkingNow = v;
            for (int b=0;b<_bayMarkers.Length;b++)
            {
                bool target=parkingNow != null && parkingNow.Bay==b;
                if (_bayMarkers[b].activeSelf!=target) _bayMarkers[b].SetActive(target);
            }
            ValetCar deliveringNow = null;
            foreach (ValetCar v in _cars) if (v.State == CarState.Requested && driving == v.Car) deliveringNow = v;
            if (_dropMarker.activeSelf != anyRequested) _dropMarker.SetActive(anyRequested);
            if (now < _nextGuide) return;
            _nextGuide=now+.25f;

            RefreshHud(parkingNow, deliveringNow);
        }

        readonly Collider[] _overlaps = new Collider[24];

        bool Occupied(int bay,SedanVehicleController own)
        {
            int count = Physics.OverlapBoxNonAlloc(BayCenter(bay)+Vector3.up, new Vector3(1.32f,.68f,2.48f),
                _overlaps,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var other=_overlaps[i].GetComponentInParent<SedanVehicleController>();
                if(other && other!=own) return true;
            }
            return false;
        }

        private void ReserveBay(ValetCar v)
        {
            if(v.Bay>=0) _bayOwner[v.Bay]=null;
            v.Bay=-1;
            int best = -1;
            float bestD = float.MaxValue;
            Vector3 p = v.Car.transform.position;
            for (int i = 0; i < _bayOwner.Length; i++)
            {
                if (_bayOwner[i] != null || Occupied(i,v.Car)) continue;
                float d = (BayCenter(i) - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) { UpdateCarLabel(v); return; }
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
                int penalty = Mathf.Max(25, v.Fee) + DamageCharge(v, DamageAmount(v));
                RecordReview(1f);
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
                if (v.FeePaid)
                {
                    UpdateCarLabel(v);
                    return;
                }
                v.FeePaid=true;
                v.ParkedAt = Time.time;
                v.ReturnAfter = Random.Range(40f, 75f);
                v.ParkPrecision = Mathf.Clamp01(1f - centreErr / 1.0f) * Mathf.Clamp01(1f - yawErr / 25f);
                _shiftParked++;
                _shiftFees += CareerSystem.Pay(CareerSystem.Valet, v.Fee);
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
                if (!Measure(v,DropOff,true).Ready)
                {
                    mode?.RaiseStatusMessage(En
                        ? "🅿️ Bring the car right up to the glowing entrance spot."
                        : "🅿️ Arabayı girişteki parlayan teslim noktasına getir.");
                    return;
                }
                Deliver(v);
            }
        }

        // Project the vehicle rectangle onto both bay axes. Nose-in and reverse use the same test.
        private readonly struct Alignment
        {
            public readonly float X,Z,Yaw,WidthError,LengthError;
            public readonly bool Ready;
            public float Distance => Mathf.Sqrt(X*X+Z*Z);
            public Alignment(Vector3 offset,float yaw,float halfWidth,float halfLength,float speed,bool handover)
            {
                X=offset.x;
                Z=offset.z;
                float angle=Mathf.Abs(Mathf.DeltaAngle(yaw,0));
                Yaw=Mathf.Min(angle,180-angle);
                float sin=Mathf.Sin(Yaw*Mathf.Deg2Rad), cos=Mathf.Cos(Yaw*Mathf.Deg2Rad);
                WidthError=Mathf.Abs(X)+halfWidth*cos+halfLength*sin-(handover?1.73f:1.45f);
                LengthError=Mathf.Abs(Z)+halfLength*cos+halfWidth*sin-(handover?2.9f:2.7f);
                Ready=WidthError<=0 && LengthError<=0 && speed<StopSpeed;
            }
        }

        static Alignment Measure(ValetCar v,Vector3 destination,bool handover)
        {
            var body=v.Body;
            var tr=v.Car.transform;
            Vector3 centre=body?tr.TransformPoint(body.center):tr.position;
            var size=body?Vector3.Scale(body.size,tr.lossyScale):new Vector3(1.9f,1,4.46f);
            return new Alignment(centre-destination,tr.eulerAngles.y,Mathf.Abs(size.x)*.5f,
                Mathf.Abs(size.z)*.5f,v.Car.SpeedKmh,handover);
        }

        private bool IsInBay(ValetCar v,out float centreErr,out float yawErr)
        {
            var a=Measure(v,BayCenter(v.Bay),false);
            centreErr=a.Distance;
            yawErr=a.Yaw;
            return a.Ready && !Occupied(v.Bay,v.Car);
        }

        string Guide(ValetCar v,bool returning)
        {
            if(!returning && v.Bay<0) return En?"Waiting for an empty bay":"Boş yer aranıyor";
            string target=returning?(En?"Return":"Teslim"):$"P{v.Bay+1}";
            var a=Measure(v,returning?DropOff:BayCenter(v.Bay),returning);
            if(a.Ready) return target+(En?"  ·  In position. Step out.":"  ·  Tamam. Araçtan in.");
            if(a.Distance>5) return $"{target}  ·  {a.Distance:0.0} m  ·  {v.Car.SpeedKmh:0} km/h";
            if(a.Yaw>10) return $"{target}  ·  {a.Yaw:0}°  ·  "+(En?"Straighten the car":"Aracı düzelt");
            if(a.WidthError<=0 && a.LengthError<=0) return target+(En?"  ·  Brake to stop":"  ·  Frenle ve dur");
            bool across=a.WidthError>a.LengthError;
            var delta=across?Vector3.right*a.X:Vector3.forward*a.Z;
            Vector3 local=v.Car.transform.InverseTransformDirection(-delta);
            string dir=across?(local.x>0?(En?"Right":"Sağa"):(En?"Left":"Sola")):
                (local.z>0?(En?"Forward":"İleri"):(En?"Back":"Geri"));
            return $"{target}  ·  {dir} {delta.magnitude:0.00} m  ·  {a.Yaw:0}°";
        }

        private static float DamageAmount(ValetCar v)
        {
            float healthLoss = v.Damage != null ? Mathf.Max(0f, v.HealthAtStart - v.Damage.HealthNormalized) : 0f;
            return Mathf.Max(healthLoss, v.Probe != null ? v.Probe.ImpactScore / 60f : 0f);
        }

        private static int DamageCharge(ValetCar v, float damage)
        {
            float strict = v.Tier == Tier.Luxury ? 0.6f : 1f;
            return damage > 0.03f * strict ? Mathf.Clamp(Mathf.RoundToInt(v.Fee * damage * 3f + 15f), 15, 250) : 0;
        }

        private static void RecordReview(float stars)
        {
            var sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return;
            var d = sm.Data;
            d.transportValetRating = TransportShift.Review(d.transportValetRating, d.transportValetReviews++, stars);
            sm.Save();
        }

        private void Deliver(ValetCar v)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            float parkTime = v.ParkedAt - v.ArrivedAt;
            float returnTime = Time.time - v.RequestAt;
            float damage = DamageAmount(v);

            float parkSpeed = parkTime < 20f ? 1f : parkTime < 40f ? 0.6f : parkTime < 70f ? 0.3f : 0f;
            float returnSpeed = returnTime < 25f ? 1f : returnTime < 45f ? 0.6f : returnTime < 75f ? 0.25f : 0f;
            float tipRate = 0.05f + 0.15f * parkSpeed + 0.15f * v.ParkPrecision + 0.15f * returnSpeed;
            float tierMult = v.Tier == Tier.Luxury ? 1.25f : v.Tier == Tier.Premium ? 1.1f : 1f;

            List<string> notes = new List<string>(3);
            int penalty = DamageCharge(v, damage);
            float strict = v.Tier == Tier.Luxury ? 0.6f : 1f; // luxury owners notice smaller scratches
            if (damage > 0.15f * strict)
            {
                tipRate = 0f;

                notes.Add(En ? $"damaged the car (-{penalty} ₺)" : $"arabaya hasar verdin (-{penalty} ₺)");
            }
            else if (damage > 0.03f * strict)
            {
                tipRate *= 0.4f;
                notes.Add(En ? $"small scratch (-{penalty} ₺)" : $"ufak çizik (-{penalty} ₺)");
            }
            if (v.MaxLotSpeed > LotSpeedLimitKmh)
            {
                tipRate *= 0.5f;
                notes.Add(En ? $"too fast ({v.MaxLotSpeed:0} km/h)" : $"çok hızlı sürdün ({v.MaxLotSpeed:0} km/s)");
            }

            SaveData sd = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            GetValetCareerLevel(out int valetLv, out _, out _);
            float careerMul = 1f + (valetLv - 1) * 0.06f;
            float redCarpetMul = (sd != null && sd.hasValetRedCarpet) ? 1.25f : 1f;
            float sensorPrecision = (sd != null && sd.hasValetParkSensor) ? Mathf.Clamp01(v.ParkPrecision + 0.18f) : v.ParkPrecision;
            tipRate = 0.05f + 0.15f * parkSpeed + 0.15f * sensorPrecision + 0.15f * returnSpeed;
            if (damage > 0.15f * strict) tipRate = 0f;
            else if (damage > 0.03f * strict) tipRate *= 0.4f;
            if (v.MaxLotSpeed > LotSpeedLimitKmh) tipRate *= 0.5f;

            // Consecutive scratch-free streak multiplier (up to 2.0x VIP tip!) + VIP Rush fast-return bonus!
            if (damage <= 0.03f * strict && penalty == 0) _flawlessStreak++;
            else _flawlessStreak = 0;
            float streakMul = Mathf.Min(2.0f, 1f + Mathf.Max(0, _flawlessStreak - 1) * 0.20f);
            int vipRushBonus = (v.Tier >= Tier.Premium && returnTime < 22f && penalty == 0) ? 120 : 0;
            if (vipRushBonus > 0) notes.Add(En ? $"⚡ VIP Rush +{vipRushBonus} ₺" : $"⚡ VIP Hızlı Teslim +{vipRushBonus} ₺");
            if (_flawlessStreak >= 2) notes.Add(En ? $"🔥 {_flawlessStreak}x Streak" : $"🔥 {_flawlessStreak}x Çiziksiz Seri");

            int tip = Mathf.RoundToInt(v.Fee * tipRate * tierMult * careerMul * redCarpetMul * streakMul) + vipRushBonus;
            float stars = Mathf.Clamp(1f + 4f * (tipRate / 0.5f), 1f, 5f);
            if (penalty > 0) stars = damage > 0.15f * strict ? 1f : Mathf.Min(stars, 3f);
            RecordReview(stars);

            if (tip > 0) tip = CareerSystem.Pay(CareerSystem.Valet, tip, countsAsJob: false);
            if (penalty > 0) ApplyPenalty(penalty);
            if (sd != null)
            {
                sd.valetTotalDelivered++;
                if (stars >= 4.5f) sd.valetPerfectParks++;
                sd.valetTotalEarnings += Mathf.Max(0, v.Fee + tip - penalty);
                sd.valetCareerXp += stars >= 4.5f ? 55 : (penalty > 0 ? 10 : 35);
                SaveManager.Instance.Save();
            }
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
            int take = 0;
            SaveManager sm = SaveManager.Instance;
            if (sm != null)
            {
                take = Mathf.Min(amount, Mathf.Max(0, sm.Data.money));
                if (take > 0) sm.TrySpend(take);
            }
            _shiftPenalties += take;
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
            float alignScore = 0f;
            if (parking != null)
            {
                task = Guide(parking, false);
                if (parking.Bay >= 0)
                {
                    var a = Measure(parking, BayCenter(parking.Bay), false);
                    alignScore = a.Ready ? 1f : Mathf.Clamp01(1f - (a.Distance / 8f)) * Mathf.Clamp01(1f - (a.Yaw / 45f));
                }
            }
            else if (delivering != null)
            {
                task = Guide(delivering, true);
                var a = Measure(delivering, DropOff, true);
                alignScore = a.Ready ? 1f : Mathf.Clamp01(1f - (a.Distance / 10f));
            }
            else if (requested > 0) task = En ? $"{requested} owner(s) waiting at the entrance!" : $"{requested} müşteri girişte bekliyor!";
            else if (waiting > 0) task = En ? "A car is waiting at the entrance" : "Girişte park bekleyen araç var";
            else task = En ? "Waiting for the next customer…" : "Sıradaki müşteri bekleniyor…";

            if (_hudAlignFill != null)
            {
                _hudAlignFill.rectTransform.anchorMax = new Vector2(alignScore, 1f);
                _hudAlignFill.color = alignScore >= 0.92f
                    ? new Color(0.24f, 0.95f, 0.52f, 1f)
                    : (alignScore >= 0.45f ? new Color(0.98f, 0.78f, 0.24f, 1f) : new Color(0.22f, 0.72f, 0.96f, 1f));
            }

            string streakStr = _flawlessStreak >= 2 ? $" · 🔥 {_flawlessStreak}x" : "";
            _hudText.text = (En
                ? $"VALET · Earned {_shiftFees} ₺ + tips {_shiftTips} ₺ · Parked {parked}{streakStr}"
                : $"VALE · Kazanç {_shiftFees} ₺ + bahşiş {_shiftTips} ₺ · Parkta {parked}{streakStr}") + "\n" + task;
        }
    }

    /// <summary>Sums hard impacts on a valet customer's car (used to cut the tip / charge damages).</summary>
    public sealed class ValetImpactProbe : MonoBehaviour
    {
        public float ImpactScore { get; private set; }
        private float _lastHitTime = -10f;

        private void OnCollisionEnter(Collision c)
        {
            if (c == null || c.contactCount == 0) return;
            if (Time.time - _lastHitTime < 0.35f) return;
            if (c.GetContact(0).normal.y > 0.6f) return; // landing on the ground isn't a crash
            float v = c.relativeVelocity.magnitude;
            if (v > 2.2f)
            {
                ImpactScore += v;
                _lastHitTime = Time.time;
            }
        }
    }
}
