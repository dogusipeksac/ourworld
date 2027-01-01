using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Automotive;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Parking
{
    /// <summary>Watches the driven car near parking lots, runs challenges, scores where the car is left, and handles fees and tickets.</summary>
    public sealed class ParkingManager : MonoBehaviour
    {
        public static ParkingManager Instance { get; private set; }
        public ParkingWorld World { get; private set; }
        public ParkingLotDef Lot { get; private set; }
        public ParkingBay Target { get; private set; }
        public ParkingChallengeDef Challenge { get; private set; }
        public ParkingResult Last { get; private set; }
        public ParkingBay LastBay { get; private set; }
        public ParkingSensors Sensors { get; private set; }
        public ParkingAssist Assist { get; private set; }
        public SedanVehicleController Car { get; private set; }
        public float Seconds { get; private set; }
        public int Corrections { get; private set; }
        public bool Running { get; private set; }
        public bool Replaying { get; private set; }
        public bool Loaner => _loaner != null;
        public static bool En => LocalizationService.IsEnglish;
        public static ParkingSave Save => SaveManager.Instance != null ? SaveManager.Instance.Data.parking : null;
        public static float Now => PartsStore.Now;
        public static int Day => Mathf.FloorToInt(Now / 24f);

        private ParkingHitSensor _hits; private SedanVehicleController _loaner, _ownBefore;
        private int _dir, _wrongWay; private float _tick, _slow, _still, _wrongFor, _nextSample; private bool _usedAssist, _scored; private Vector3 _scoredAt, _stayAt;
        private readonly List<(Vector3 p, Quaternion r)> _trace = new List<(Vector3, Quaternion)>(), _lastTrace = new List<(Vector3, Quaternion)>();
        private SedanVehicleController _traceCar;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance == null && FindAnyObjectByType<PlayerModeController>() != null) new GameObject("OurWorld_Parking").AddComponent<ParkingManager>();
        }

        private void Awake() { Instance = this; World = gameObject.AddComponent<ParkingWorld>(); }

        private void Start()
        {
            World.Build(); gameObject.AddComponent<ParkingHud>();
            PlayerModeController m = PlayerModeController.Instance;
            m.OnExitedVehicle += Exited; m.OnInteracted += Interacted;
            foreach (Camera c in Camera.allCameras) if (c == Camera.main) ShowGuides(c);
        }

        private static void ShowGuides(Camera c) { c.cullingMask |= 1 << ParkingSensors.GuideLayer; }

        private void OnDestroy()
        {
            PlayerModeController m = PlayerModeController.Instance; if (m != null) { m.OnExitedVehicle -= Exited; m.OnInteracted -= Interacted; }
            if (Instance == this) Instance = null;
        }

        private void Interacted(InteractableTrigger t)
        {
            if (t == null || t.InteractableId == null || !t.InteractableId.StartsWith("parking_")) return;
            string lotId = t.InteractableId.Substring(8);
            if (lotId == "academy")
            {
                OpenAcademyInstructorConversation(t.transform);
                return;
            }
            ParkingPanel.Open(lotId);
        }

        private void OpenAcademyInstructorConversation(Transform fallbackSpeaker)
        {
            SimulationHostDialoguePanel.OpenConversation(new SimulationHostConversationSpec
            {
                HostNpc = World != null ? World.AcademyInstructor : null,
                FallbackSpeaker = fallbackSpeaker,
                NpcName = "Haluk Hoca",
                RoleTr = "Baş Direksiyon Eğitmeni  ·  Park Akademisi",
                RoleEn = "Chief Driving Examiner  ·  Parking Academy",
                BadgeTr = "Sınav · Sensör · Karne",
                BadgeEn = "Tests · Sensors · Record",
                AccentColor = new Color(0.24f, 0.76f, 0.96f, 1f),
                IsCurrentlyActive = Challenge != null,

                GreetingTr = "Hoş geldin Deniz! Eğitim pistimizde paralel, geri, açılı ve yokuş park sınavları yapıyoruz. Direksiyonunu denemeye hazır mısın?",
                GreetingEn = "Welcome, Deniz! Here on the training ground we run parallel, reverse, angled and hill parking exams. Ready to test your precision?",
                WantStartChoiceTr = "1. Hocam, park sınavına başlamak istiyorum",
                WantStartChoiceEn = "1. Instructor, I'd like to take a parking exam",
                PlayerWantStartLineTr = "Haluk Hoca merhaba, park sınavına girmek istiyorum. Kurallar nasıl?",
                PlayerWantStartLineEn = "Hello Instructor Haluk, I'd like to start a parking test. What are the rules?",
                BriefingTr = "Listeden istediğin sınavı seçtiğinde eğitim aracına geçersin. Dubalara, kaldırıma veya yandaki araçlara değmeden işaretli perona ortalı ve düz şekilde yanaş; tam durup el frenini çektiğinde sınav karnen puanlanır!",
                BriefingEn = "Pick any test from the exam sheet to hop into the training car. Pull cleanly and straight into the highlighted bay without touching cones, kerbs or neighbor cars — then come to a full stop and hold the handbrake to get scored!",
                ConfirmStartChoiceTr = "1. Anlaşıldı hocam, sınav listesini açalım! ▶",
                ConfirmStartChoiceEn = "1. Understood, open the exam sheet! ▶",
                PlayerConfirmLineTr = "Tamamdır hocam, sınava hazırım!",
                PlayerConfirmLineEn = "Got it, Instructor — I'm ready!",
                StartSendOffTr = "Aynalarını kontrol etmeyi unutma Deniz, başarılar!",
                StartSendOffEn = "Check your mirrors and take it steady — good luck Deniz!",
                TipReplyTr = "Az ileri-geri düzeltme (manevra sayısı) ve çizgilerin tam ortasında simetrik duruş 90+ altın puan getirir!",
                TipReplyEn = "Fewer gear corrections and stopping dead-center between the white lines will earn you a 90+ gold score!",
                OnStartConfirmed = () => ParkingPanel.Open("academy"),

                ActiveGreetingTr = $"Şu an '{Challenge?.Name}' sınavın devam ediyor Deniz. Sınavı iptal mi edelim, yoksa listeye mi bakacaksın?",
                ActiveGreetingEn = $"Your '{Challenge?.Name}' test is currently active, Deniz. Cancel the test or open the exam board?",
                EndActiveChoiceTr = "1. Aktif park sınavını bitir",
                EndActiveChoiceEn = "1. Cancel current parking test",
                SecondaryChoiceTr = "3. Sınav Panosunu Aç",
                SecondaryChoiceEn = "3. Open Exam Sheet",
                OnSecondaryAction = () => ParkingPanel.Open("academy"),
                OnEndActive = CancelChallenge
            });
        }

        /// <summary>Lot whose ground, plus a margin, contains the point.</summary>
        public static ParkingLotDef LotAt(Vector3 p, float margin)
        {
            ParkingLotDef best = null; float bestD = float.MaxValue;
            foreach (ParkingLotDef l in ParkingCatalog.Config.lots)
            {
                if (Mathf.Abs(p.y - l.y) > 2.6f) continue;
                Vector3 q = Quaternion.Euler(0f, -l.yaw, 0f) * (p - l.Origin); float cz = l.id == "mall" ? 22.2f : 0f, hz = l.street ? 5f : l.l * .5f;
                float dx = Mathf.Max(0f, Mathf.Abs(q.x) - l.w * .5f), dz = Mathf.Max(0f, Mathf.Abs(q.z - cz) - hz), d = dx * dx + dz * dz;
                if (d <= margin * margin && d < bestD) { bestD = d; best = l; }
            }
            return best;
        }

        private void Update()
        {
            PlayerModeController m = PlayerModeController.Instance; if (m == null || Save == null || Replaying) return;
            _tick -= Time.deltaTime;
            if (_tick <= 0f) { _tick = .4f; Around(m); Stay(m); }
            SedanVehicleController car = m.IsDriving ? m.CurrentVehicle : null;
            if (car != Car && !(Assist != null && Assist.Active)) Take(car);
            if (Car == null || Lot == null) return;
            Follow(Time.deltaTime);
        }

        private void Around(PlayerModeController m)
        {
            Vector3 at = m.IsDriving && m.CurrentVehicle != null ? m.CurrentVehicle.transform.position : m.FootController.transform.position;
            if (Challenge != null && (at - ParkingCatalog.Lot(Challenge.lot).Origin).magnitude > 140f) { EndChallenge(false); Say(T("Otoparktan uzaklaştın, sınav bitti", "You left the car park, the test is over")); }
            ParkingLotDef near = LotAt(at, World.Live != null ? 85f : 62f);
            if (Challenge != null) near = ParkingCatalog.Lot(Challenge.lot);
            if (near != World.Live && (near == null || LotAt(at, 20f) == near || World.Live == null || Challenge != null)) World.Populate(near, Challenge);
            ParkingLotDef lot = Entered(m, at);
            if (Challenge != null) lot = ParkingCatalog.Lot(Challenge.lot);
            if (lot != Lot) { Lot = lot; if (lot == null) Close(); else if (Car != null) Begin(); }
        }

        /// <summary>
        /// The car park the player is at. Somebody driving by on the road next to it is not parking: a car has to be on the ground of the car
        /// park itself, and at the kerbside spaces, which lie in the road, it has to have slowed down for them.
        /// </summary>
        private ParkingLotDef Entered(PlayerModeController m, Vector3 at)
        {
            if (!m.IsDriving || m.CurrentVehicle == null || (Assist != null && Assist.Active)) { _slow = 0f; return LotAt(at, 7f); }
            float kmh = m.CurrentVehicle.SpeedKmh; _slow = kmh < 9f ? _slow + .4f : 0f;
            ParkingLotDef lot = LotAt(at, Lot != null ? 2f : .5f);
            if (lot == null || !lot.street) return lot;
            return lot == Lot ? (kmh < 18f ? lot : null) : _slow > 1.4f ? lot : null;
        }

        private void Take(SedanVehicleController car)
        {
            if (Sensors != null) Sensors.enabled = false;
            if (_hits != null) _hits.OnBump -= Bumped;
            Car = car; Sensors = null; Assist = null; _hits = null; Target = null;
            if (car == null) { if (Challenge == null) Running = false; return; }
            Assist = ParkingAssist.On(car); Sensors = ParkingSensors.On(car); Sensors.enabled = Lot != null;
            Assist.OnEnded -= AssistEnded; Assist.OnEnded += AssistEnded;
            _hits = car.GetComponent<ParkingHitSensor>() ?? car.gameObject.AddComponent<ParkingHitSensor>(); _hits.OnBump += Bumped;
            if (Lot != null) Begin();
        }

        private void Bumped(BumpKind k, bool hard)
        {
            if (Lot == null || !Running) return;
            Say(k == BumpKind.Pedestrian ? T("Yayaya çarptın!", "You hit a pedestrian!") : k == BumpKind.Vehicle ? T("Araca dokundun", "You touched a car") : k == BumpKind.Curb ? T("Lastik kaldırıma değdi", "Tyre on the kerb") : T("Engele dokundun", "You touched something"));
            if (k == BumpKind.Pedestrian && Challenge == null) Fine(ParkingCatalog.Config.ticketWrongBay, "Otoparkta yayaya çarpma", "Hitting a pedestrian in a car park");
        }

        private void Begin()
        {
            Running = true; _scored = false; Seconds = 0f; Corrections = 0; _dir = 0; _wrongWay = 0; _usedAssist = false; _still = 0f; _hits?.Clear(); _trace.Clear(); _traceCar = Car;
            if (Sensors != null) Sensors.enabled = true;
        }

        private void Close()
        {
            Running = false; Target = null;
            if (Sensors != null) { Sensors.Outline(null, Color.white); Sensors.enabled = false; }
            if (Assist != null && Assist.Active) Assist.Stop(T("Otoparktan çıkıldı", "Left the car park"));
        }

        public ParkingBay Bay(ParkingChallengeDef c) => World.Bays.Find(b => b.Lot.id == c.lot && b.Row == c.row && b.Index == c.bay);

        /// <summary>Nearest free space, preferring the one the car already stands in or points at.</summary>
        public ParkingBay Find(bool allowOccupied = false)
        {
            ParkingBay best = null; float d = 14f;
            Vector3 at = Car.transform.TransformPoint(new Vector3(0f, 0f, Sensors.CentreZ + Car.ForwardSpeedMs * .4f));
            foreach (ParkingBay b in World.Bays)
            {
                if (b.Lot != Lot || (b.Occupied && !allowOccupied)) continue;
                float x = Vector3.Distance(at, b.Centre) + (Forbidden(b) ? 3f : 0f); if (x < d) { d = x; best = b; }
            }
            return best;
        }

        public static bool Rented(string lot) => OurWorldIapManager.HasSimParkingPilot || Save.passes.Exists(p => p.lot == lot && p.kind == "rent" && p.untilHour > Now);
        public static bool HasPass(string lot) => OurWorldIapManager.HasSimParkingPilot || Save.passes.Exists(p => p.lot == lot && p.untilHour > Now);
        public static bool Forbidden(ParkingBay b) => b.Disabled || (b.Reserved && !Rented(b.Lot.id));

        private void Follow(float dt)
        {
            bool assist = Assist != null && Assist.Active;
            Target = assist ? Assist.Bay : Challenge != null ? Bay(Challenge) : Find();
            Vector2 off = default; float ang = 0f; bool inBay = false;
            if (Target != null) { Local(Target, out off, out ang); inBay = Mathf.Abs(off.x) < Target.Width * .5f && Mathf.Abs(off.y) < Target.Length * .5f; }
            float over = Target == null ? 9f : ParkingEvaluator.Outside(off, ang, Sensors.Half.x, Sensors.Half.z, Target.Width * .5f, Target.Length * .5f);
            Sensors.Outline(Car.SpeedKmh < 22f ? Target : null, Target != null && Forbidden(Target) ? new Color(1f, .25f, .2f) : over <= .03f ? new Color(.2f, .95f, .4f) : inBay ? new Color(1f, .8f, .2f) : new Color(.2f, .75f, 1f));
            if (!Running)
            {
                if (_scored && (Car.transform.position - _scoredAt).sqrMagnitude > 9f) Begin();
                return;
            }
            float v = Car.ForwardSpeedMs;
            bool close = Challenge != null || (Target != null && Vector3.Distance(Car.transform.position, Target.Centre) < 9f && Car.SpeedKmh < 18f);
            if (close) Seconds += dt;
            else if (Seconds > 0f && Target == null) { Seconds = 0f; Corrections = 0; }
            int dir = v > .25f ? 1 : v < -.25f ? -1 : 0;
            if (dir != 0) { if (_dir != 0 && dir != _dir && close) Corrections++; _dir = dir; }
            if (Time.time >= _nextSample && (dir != 0 || _trace.Count == 0)) { _nextSample = Time.time + .1f; _trace.Add((Car.transform.position, Car.transform.rotation)); if (_trace.Count > 1200) _trace.RemoveAt(0); }
            Lanes(v, dt);
            if (Challenge != null && Seconds > Challenge.seconds * 3f + 30f) { EndChallenge(false); Say(T("Süre doldu, sınav bitti", "Out of time, the test is over")); return; }
            // Handbrake at a standstill means: this is where I leave it.
            bool hand = InputHub.Instance != null && InputHub.Instance.HandbrakeHeld && !assist;
            _still = Car.SpeedKmh < .6f && hand ? _still + dt : 0f;
            if (_still > .7f && inBay) Finish();
        }

        private void Lanes(float v, float dt)
        {
            bool wrong = false; Vector3 p = Quaternion.Euler(0f, -Lot.yaw, 0f) * (Car.transform.position - Lot.Origin);
            foreach (LotLane l in Lot.oneWay) if (Mathf.Abs(p.x - l.x) < l.w * .5f && Mathf.Abs(p.z - l.z) < l.l * .5f - .8f) { float along = Vector3.Dot(Car.transform.forward * v, Quaternion.Euler(0f, Lot.yaw + l.yaw, 0f) * Vector3.forward); if (along < -1.2f && v > 1.5f) wrong = true; }
            _wrongFor = wrong ? _wrongFor + dt : 0f;
            if (_wrongFor > 1.2f) { _wrongFor = -4f; _wrongWay++; Say(T("Tek yön: okların tersine gidiyorsun", "One way: you are driving against the arrows")); }
        }

        private void Local(ParkingBay b, out Vector2 off, out float angle)
        {
            Vector3 c = Quaternion.Inverse(Quaternion.Euler(0f, b.Yaw, 0f)) * (Car.transform.TransformPoint(new Vector3(0f, 0f, Sensors.CentreZ)) - b.Centre);
            off = new Vector2(c.x, c.z); angle = Mathf.DeltaAngle(b.Yaw, Car.transform.eulerAngles.y);
        }

        /// <summary>Scores the car where it stands. False when it is not in a space.</summary>
        public bool Finish()
        {
            if (!Running || Car == null || Lot == null) return false;
            ParkingBay b = Challenge != null ? Bay(Challenge) : Find(); if (b == null) return false;
            if (Car.SpeedKmh > 1.2f) { Say(T("Önce dur", "Stop first")); return false; }
            Local(b, out Vector2 off, out float ang);
            if (Mathf.Abs(off.x) > b.Width * .6f || Mathf.Abs(off.y) > b.Length * .6f) { Say(T("Araç işaretli yerde değil", "The car is not in the marked space")); return false; }
            var input = new ParkingInput
            {
                Offset = off, Angle = ang, HalfWidth = Sensors.Half.x, HalfLength = Sensors.Half.z, BayWidth = b.Width, BayLength = b.Length, Kind = b.Kind, Mode = Challenge != null ? Challenge.Mode : ParkMode.Any,
                GapLeft = Gap(Vector3.left, Sensors.Half.x), GapRight = Gap(Vector3.right, Sensors.Half.x), GapFront = Gap(Vector3.forward, Sensors.Half.z), GapRear = Gap(Vector3.back, Sensors.Half.z),
                CurbHits = _hits.Hits[0], ObjectHits = _hits.Hits[1], PillarHits = _hits.Hits[2], VehicleHits = _hits.Hits[3], PedestrianHits = _hits.Hits[4], HardHits = _hits.Hard,
                Corrections = Corrections, AllowedCorrections = Challenge != null ? Challenge.corrections : b.Kind == BayKind.Parallel ? 3 : 2, Seconds = Seconds, ParSeconds = Challenge != null ? Challenge.seconds : 75f, WrongWay = _wrongWay, ForbiddenBay = Challenge == null && Forbidden(b)
            };
            float s = Mathf.Sign(Mathf.Cos(ang * Mathf.Deg2Rad));
            // The kerb is on the bay's right side; tyres stand a little inside the body.
            input.CurbDistance = b.Width * .5f + .05f - (off.x + Mathf.Abs(Mathf.Sin(ang * Mathf.Deg2Rad)) * Sensors.Half.z + Sensors.Half.x - .06f) * (s == 0f ? 1f : 1f);
            Last = ParkingEvaluator.Evaluate(input); LastBay = b; Running = false; _scored = true; _scoredAt = Car.transform.position;
            _lastTrace.Clear(); _lastTrace.AddRange(_trace);
            GameFeelAudio.PlayCarDoorOpenAndClose();
            ParkingProgress.Record(Last, b, Challenge, _usedAssist, out string news);
            ParkingHud.Instance.ShowResult(Last, b, Challenge, news, _usedAssist);
            if (Challenge != null) EndChallenge(true);
            return true;
        }

        private float Gap(Vector3 dir, float half)
        {
            Transform t = Car.transform; float best = 9f; bool side = dir.x != 0f;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 from = t.TransformPoint(new Vector3(side ? 0f : i * Sensors.Half.x * .7f, .7f, Sensors.CentreZ + (side ? i * Sensors.Half.z * .7f : 0f)));
                foreach (RaycastHit h in Physics.RaycastAll(from, t.TransformDirection(dir), half + 1.5f, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(t) && ParkingHitSensor.Kind(h.collider) != BumpKind.Curb) best = Mathf.Min(best, Mathf.Max(0f, h.distance - half));
            }
            return best;
        }

        // --- Challenges -----------------------------------------------------------------------------------------------------

        public bool StartChallenge(ParkingChallengeDef c, out string why)
        {
            why = ""; ParkingLotDef lot = ParkingCatalog.Lot(c.lot); PlayerModeController m = PlayerModeController.Instance;
            int level = ParkingCatalog.Level(Save.xp);
            if (level < c.Level) { why = T($"Park seviyesi {c.Level} gerekiyor", $"Needs parking level {c.Level}"); return false; }
            if (c.hour >= 0f && DayNightCycle.Instance != null && !(DayNightCycle.Instance.CurrentHour >= 20f || DayNightCycle.Instance.CurrentHour < 5.5f)) { why = T("Bu sınav gece, 20:00 ile 05:30 arasında yapılır", "This one runs at night, 20:00 to 05:30"); return false; }
            Vector3 at = m.IsDriving ? m.CurrentVehicle.transform.position : m.FootController.transform.position;
            if (LotAt(at, 70f) != lot && (at - lot.Origin).magnitude > 75f) { PhonePanelController.Instance?.SetCustomWaypoint(lot.World(lot.promptX, lot.promptZ), lot.Name); why = T($"Önce {lot.Name} yanına git, haritada işaretlendi", $"Go to {lot.Name} first, it is marked on the map"); return false; }
            SedanVehicleController own = VehicleGarage.Car != null ? VehicleGarage.Car : m.PlayerSedan;
            if (string.IsNullOrEmpty(c.car) && (own == null || own.CachedDamageSystem != null && own.CachedDamageSystem.IsStalled)) { why = T("Aracın çalışmıyor", "Your car does not run"); return false; }
            CancelChallenge(); if (m.IsDriving) m.TryExitVehicle();
            if (_loaner != null) RemoveLoaner(_loaner); // "Try again": the last loan car must be gone before the next one stands there
            Challenge = c; World.Populate(lot, c); Lot = lot;
            SedanVehicleController car = own; Vector3 start = lot.World(c.startX, c.startZ) + Vector3.up * .3f; Quaternion rot = Quaternion.Euler(0f, lot.yaw + c.startYaw, 0f);
            if (!string.IsNullOrEmpty(c.car))
            {
                GameObject prefab = AmbientTrafficManager.Instance != null ? AmbientTrafficManager.Instance.DrivableCarPrefab : null;
                if (prefab == null) { why = T("Eğitim aracı şu an yok", "No loan car right now"); Challenge = null; return false; }
                GameObject go = Instantiate(prefab, start, rot); go.name = "ParkingLoaner"; go.SetActive(true); _loaner = car = go.GetComponent<SedanVehicleController>(); car.ApplyDealershipChassisFromId(c.car); car.SetFuel(.8f); _ownBefore = own;
            }
            car.TeleportAndReset(start, rot); car.HoldBrakeUntilRelease = true;
            m.TryEnterVehicle(car, true); Take(car); Lot = lot; Begin();
            Say(T($"{c.Name}: işaretli yere park et, el freniyle bitir", $"{c.Name}: park in the marked space, finish with the handbrake"));
            return true;
        }

        public void CancelChallenge() { if (Challenge != null) EndChallenge(false); }

        private void EndChallenge(bool scored)
        {
            Challenge = null; if (!scored) Running = false;
            if (Car != null && _loaner == null) Car.HoldBrakeUntilRelease = false;
            if (_loaner != null) StartCoroutine(ReturnLoaner(scored ? 1.2f : 0f));
        }

        private IEnumerator ReturnLoaner(float wait)
        {
            SedanVehicleController l = _loaner; yield return new WaitForSeconds(wait);
            while (Replaying || ParkingHud.Instance.ResultOpen) yield return null;
            if (l != null) RemoveLoaner(l);
        }

        private void RemoveLoaner(SedanVehicleController l)
        {
            if (_loaner == l) _loaner = null;
            PlayerModeController m = PlayerModeController.Instance; if (m.CurrentVehicle == l && m.IsDriving) m.TryExitVehicle();
            if (Car == l) Take(null);
            l.gameObject.SetActive(false); Destroy(l.gameObject);
        }

        // --- Assistant and valet --------------------------------------------------------------------------------------------

        public bool StartAssist(out string why)
        {
            why = "";
            if (Car == null || Lot == null) { why = T("Bir otoparkta araçta olmalısın", "Be in a car at a car park"); return false; }
            if (Assist.Active) { Assist.Stop(T("Asistan kapatıldı", "Assistant switched off")); return true; }
            if (Car.SpeedKmh > 8f) { why = T("Asistan için yavaşla", "Slow down for the assistant"); return false; }
            ParkingBay b = Challenge != null ? Bay(Challenge) : Find(); if (b == null) { why = T("Yakında boş yer yok", "No free space nearby"); return false; }
            if (Challenge == null && Forbidden(b)) { why = T("En yakın yer sana kapalı", "The nearest space is not for you"); return false; }
            if (!Running) Begin();
            _usedAssist = true; Assist.Begin(b, Challenge != null ? Challenge.Mode : ParkMode.Any); return true;
        }

        private bool _valet;
        /// <summary>The attendant drives the player's car from where it stands into a free space.</summary>
        public bool Valet(out string why)
        {
            why = ""; PlayerModeController m = PlayerModeController.Instance; SedanVehicleController car = VehicleGarage.Car; ParkingLotDef lot = car != null ? LotAt(car.transform.position, 7f) : null;
            if (lot == null) { why = T("Aracını otoparkın girişine getir", "Bring your car to the car park first"); return false; }
            int valetFee = OurWorldIapManager.HasSimParkingPilot ? 0 : ParkingCatalog.Config.valetFee;
            if (valetFee > 0 && !SaveManager.Instance.TrySpend(valetFee)) { why = T("Paran yetmiyor", "Not enough money"); return false; }
            if (m.IsDriving) m.TryExitVehicle();
            Take(car); Lot = lot; if (World.Live != lot) World.Populate(lot);
            Begin(); ParkingBay b = World.Bays.Where(x => x.Lot == lot && !x.Occupied && !Forbidden(x) && x.Slope <= 0f).OrderBy(x => (x.Centre - car.transform.position).sqrMagnitude).FirstOrDefault(x => (x.Centre - car.transform.position).magnitude < 16f);
            if (b == null) { if (valetFee > 0) SaveManager.Instance.AddMoney(valetFee); why = T("Yakında boş yer yok", "No free space nearby"); return false; }
            _valet = true; _usedAssist = true; Assist.Begin(b, ParkMode.Any); return true;
        }

        private void AssistEnded(bool ok)
        {
            if (!ok) { Say((_valet ? T("Vale parkı bitiremedi: ", "The attendant could not park: ") : T("Asistan durdu: ", "Assistant stopped: ")) + Assist.Reason); if (_valet) { SaveManager.Instance.AddMoney(ParkingCatalog.Config.valetFee); _valet = false; Take(null); } return; }
            if (_valet) { _valet = false; Running = false; StayFrom(Assist.Bay.Lot, ""); Say(T("Vale aracını park etti", "The attendant parked your car")); Take(null); return; }
            Say(T("Asistan parkı bitirdi", "The assistant finished parking")); Invoke(nameof(FinishAssist), .5f);
        }

        private void FinishAssist() => Finish();

        // --- Staying, fees and tickets --------------------------------------------------------------------------------------

        private void Exited(SedanVehicleController car)
        {
            if (Save == null || Challenge != null || car == null || car != VehicleGarage.Car) return;
            ParkingLotDef lot = LotAt(car.transform.position, 1f);
            if (lot == null) return;
            if (Car == null) Take(car);
            Lot = lot; if (Running && !_scored) Finish();
            StayFrom(lot, Violation(car, lot));
        }

        /// <summary>Which rule the parked car breaks, or an empty string.</summary>
        public string Violation(SedanVehicleController car, ParkingLotDef lot)
        {
            ParkingSensors s = ParkingSensors.On(car); Vector3 c = car.transform.TransformPoint(new Vector3(0f, 0f, s.CentreZ)), local = Quaternion.Euler(0f, -lot.yaw, 0f) * (c - lot.Origin);
            foreach (LotLane l in lot.keepClear) if (Mathf.Abs(local.x - l.x) < l.w * .5f + .8f && Mathf.Abs(local.z - l.z) < l.l * .5f + .8f) return "entrance";
            ParkingBay b = World.Bays.Where(x => x.Lot == lot).OrderBy(x => (x.Centre - c).sqrMagnitude).First();
            Vector3 q = Quaternion.Inverse(Quaternion.Euler(0f, b.Yaw, 0f)) * (c - b.Centre);
            float over = ParkingEvaluator.Outside(new Vector2(q.x, q.z), Mathf.DeltaAngle(b.Yaw, car.transform.eulerAngles.y), s.Half.x, s.Half.z, b.Width * .5f, b.Length * .5f);
            return over > .55f ? "outside" : b.Disabled ? "disabled" : Forbidden(b) ? "reserved" : "";
        }

        private void StayFrom(ParkingLotDef lot, string violation)
        {
            Save.stayLot = lot.id; Save.stayReason = violation; Save.stayFrom = Now; Save.stayTicketed = false; _stayAt = VehicleGarage.Car.transform.position;
            if (violation != "") Say(T("Dikkat: ", "Careful: ") + Reason(violation).Item(En) + T(". Ceza yazılabilir.", ". You may get a ticket."));
            else if (lot.feePerHour > 0f && !HasPass(lot.id)) Say(T($"Park ücreti saatte {lot.feePerHour:0} ₺, çıkışta ödenir", $"Parking is {lot.feePerHour:0} ₺ an hour, paid when you leave"));
        }

        public readonly struct Two { private readonly string _tr, _en; public Two(string tr, string en) { _tr = tr; _en = en; } public string Item(bool en) => en ? _en : _tr; public string Tr => _tr; public string EnText => _en; }
        public static Two Reason(string v) => v == "disabled" ? new Two("Engelli yerine park", "Parked in a disabled space") : v == "reserved" ? new Two("Ayrılmış yere park", "Parked in a reserved space") : v == "entrance" ? new Two("Girişi kapatma", "Blocking an entrance") : new Two("Çizgilerin dışına park", "Parked outside the lines");

        private void Stay(PlayerModeController m)
        {
            ParkingSave s = Save; if (s.stayFrom < 0f || string.IsNullOrEmpty(s.stayLot)) return;
            SedanVehicleController car = VehicleGarage.Car; ParkingLotDef lot = ParkingCatalog.Lot(s.stayLot);
            if (car == null || lot == null) { s.stayFrom = -1f; return; }
            if (_stayAt == Vector3.zero) _stayAt = car.transform.position;
            if (s.stayReason != "" && !s.stayTicketed && Now - s.stayFrom > .75f)
            {
                s.stayTicketed = true; ParkingConfig c = ParkingCatalog.Config; Two r = Reason(s.stayReason);
                Fine(s.stayReason == "entrance" ? c.ticketEntrance : s.stayReason == "outside" ? c.ticketOutside : c.ticketWrongBay, r.Tr, r.EnText);
            }
            if ((car.transform.position - _stayAt).sqrMagnitude < 25f) return;
            int due = Due(lot, Now - s.stayFrom, HasPass(lot.id)); s.stayFrom = -1f; s.stayLot = ""; _stayAt = Vector3.zero;
            if (due <= 0) return;
            if (SaveManager.Instance.TrySpend(due)) Say(T($"Park ücreti ödendi: {due} ₺", $"Parking paid: {due} ₺"));
            else Fine(ParkingCatalog.Config.ticketUnpaid + due, "Ödenmeyen park ücreti", "Unpaid parking fee");
        }

        /// <summary>First ten game minutes are free, then every started hour counts; a day never costs more than the day pass.</summary>
        public static int Due(ParkingLotDef lot, float hours, bool pass)
        {
            if (pass || lot.feePerHour <= 0f || hours < .17f) return 0;
            int days = Mathf.FloorToInt(hours / 24f); float cap = lot.passPerDay > 0f ? lot.passPerDay : lot.feePerHour * 24f;
            return Mathf.RoundToInt(days * cap + Mathf.Min(cap, Mathf.Ceil(hours - days * 24f) * lot.feePerHour));
        }

        public static int TicketNow(ParkingTicket t, int day) => Mathf.RoundToInt(t.amount * Mathf.Min(2f, 1f + Mathf.Max(0, day - t.day - 2) * .25f));

        private void Fine(int amount, string tr, string en)
        {
            if (OurWorldIapManager.HasSimParkingPilot) return;
            Save.tickets.Add(new ParkingTicket { day = Day, amount = amount, reasonTr = tr, reasonEn = en }); SaveManager.Instance.Save();
            Say(T($"Park cezası {amount} ₺: {tr}", $"Parking ticket {amount} ₺: {en}")); GameFeelAudio.PlayUiClick();
        }

        public bool BuyPass(ParkingLotDef lot, bool rent)
        {
            float price = rent ? lot.rentPerDay : lot.passPerDay; if (price <= 0f || !SaveManager.Instance.TrySpend(Mathf.RoundToInt(price))) return false;
            string kind = rent ? "rent" : "pass"; ParkingPass p = Save.passes.Find(x => x.lot == lot.id && x.kind == kind);
            if (p == null) { p = new ParkingPass { lot = lot.id, kind = kind }; Save.passes.Add(p); }
            p.untilHour = Mathf.Max(Now, p.untilHour) + 24f; SaveManager.Instance.Save(); return true;
        }

        // --- Replay ---------------------------------------------------------------------------------------------------------

        public bool CanReplay => !Replaying && _lastTrace.Count > 8 && _traceCar != null;

        public void Replay() { if (CanReplay) StartCoroutine(Play()); }

        /// <summary>Shows the recorded drive again on the real car, from above, and puts it back exactly.</summary>
        private IEnumerator Play()
        {
            Replaying = true; SedanVehicleController car = _traceCar; Rigidbody rb = car.GetComponent<Rigidbody>(); bool was = rb.isKinematic; Vector3 p0 = car.transform.position; Quaternion r0 = car.transform.rotation;
            PlayerModeController.Instance.SetModalLock(this, true); ThirdPersonCameraRig rig = FindAnyObjectByType<ThirdPersonCameraRig>(); if (rig != null) rig.ExternalCameraControl = true;
            rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.isKinematic = true;
            Transform cam = Camera.main.transform; Vector3 focus = LastBay != null ? LastBay.Centre : p0; float low = Lot != null && Lot.y < -1f ? 3.2f : 10f, t = 0f, end = (_lastTrace.Count - 1) * .1f, speed = Mathf.Max(1.5f, end / 14f);
            while (t < end && Replaying && car != null)
            {
                t += Time.deltaTime * speed; float f = Mathf.Min(t / .1f, _lastTrace.Count - 1.001f); int i = (int)f;
                Vector3 p = Vector3.Lerp(_lastTrace[i].p, _lastTrace[i + 1].p, f - i); Quaternion q = Quaternion.Slerp(_lastTrace[i].r, _lastTrace[i + 1].r, f - i);
                rb.position = p; rb.rotation = q; car.transform.SetPositionAndRotation(p, q);
                Vector3 look = Vector3.Lerp(focus, p, .5f), eye = look + Quaternion.Euler(0f, 25f + t * 1.5f, 0f) * new Vector3(0f, low, -low * .75f);
                cam.position = Vector3.Lerp(cam.position, eye, 1f - Mathf.Exp(-5f * Time.deltaTime)); cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(look - cam.position), 1f - Mathf.Exp(-6f * Time.deltaTime));
                yield return null;
            }
            if (car != null) { rb.isKinematic = was; car.TeleportAndReset(p0, r0); }
            if (rig != null) rig.ExternalCameraControl = false; PlayerModeController.Instance.SetModalLock(this, false); Replaying = false;
        }

        public void StopReplay() => Replaying = false;

        private static string T(string tr, string en) => En ? en : tr;
        public static void Say(string s) => PlayerModeController.Instance?.RaiseStatusMessage(s);
    }

    /// <summary>XP, bests, history, streaks and achievements.</summary>
    public static class ParkingProgress
    {
        public static void Record(ParkingResult r, ParkingBay b, ParkingChallengeDef c, bool assisted, out string news)
        {
            Record(SaveManager.Instance.Data, r, b.Lot.Name, b.Kind.ToString(), c, assisted, ParkingManager.Day, n => SaveManager.Instance.AddMoney(n), out news); SaveManager.Instance.Save();
        }

        public static void Record(SaveData d, ParkingResult r, string place, string kind, ParkingChallengeDef c, bool assisted, int day, Action<int> pay, out string news)
        {
            ParkingSave s = d.parking; var lines = new List<string>(); bool en = LocalizationService.IsEnglish; int before = ParkingCatalog.Level(s.xp);
            s.history.Insert(0, new ParkingRecord { day = day, score = r.Score, seconds = r.Seconds, collisions = r.Collisions, corrections = r.Corrections, place = place, kind = kind, assisted = assisted });
            if (s.history.Count > 25) s.history.RemoveAt(25);
            bool clean = r.Collisions == 0;
            if (r.Passed) { s.parked++; if (clean) { s.cleanStreak++; s.bestStreak = Mathf.Max(s.bestStreak, s.cleanStreak); } }
            if (!clean) s.cleanStreak = 0;
            // Smart Park Pilot Pro allows full XP & exam credit even with Park Assist + 50% higher rewards & 2x XP.
            bool pilotPro = d != null && d.ownsIapSimParkingPilot;
            if (!assisted || pilotPro)
            {
                if (r.Score >= 95) s.perfect++;
                int xp = r.Passed ? Mathf.RoundToInt((c != null ? c.xp : 8) * (r.Score / 100f) * (r.Score >= 95 ? 1.5f : 1f)) : r.Score >= 50 ? 3 : 0;
                if (pilotPro) xp *= 2;
                bool ok = c == null || (r.Passed && (!c.noCollision || clean) && r.Seconds <= c.seconds * 1.5f);
                if (c != null)
                {
                    ParkingBest best = s.best.Find(x => x.id == c.id); if (best == null) { best = new ParkingBest { id = c.id }; s.best.Add(best); }
                    if (c.id == "daily" && s.dailyDay != day) { s.dailyDay = day; s.dailyScore = 0; best.score = 0; }
                    best.tries++; bool first = best.score < 70;
                    if (ok && r.Score > best.score) { best.score = r.Score; best.seconds = r.Seconds; }
                    int reward = pilotPro ? Mathf.RoundToInt(c.reward * 1.50f) : c.reward;
                    if (ok && first) { pay(reward); lines.Add(en ? $"Passed: +{reward} ₺" : $"Geçtin: +{reward} ₺"); } else if (!first) xp /= 3;
                    if (!ok) { xp = 0; lines.Add(c.noCollision && !clean ? en ? "This one must be done without touching anything" : "Bu sınav temassız bitmeli" : en ? "Not passed: 70 points needed" : "Geçemedin: 70 puan gerekiyor"); }
                    if (c.id == "daily") s.dailyScore = Mathf.Max(s.dailyScore, ok ? r.Score : 0);
                }
                s.xp += xp; if (xp > 0) lines.Add($"+{xp} XP");
                int after = ParkingCatalog.Level(s.xp); if (after > before) lines.Add(en ? $"Parking level {after}" : $"Park seviyesi {after}");
            }
            else lines.Add(en ? "Parked with the assistant: no XP" : "Asistanla park: XP yok");
            foreach (ParkingAchievementDef a in ParkingCatalog.Config.achievements)
                if (!s.achievements.Contains(a.id) && Stat(s, a.stat) >= a.need) { s.achievements.Add(a.id); pay(a.reward); lines.Add($"{a.Name}: +{a.reward} ₺"); }
            news = string.Join("   ", lines);
        }

        public static int Stat(ParkingSave s, string stat) => stat == "parked" ? s.parked : stat == "perfect" ? s.perfect : stat == "streak" ? s.bestStreak
            : ParkingCatalog.Config.challenges.Count(c => c.tier == stat && s.best.Exists(b => b.id == c.id && b.score >= 70));
    }
}
