using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>
    /// Bay 3 of the service complex: lift, tools, parts shelf and wash corner for the player's own car. Repairs are played
    /// step by step on the real car with the same work runner the customer bays use.
    /// </summary>
    public sealed class OwnCarBay : MonoBehaviour
    {
        public static OwnCarBay Instance { get; private set; }
        /// <summary>Where the centre of the car stands, nose to the north wall.</summary>
        public static readonly Vector3 Position = new Vector3(141.2f, 0f, 31.2f);
        private const float LiftHeight = 1.12f;

        public RepairDef Op { get; private set; }
        public int Step { get; private set; }
        public bool Working => _working;
        public float LiftLevel => _lift;
        public event Action Changed;

        private Action _install;
        private bool _working, _paused, _finishedStep, _raised;
        private float _quality, _partQuality, _lift, _liftTarget;
        private int _checks, _cost;
        private float _conditionBefore;
        private Transform _carriage, _shelf;
        private Vector3 _carGround;
        private Quaternion _carRot;
        private Rigidbody _held;
        private AudioSource _motor;
        private int _shelfCount = -1;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_OwnCarBay").AddComponent<OwnCarBay>();
        }

        private void Awake() => Instance = this;
        private void ClearPlants() => SimKit.ClearPlants(new Bounds(Position + new Vector3(0f, 0f, -5f), new Vector3(9.4f, 8f, 24f)));

        private readonly List<Renderer> _shell = new List<Renderer>();
        /// <summary>Walls and roof disappear while the tuning camera circles the car.</summary>
        public void ShowShell(bool on) { foreach (Renderer r in _shell) if (r != null) r.enabled = on; }

        private void Start()
        {
            Build();
            ClearPlants(); Invoke(nameof(ClearPlants), 6f);
            PlayerModeController m = PlayerModeController.Instance;
            if (m != null) { m.OnInteracted += Interacted; m.OnEnteredVehicle += Entered; m.RefreshInteractablesCache(); }
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveLoaded += Loaded;
        }

        private void OnDestroy()
        {
            PlayerModeController m = PlayerModeController.Instance;
            if (m != null) { m.OnInteracted -= Interacted; m.OnEnteredVehicle -= Entered; }
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveLoaded -= Loaded;
            if (Instance == this) Instance = null;
        }

        private void Loaded(SaveData d) => Cancel();

        private void Interacted(InteractableTrigger t)
        {
            if (t == null) return;
            if (t.InteractableId == "own_car_bay") { if (Op != null && _paused) Resume(); else ServicePanel.Open(0); }
            else if (t.InteractableId == "own_car_wash") CarWashSession.Begin(VehicleGarage.Car);
            else if (t.InteractableId == "own_car_tuning") TuningPanel.Open(0);
        }

        // --- Car on the lift -----------------------------------------------------------------------------------------

        public bool CarInBay(out string why)
        {
            SedanVehicleController car = VehicleGarage.Car;
            why = En ? "Park your car in Bay 3 first, nose in." : "Önce aracını 3. perona, burnu içeride park et.";
            if (car == null) return false;
            Vector3 d = car.transform.position - Position; d.y = 0f;
            if (Mathf.Abs(d.x) > 1.6f || Mathf.Abs(d.z) > 2.4f || Vector3.Angle(car.transform.forward, Vector3.forward) > 30f) return false;
            if (car.SpeedKmh > 2f) { why = En ? "Stop the car first." : "Önce aracı durdur."; return false; }
            why = ""; return true;
        }

        private void Hold(SedanVehicleController car)
        {
            if (_held != null) return;
            _held = car.GetComponent<Rigidbody>();
            _held.linearVelocity = _held.angularVelocity = Vector3.zero;
            _held.isKinematic = true;
            _carGround = new Vector3(Position.x, car.transform.position.y, Position.z);
            _carRot = Quaternion.identity;
        }

        private void Release()
        {
            if (_held == null) return;
            _held.isKinematic = false; _held = null;
        }

        private void Entered(SedanVehicleController car) { if (_held != null && car == VehicleGarage.Car) Cancel(); }

        private void Update()
        {
            bool moving = Mathf.Abs(_lift - _liftTarget) > .002f;
            _lift = Mathf.MoveTowards(_lift, _liftTarget, Time.deltaTime * .62f);
            if (_motor != null) { if (moving && !_motor.isPlaying) _motor.Play(); else if (!moving && _motor.isPlaying) _motor.Stop(); }
            if (_carriage != null) _carriage.localPosition = Vector3.up * (.08f + _lift);
            if (_held != null)
            {
                Transform t = _held.transform;
                float k = 1f - Mathf.Exp(-5f * Time.deltaTime);
                Vector3 flat = Vector3.Lerp(t.position, _carGround, k);
                t.SetPositionAndRotation(new Vector3(flat.x, _carGround.y + _lift, flat.z), Quaternion.Slerp(t.rotation, _carRot, k));
            }
            if (VehicleGarage.Live != null)
            {
                int n = 0; foreach (PartStack s in VehicleGarage.Live.automotive.parts) n += s.count;
                if (n != _shelfCount) ShowShelf(n);
            }
            if (!_working) return;
            AutoServiceLiveActionRunner r = AutoServiceLiveActionRunner.Instance;
            if (r != null && r.IsRunning) return;
            if (_finishedStep) { _finishedStep = false; Step++; if (Step >= Op.steps.Length) { Finish(); return; } }
            else if (r != null && _started) { _working = false; _paused = true; Say(En ? "Work paused. Use the bay again to continue." : "İş durdu. Devam etmek için perona tekrar bas."); Changed?.Invoke(); return; }
            Play();
        }

        private bool _started;

        // --- Repair ----------------------------------------------------------------------------------------------------

        public bool CanStart(RepairDef op, out string why)
        {
            SaveData d = VehicleGarage.Live;
            if (Op != null) { why = En ? "Finish the job on the lift first." : "Önce liftteki işi bitir."; return false; }
            if (!CarInBay(out why)) return false;
            KuzeyyakaAutoServiceComplex.GetMechanicLevel(out int level, out _, out _);
            if (level < op.level) { why = En ? $"Needs mechanic level {op.level}" : $"Tamirci seviyesi {op.level} gerekli"; return false; }
            foreach (string part in op.parts)
                if (PartsStore.Count(d.automotive.parts, part) <= 0) { why = (En ? "Missing part: " : "Eksik parça: ") + AutomotiveCatalog.Get<PartDef>(part).Name; return false; }
            if (d.money < op.labour) { why = En ? $"Bay fee is {op.labour} ₺" : $"Peron ücreti {op.labour} ₺"; return false; }
            why = ""; return true;
        }

        /// <summary>Fits a tuning part with real work steps; the part is already paid for.</summary>
        public bool BeginInstall(RepairDef op, Action done, out string why)
        {
            if (Op != null) { why = En ? "Finish the job on the lift first." : "Önce liftteki işi bitir."; return false; }
            if (!CarInBay(out why)) return false;
            PlayerModeController m = PlayerModeController.Instance;
            if (m.IsDriving) m.TryExitVehicle();
            _install = done; Op = op; Step = 0; _quality = 0f; _checks = 0; _partQuality = 1f; _paused = false; _started = false;
            Hold(VehicleGarage.Car); _working = true;
            Changed?.Invoke();
            return true;
        }

        public bool Begin(RepairDef op, out string why)
        {
            if (!CanStart(op, out why)) return false;
            SaveData d = VehicleGarage.Live;
            if (!SaveManager.Instance.TrySpend(op.labour)) { why = En ? "Not enough money" : "Paran yetmiyor"; return false; }
            _cost = op.labour; _partQuality = 1f;
            foreach (string part in op.parts)
            {
                PartsStore.Take(d.automotive.parts, part, out float q);
                _partQuality = Mathf.Min(_partQuality, q);
                _cost += AutomotiveCatalog.Get<PartDef>(part).price;
            }
            PlayerModeController m = PlayerModeController.Instance;
            if (m.IsDriving) m.TryExitVehicle();
            Op = op; Step = 0; _quality = 0f; _checks = 0; _paused = false; _started = false;
            _conditionBefore = VehicleHealth.Get(d, VehicleGarage.Active, AutomotiveCatalog.Component(op.component));
            Hold(VehicleGarage.Car);
            _working = true;
            Changed?.Invoke();
            return true;
        }

        public void Resume() { if (Op == null || _working) return; _paused = false; _started = false; _working = true; Hold(VehicleGarage.Car); }

        /// <summary>Anchor of a work point and where to stand for it, both in car space.</summary>
        public static void WorkPoint(string at, out Vector3 part, out Vector3 stand)
        {
            switch (at)
            {
                case "wheelFL": part = new Vector3(-.9f, .34f, 1.38f); stand = new Vector3(-1.72f, 0f, 1.16f); break;
                case "wheelFR": part = new Vector3(.9f, .34f, 1.38f); stand = new Vector3(1.72f, 0f, 1.16f); break;
                case "wheelRL": part = new Vector3(-.9f, .34f, -1.32f); stand = new Vector3(-1.72f, 0f, -1.16f); break;
                case "wheelRR": part = new Vector3(.9f, .34f, -1.32f); stand = new Vector3(1.72f, 0f, -1.16f); break;
                case "under": part = new Vector3(-.55f, .3f, 1.02f); stand = new Vector3(-1.72f, 0f, 1.16f); break;
                case "tail": part = new Vector3(-.42f, .32f, -2.15f); stand = new Vector3(-.6f, 0f, -2.95f); break;
                case "dash": part = new Vector3(-.92f, .98f, .25f); stand = new Vector3(-1.72f, 0f, .1f); break;
                case "doorL": part = new Vector3(-.93f, .72f, -.2f); stand = new Vector3(-1.72f, 0f, -.2f); break;
                case "doorR": part = new Vector3(.93f, .72f, -.2f); stand = new Vector3(1.72f, 0f, -.2f); break;
                case "glass": part = new Vector3(-.62f, 1.12f, .85f); stand = new Vector3(-1.72f, 0f, .9f); break;
                case "lightL": part = new Vector3(-.62f, .7f, 2.12f); stand = new Vector3(-.75f, 0f, 2.92f); break;
                case "lightR": part = new Vector3(.62f, .7f, 2.12f); stand = new Vector3(.75f, 0f, 2.92f); break;
                case "lift": part = new Vector3(-2.35f, 1.3f, -.35f); stand = new Vector3(-1.72f, 0f, -1.16f); break;
                default: part = new Vector3(-.3f, .92f, 1.85f); stand = new Vector3(-.4f, 0f, 2.92f); break;
            }
        }

        private void Play()
        {
            RepairStep s = Op.steps[Step];
            WorkPoint(s.at, out Vector3 part, out Vector3 stand);
            bool liftStep = s.at == "lift";
            if (!liftStep && s.at != "tail") part.y += _lift;
            Enum.TryParse(s.tool, out ServiceTool tool);
            KuzeyyakaAutoServiceComplex.GetMechanicLevel(out int level, out _, out _);
            float seconds = s.seconds * Mathf.Lerp(1.1f, .75f, Mathf.InverseLerp(1f, 8f, level));
            _started = true;
            RepairDef op = Op; int index = Step;
            AutoServiceLiveActionRunner runner = AutoServiceLiveActionRunner.EnsureInstance();
            runner.RunAction(Position + stand, Position + part, $"{op.Name}  {Step + 1}/{op.steps.Length} · {s.Text}", new Color(.2f, .8f, .72f), s.low && _lift < .3f, seconds, -1, () =>
            {
                if (Op != op || Step != index) return;
                if (liftStep) { _raised = !_raised; _liftTarget = _raised ? LiftHeight : 0f; }
                if (s.torque)
                {
                    bool good = runner.Torque >= .37f && runner.Torque <= .63f;
                    _quality += good ? 1f : .72f; _checks++;
                    Say(good ? (En ? "Torque is right" : "Tork tam yerinde") : (En ? "Torque was off: the repair will not last as long" : "Tork kaçtı: onarım daha kısa dayanır"));
                }
                GameFeelAudio.PlayImpactWrenchBurst();
                _finishedStep = true;
            }, tool, false, s.torque);
        }

        private void Finish()
        {
            _working = false;
            SaveData d = VehicleGarage.Live; VehicleRecord r = VehicleGarage.Active;
            float quality = (_checks > 0 ? _quality / _checks : 1f) * _partQuality;
            RepairDef op = Op;
            if (_install != null)
            {
                Action done = _install; _install = null;
                done();
                d.mechanicXp += 18;
                Op = null; _raised = false; _liftTarget = 0f;
                Invoke(nameof(Release), _lift / .62f + .1f);
                VehicleGarage.Apply(); SaveManager.Instance.Save();
                GameFeelAudio.PlayMilestoneFanfare();
                Say(En ? $"{op.nameEn} fitted" : $"{op.nameTr} takıldı");
                Changed?.Invoke();
                return;
            }
            VehicleHealth.Complete(d, r, op, quality);
            if (op.id == "dent" || op.id == "panel") VehicleGarage.Car.RepairVehicleCareVisuals();
            VehicleComponent c = AutomotiveCatalog.Component(op.component);
            Log(r, "repair", op.nameTr, op.nameEn, op.parts, _cost, _conditionBefore, VehicleHealth.Get(d, r, c));
            d.mechanicXp += 14 + op.level * 8;
            Op = null; _raised = false; _liftTarget = 0f;
            Invoke(nameof(Release), _lift / .62f + .1f);
            VehicleGarage.Apply();
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            Say(En ? $"{op.nameEn} finished · quality {quality * 100:0}%" : $"{op.nameTr} tamam · kalite %{quality * 100:0}");
            Changed?.Invoke();
        }

        /// <summary>Abandons the job; parts already opened are used up.</summary>
        public void Cancel()
        {
            _install = null;
            Op = null; _working = _paused = _raised = false; _lift = _liftTarget = 0f;
            Release();
            Changed?.Invoke();
        }

        public static void Log(VehicleRecord r, string kind, string tr, string en, string[] parts, int cost, float before, float after)
        {
            string N(bool e) => parts == null ? "" : string.Join(", ", Array.ConvertAll(parts, p => { PartDef x = AutomotiveCatalog.Get<PartDef>(p); return x == null ? p : e ? x.nameEn : x.nameTr; }));
            r.history.Insert(0, new ServiceEntry { kind = kind, textTr = tr, textEn = en, partsTr = N(false), partsEn = N(true), cost = cost, km = r.odometerKm, before = before, after = after, day = VehicleGarage.Live.gameDayCount, hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f });
            if (r.history.Count > 60) r.history.RemoveRange(60, r.history.Count - 60);
        }

        private static void Say(string s) => PlayerModeController.Instance?.RaiseStatusMessage(s);

        // --- Building ----------------------------------------------------------------------------------------------------

        private void Build()
        {
            Transform root = SimKit.Group("OwnCarBay", transform, new Vector3(Position.x, 0f, Position.z));
            Material floor = SimKit.Mat(new Color(.42f, .43f, .45f), .35f), asphalt = SimKit.Mat(new Color(.17f, .175f, .19f), .15f), wall = SimKit.Mat(new Color(.80f, .76f, .68f), .12f), steel = SimKit.Mat(new Color(.13f, .16f, .21f), .5f, .4f),
                blue = SimKit.Mat(new Color(.11f, .28f, .52f), .55f, .2f), yellow = SimKit.Mat(new Color(.95f, .74f, .12f), .3f), roof = SimKit.Mat(new Color(.52f, .24f, .17f), .15f), red = SimKit.Mat(new Color(.72f, .13f, .12f), .5f), chrome = SimKit.Mat(new Color(.8f, .83f, .88f), .85f, .8f), rubber = SimKit.Mat(new Color(.07f, .07f, .08f), .1f), wood = SimKit.Mat(new Color(.45f, .31f, .19f), .2f);
            SimKit.Box("Drive", root, new Vector3(0f, .018f, -16.4f), new Vector3(6.4f, .04f, 22.4f), asphalt);
            SimKit.Box("Floor", root, new Vector3(0f, .03f, .3f), new Vector3(8.8f, .06f, 11f), floor);
            foreach (float x in new[] { -1.55f, 1.55f }) SimKit.Box("Guide", root, new Vector3(x, .066f, -1f), new Vector3(.12f, .01f, 8f), yellow);
            SimKit.Box("BackWall", root, new Vector3(0f, 2.1f, 5.6f), new Vector3(8.8f, 4.2f, .3f), wall, true);
            SimKit.Box("EastWall", root, new Vector3(4.3f, 2.1f, .8f), new Vector3(.3f, 4.2f, 9.6f), wall, true);
            foreach (float x in new[] { -4.2f, 4.2f }) SimKit.Box("Post", root, new Vector3(x, 2.1f, -4.2f), new Vector3(.28f, 4.2f, .28f), steel, true);
            SimKit.Box("Roof", root, new Vector3(0f, 4.35f, .6f), new Vector3(9.4f, .22f, 10.8f), roof);
            SimKit.Box("Fascia", root, new Vector3(0f, 4.55f, -4.85f), new Vector3(9.4f, .8f, .2f), steel);
            SimKit.Sign(En ? "BAY 3 · YOUR CAR · REPAIR & WASH" : "PERON 3 · KENDİ ARACIN · TAMİR VE YIKAMA", root, new Vector3(0f, 4.55f, -4.97f), 0f, .042f, new Color(1f, .86f, .34f));
            // Two-post lift with moving carriage.
            foreach (float x in new[] { -2.55f, 2.55f })
            {
                SimKit.Box("LiftBase", root, new Vector3(x, .09f, 0f), new Vector3(.6f, .06f, .7f), steel);
                SimKit.Box("LiftPost", root, new Vector3(x, 1.75f, 0f), new Vector3(.28f, 3.4f, .34f), blue, true);
            }
            SimKit.Box("LiftBeam", root, new Vector3(0f, 3.5f, 0f), new Vector3(5.4f, .2f, .28f), blue);
            SimKit.Box("LiftControl", root, new Vector3(-2.5f, 1.35f, -.24f), new Vector3(.18f, .3f, .1f), SimKit.Mat(new Color(.92f, .44f, .1f), .4f));
            _carriage = SimKit.Group("Carriage", root);
            foreach (float x in new[] { -1f, 1f })
            {
                SimKit.Box("Slide", _carriage, new Vector3(x * 2.36f, .3f, 0f), new Vector3(.2f, .6f, .42f), steel);
                foreach (float z in new[] { -1f, 1f })
                {
                    SimKit.Box("Arm", _carriage, new Vector3(x * 1.6f, .07f, z * .5f), new Vector3(1.6f, .08f, .12f), yellow, false, Quaternion.Euler(0f, x * z * -32f, 0f));
                    SimKit.Cyl("Pad", _carriage, new Vector3(x * .92f, .14f, z * .95f), .1f, .06f, rubber);
                }
            }
            // Workshop equipment along the walls, clear of the walking lane.
            Transform chest = SimKit.Group("ToolChest", root, new Vector3(-3.3f, 0f, 5f), 0f);
            SimKit.Box("Body", chest, new Vector3(0f, .5f, 0f), new Vector3(1.1f, .95f, .5f), red, true);
            for (int i = 0; i < 4; i++) { SimKit.Box("Drawer", chest, new Vector3(0f, .2f + i * .2f, -.26f), new Vector3(1f, .17f, .02f), red); SimKit.Box("Handle", chest, new Vector3(0f, .25f + i * .2f, -.285f), new Vector3(.8f, .02f, .02f), chrome); }
            Transform bench = SimKit.Group("Bench", root, new Vector3(2.6f, 0f, 5.05f));
            SimKit.Box("Top", bench, new Vector3(0f, .9f, 0f), new Vector3(2.2f, .08f, .6f), wood, true);
            foreach (float x in new[] { -1f, 1f }) SimKit.Box("Leg", bench, new Vector3(x, .45f, 0f), new Vector3(.08f, .86f, .5f), steel);
            SimKit.Box("Vise", bench, new Vector3(.8f, 1.03f, -.1f), new Vector3(.24f, .18f, .2f), blue);
            SimKit.Box("Computer", bench, new Vector3(-.5f, 1.18f, .1f), new Vector3(.52f, .36f, .04f), steel);
            SimKit.Box("Screen", bench, new Vector3(-.5f, 1.18f, .075f), new Vector3(.47f, .31f, .01f), SimKit.Mat(new Color(.12f, .5f, .55f), .7f, 0f, 1.2f));
            // Balancer, compressor, waste oil drum, fire extinguisher.
            Transform bal = SimKit.Group("WheelBalancer", root, new Vector3(3.7f, 0f, 2.6f), -90f);
            SimKit.Box("Body", bal, new Vector3(0f, .5f, 0f), new Vector3(.7f, 1f, .5f), blue, true);
            SimKit.Cyl("Wheel", bal, new Vector3(0f, .9f, -.36f), .32f, .2f, rubber, false, Quaternion.Euler(90f, 0f, 0f));
            Transform comp = SimKit.Group("Compressor", root, new Vector3(3.75f, 0f, .7f));
            SimKit.Cyl("Tank", comp, new Vector3(0f, .42f, 0f), .24f, 1f, red, true, Quaternion.Euler(90f, 0f, 0f));
            SimKit.Box("Pump", comp, new Vector3(0f, .78f, 0f), new Vector3(.3f, .26f, .4f), steel);
            SimKit.Cyl("WasteOil", root, new Vector3(3.75f, .45f, -1f), .28f, .88f, SimKit.Mat(new Color(.12f, .3f, .22f), .4f), true);
            SimKit.Cyl("Extinguisher", root, new Vector3(4.05f, 1f, -2.4f), .08f, .46f, red);
            // Wash corner: pressure washer, hose reel, drain.
            SimKit.Box("Drain", root, new Vector3(0f, .064f, -2.9f), new Vector3(3.6f, .01f, .22f), steel);
            Transform pw = SimKit.Group("PressureWasher", root, new Vector3(3.7f, 0f, -3.4f), -90f);
            SimKit.Box("Body", pw, new Vector3(0f, .42f, 0f), new Vector3(.6f, .6f, .42f), yellow, true);
            foreach (float x in new[] { -.3f, .3f }) SimKit.Cyl("Tyre", pw, new Vector3(x, .14f, .1f), .14f, .06f, rubber, false, Quaternion.Euler(0f, 0f, 90f));
            SimKit.Cyl("Reel", pw, new Vector3(0f, .9f, 0f), .2f, .16f, rubber, false, Quaternion.Euler(0f, 0f, 90f));
            _shelf = SimKit.Group("PartsShelf", root, new Vector3(-.4f, 0f, 5.2f));
            for (int i = 0; i < 3; i++) SimKit.Box("Board", _shelf, new Vector3(0f, 1.5f + i * .55f, 0f), new Vector3(2.4f, .04f, .4f), steel);
            foreach (float x in new[] { -1.15f, 1.15f }) SimKit.Box("Bracket", _shelf, new Vector3(x, 2.05f, .1f), new Vector3(.05f, 1.2f, .05f), steel);
            SimKit.Box("LightBar", root, new Vector3(0f, 4.2f, 1.2f), new Vector3(3.4f, .06f, .14f), SimKit.Mat(new Color(.95f, .97f, 1f), .3f, 0f, 1.6f));
            SimKit.NightLamp(root, new Vector3(0f, 3.8f, -.6f), 16f, 24f, new Color(.92f, .96f, 1f));
            _motor = SimAudio.Source(root.gameObject, true); _motor.clip = SimAudio.Noise("LiftMotor", .85f, 96f); _motor.volume = .35f;
            SimKit.Prompt("own_car_bay", root, new Vector3(-3.1f, .1f, -3.4f), 2f, "Aracımın bakımı", "Service my car");
            SimKit.Prompt("own_car_wash", root, new Vector3(3.1f, .1f, -3.9f), 1.8f, "Aracımı yıka", "Wash my car");
            SimKit.Prompt("own_car_tuning", root, new Vector3(-3.3f, .1f, 3.7f), 1.7f, "Modifiye ve dyno", "Tuning and dyno");
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) if (r.name != "Floor" && r.name != "Drive" && r.name != "Guide" && r.name != "Drain") _shell.Add(r);
            WorldPlacementValidator.AuditBuilt("OwnCarBay", root);
        }

        private void ShowShelf(int count)
        {
            _shelfCount = count;
            for (int i = _shelf.childCount - 1; i >= 0; i--) if (_shelf.GetChild(i).name == "PartBox") Destroy(_shelf.GetChild(i).gameObject);
            for (int i = 0; i < Mathf.Min(count, 21); i++)
                SimKit.Box("PartBox", _shelf, new Vector3(-1f + i % 7 * .33f, 1.64f + i / 7 * .55f, -.02f), new Vector3(.26f, .22f + i * 37 % 3 * .03f, .28f), SimKit.Mat(i * 7 % 3 == 0 ? new Color(.2f, .42f, .7f) : i * 7 % 3 == 1 ? new Color(.76f, .6f, .4f) : new Color(.8f, .24f, .18f), .2f));
        }
    }
}
