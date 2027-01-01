using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>
    /// The customer workshop beside the player's own bay at Selman Street and the car wash on the northern road. BusinessSim decides what happens; this class shows it:
    /// customers' cars drive in, park, wait beside their owner, go through a bay and leave.
    /// </summary>
    public sealed class BusinessSite : MonoBehaviour
    {
        public static BusinessSite Instance { get; private set; }
        public static readonly Vector3 Workshop = new Vector3(125f, 0f, 34f), Wash = new Vector3(328f, 0f, 312f);
        private const float Lane = 12f, Pitch = 4.1f;
        // Each site is laid out in its own space, +z towards its road. The workshop faces south, the wash north; customers
        // come from the west on both and never pass the farm gate.
        private static float Yaw(bool wash) => wash ? 0f : 180f;
        private static float RoadIn(bool wash) => wash ? 25.5f : 35.8f;
        private static float RoadOut(bool wash) => wash ? 25.5f : 32.2f;
        private static float West(bool wash) => wash ? -1f : 1f;
        private static Vector3 World(bool wash, float x, float z, float y = 0f) => Centre(wash) + (wash ? new Vector3(x, y, z) : new Vector3(-x, y, -z));
        private static Vector3 Local(bool wash, Vector3 p) { p -= Centre(wash); return wash ? p : new Vector3(-p.x, p.y, -p.z); }
        public static Vector3 Centre(bool wash) => wash ? Wash : Workshop;
        public static Vector3 Bay(bool wash, int i) => World(wash, (i - 1.5f) * Pitch, 0f);
        private static Vector3 Slot(bool wash, int i) => World(wash, (i % 4 - 1.5f) * 3.4f, i < 4 ? 19f : 23.6f);

        private sealed class Guest
        {
            public int Uid; public bool Wash, Leaving; public GameObject Car; public ProceduralHumanoid Person; public BoxCollider Hull;
            public readonly List<Vector3> Path = new List<Vector3>(); public Vector3 Goal; public float Speed; public int Bay = -1, Place = -1; public Transform[] Wheels; public Vector3[] Hubs;
        }

        private readonly List<Guest> _guests = new List<Guest>();
        private readonly Transform[] _roots = new Transform[2];
        private readonly SimulationHostNpc[] _deskHosts = new SimulationHostNpc[2];
        private readonly int[] _builtTier = { -2, -2 };
        private readonly ProceduralHumanoid[] _workers = new ProceduralHumanoid[8];
        private readonly System.Random _rnd = new System.Random();
        private readonly List<Transform> _brushes = new List<Transform>();
        private readonly ParticleSystem[] _sprays = new ParticleSystem[4];
        private float _tick;
        // Player's own job.
        private BusinessJob _mine; private bool _mineWash; private int _mineStep, _mineBay; private RepairStep[] _mineSteps; private float _mineQuality; private int _mineChecks; private bool _stepDone, _stepStarted;
        public BusinessJob Mine => _mine;
        public int VisibleCars => _guests.Count;

        private static bool En => LocalizationService.IsEnglish;
        private static SaveData D => VehicleGarage.Live;
        public static AutoBusiness Data(bool wash) => wash ? D.automotive.wash : D.automotive.workshop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance == null && FindAnyObjectByType<PlayerModeController>() != null) new GameObject("OurWorld_AutoBusinessSite").AddComponent<BusinessSite>();
        }

        private void Awake() => Instance = this;

        private void Start()
        {
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.OnInteracted += Interacted;
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveLoaded += Loaded;
            Rebuild();
        }

        private void OnDestroy()
        {
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.OnInteracted -= Interacted;
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveLoaded -= Loaded;
            if (Instance == this) Instance = null;
        }

        private void Loaded(SaveData d)
        {
            _mine = null;
            foreach (Guest g in _guests) Remove(g);
            _guests.Clear(); Rebuild();
        }

        private void Interacted(InteractableTrigger t)
        {
            if (t == null) return;
            if (t.InteractableId == "auto_business_repair") OpenBusinessHostConversation(wash: false, t.transform);
            else if (t.InteractableId == "auto_business_wash") OpenBusinessHostConversation(wash: true, t.transform);
        }

        private void OpenBusinessHostConversation(bool wash, Transform fallbackSpeaker)
        {
            AutoBusiness b = Data(wash);
            bool owned = b != null && b.owned;
            int cash = b != null ? b.cash : 0;

            string hostName = wash ? "Sinan Usta" : "Cemal Usta";
            SimulationHostDialoguePanel.OpenConversation(new SimulationHostConversationSpec
            {
                HostNpc = _deskHosts[wash ? 1 : 0],
                FallbackSpeaker = fallbackSpeaker,
                NpcName = hostName,
                RoleTr = wash ? "Yıkama Sorumlusu  ·  Oto Yıkama İşletmesi" : "Tamirhane Ustabaşı  ·  Oto Tamir İşletmesi",
                RoleEn = wash ? "Wash Supervisor  ·  Car Wash Business" : "Workshop Foreman  ·  Auto Repair Business",
                BadgeTr = owned ? $"Kasa: {cash} ₺" : "Devren İşletme",
                BadgeEn = owned ? $"Till: {cash} ₺" : "For Takeover",
                AccentColor = wash ? new Color(0.20f, 0.78f, 0.86f, 1f) : new Color(0.96f, 0.66f, 0.20f, 1f),
                IsCurrentlyActive = false,

                GreetingTr = owned
                    ? (wash
                        ? $"Hoş geldin patron! Yıkama peronlarında işler tıkırında (Kasada {cash} ₺ birikti). Müşteri araçlarına ve işletme defterine bakalım mı?"
                        : $"Hoş geldin patron! Tamirhanede işler yürüyor (Kasada {cash} ₺ var). Gelen müşteri araçlarına ve personel durumuna bakalım mı?")
                    : (wash
                        ? "Selam Deniz! Bu oto yıkama tesisini devrediyoruz. Kendi işletmeni açıp müşteri almaya ve personel çalıştırmaya ne dersin?"
                        : "Selam Deniz! Yan taraftaki bu müşteri tamirhanesi devren kiralık. Devralıp kendi oto servis işletmeni kurmak ister misin?"),
                GreetingEn = owned
                    ? (wash
                        ? $"Welcome back, boss! The wash bays are rolling ({cash} ₺ in the till). Want to check queued customers and the business book?"
                        : $"Welcome back, boss! The workshop is humming ({cash} ₺ in the till). Ready to review customer jobs and staff?")
                    : (wash
                        ? "Hey Deniz! This car wash site is up for takeover. Interested in opening your own wash business and running a crew?"
                        : "Hey Deniz! This customer repair workshop is available to take over. Want to run your own garage business?"),
                WantStartChoiceTr = owned
                    ? "1. Usta, işletme ve müşteri listesine bakalım"
                    : "1. İşletmeyi devralıp işe başlamak istiyorum",
                WantStartChoiceEn = owned
                    ? "1. Let's check the customers & business book"
                    : "1. I'd like to take over and start the business",
                PlayerWantStartLineTr = owned
                    ? $"Kolay gelsin {hostName}, gelen müşterilere ve kasa defterine bakalım."
                    : $"Merhaba {hostName}, bu işletmeyi devralıp çalıştırmak istiyorum. Nasıl işliyor?",
                PlayerWantStartLineEn = owned
                    ? $"Good work {hostName}, let's check incoming jobs and the till."
                    : $"Hi {hostName}, I want to run this business. How does it work?",
                BriefingTr = wash
                    ? "İşletmeyi açtıktan sonra fiyatlarını belirleyip gelen müşterilere teklif verirsin. İstersen aracı perona alıp köpük, fırça ve durulama adımlarını bizzat kendin yaparsın, istersen yıkamacı personel işe alıp kasada biriken geliri toplarsın!"
                    : "Tamirhaneyi devraldığında müşteriler arızalı araçlarıyla sıraya girer. Depoda yedek parça bulundurup fiyat teklifi ver; aracı perona alıp kendin de tamir edebilirsin, usta personel işe alıp otomatik gelir de toplayabilirsin!",
                BriefingEn = wash
                    ? "Once opened, set your wash prices and quote arriving drivers. You can wash and detail queued cars yourself step-by-step in the bay, or hire wash staff and collect profits from the till!"
                    : "Once you take over the workshop, drivers pull in with repair requests. Keep parts in stock, quote customers, and either wrench on cars yourself or hire mechanics to earn automatically!",
                ConfirmStartChoiceTr = "1. Anlaştık usta, işletme defterini açalım! ▶",
                ConfirmStartChoiceEn = "1. Got it, open the business ledger! ▶",
                StartSendOffTr = wash ? "Peronlar emrinde Deniz, bol kazançlar!" : "Tamirhane emrinde Deniz, hayırlı işler!",
                StartSendOffEn = "The bays are yours, Deniz — good business!",
                TipReplyTr = "Fiyat çarpanını makul tutup kaliteli işçilik çıkarırsan işletme itibarı yükselir ve kapıda müşteri kuyruğu eksik olmaz!",
                TipReplyEn = "Keep prices fair and quality high to boost your reputation and keep a steady stream of customers arriving!",
                OnStartConfirmed = () => BusinessPanel.Open(wash)
            });
        }

        private void Update()
        {
            if (D == null) return;
            _tick -= Time.deltaTime;
            if (_tick <= 0f)
            {
                _tick = .5f;
                // A car the player is working on is not finished by the clock: it has no staff worker.
                if (BusinessSim.Advance(D, PartsStore.Now, _rnd) > 0) VehicleGarage.RaiseChanged();
                Rebuild(); Sync();
            }
            for (int i = _guests.Count - 1; i >= 0; i--) if (Drive(_guests[i], Time.deltaTime)) { Remove(_guests[i]); _guests.RemoveAt(i); }
            foreach (Transform b in _brushes) if (b != null) b.Rotate(0f, 260f * Time.deltaTime, 0f, Space.Self);
            if (_mine != null) WorkOnMine();
        }

        // --- Guests ---------------------------------------------------------------------------------------------------

        private static bool PlayerNear(bool wash) => PlayerModeController.Instance != null && (PlayerModeController.Instance.FootController.transform.position - Centre(wash)).sqrMagnitude < 130f * 130f || Camera.main != null && (Camera.main.transform.position - Centre(wash)).sqrMagnitude < 130f * 130f;

        private void Sync()
        {
            for (int site = 0; site < 2; site++)
            {
                bool wash = site == 1;
                if (!PlayerNear(wash))
                {
                    for (int i = _guests.Count - 1; i >= 0; i--) if (_guests[i].Wash == wash) { Remove(_guests[i]); _guests.RemoveAt(i); }
                    for (int i = 0; i < 4; i++) if (_workers[site * 4 + i] != null) _workers[site * 4 + i].gameObject.SetActive(false);
                    continue;
                }
                AutoBusiness b = Data(wash);
                foreach (BusinessJob j in b.jobs)
                {
                    Guest g = _guests.Find(x => x.Uid == j.uid && x.Wash == wash);
                    if (g == null) { if (_guests.Count >= 12) continue; g = Arrive(j, wash); if (g == null) continue; }
                    if (j.stage == BusinessSim.InBay) { if (g.Bay < 0) { int free = Free(g, wash, 4, true); if (free < 0) continue; g.Place = -1; g.Bay = free; Go(g, Bay(wash, g.Bay), false); } }
                    else if (g.Place < 0) { int free = Free(g, wash, 8, false); if (free < 0) continue; g.Place = free; Go(g, Slot(wash, g.Place), true); }
                }
                foreach (Guest g in _guests) if (g.Wash == wash && !g.Leaving && !b.jobs.Exists(j => j.uid == g.Uid)) Leave(g);
                for (int i = 0; i < 4; i++) ShowWorker(wash, i, b);
            }
        }

        /// <summary>First free bay or waiting place; a car that is still pulling out keeps its bay.</summary>
        private int Free(Guest g, bool wash, int count, bool bay)
        {
            for (int i = 0; i < count; i++) if (!_guests.Exists(x => x.Wash == wash && x != g && (bay ? x.Bay == i : x.Place == i))) return i;
            return -1;
        }

        private static readonly Color[] Paints = { new Color(.75f, .76f, .78f), new Color(.12f, .13f, .15f), new Color(.86f, .86f, .84f), new Color(.45f, .1f, .1f), new Color(.12f, .22f, .42f), new Color(.33f, .35f, .37f), new Color(.2f, .32f, .25f), new Color(.62f, .55f, .42f) };

        private Guest Arrive(BusinessJob j, bool wash)
        {
            GameObject car = ServiceTools.CreateCustomerCar(transform);
            if (car == null) return null;
            car.name = "BusinessGuest_" + j.uid;
            Color paint = Paints[j.uid % Paints.Length];
            foreach (Renderer r in car.GetComponentsInChildren<Renderer>()) { Material[] m = r.sharedMaterials; bool hit = false; for (int i = 0; i < m.Length; i++) if (VehicleLookApplier.IsPaint(r, m[i])) { m[i] = new Material(m[i]); m[i].SetColor("_BaseColor", paint); hit = true; } if (hit) r.sharedMaterials = m; }
            var g = new Guest { Uid = j.uid, Wash = wash, Car = car, Hull = car.AddComponent<BoxCollider>() };
            g.Hull.center = new Vector3(0f, .75f, 0f); g.Hull.size = new Vector3(1.75f, 1.2f, 4.1f); g.Hull.enabled = false;
            Rigidbody rb = car.AddComponent<Rigidbody>(); rb.isKinematic = true;
            g.Wheels = car.GetComponentsInChildren<Transform>().Where(t => t.name.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<Renderer>() != null && t.name.IndexOf("steer", StringComparison.OrdinalIgnoreCase) < 0).ToArray();
            g.Hubs = g.Wheels.Select(w => car.transform.InverseTransformPoint(w.GetComponent<Renderer>().bounds.center)).ToArray();
            car.transform.SetPositionAndRotation(World(wash, 45f * West(wash), RoadIn(wash), .04f), Quaternion.Euler(0f, 90f, 0f));
            _guests.Add(g);
            return g;
        }

        private void Go(Guest g, Vector3 goal, bool queue)
        {
            Vector3 at = g.Car.transform.position; g.Path.Clear();
            Vector3 a = Local(g.Wash, at), t = Local(g.Wash, goal);
            if (a.z > RoadIn(g.Wash) - 2.5f) g.Path.Add(World(g.Wash, t.x + 5f * West(g.Wash), RoadIn(g.Wash)));
            if (queue) g.Path.Add(World(g.Wash, t.x, t.z + 1.8f));
            else { g.Path.Add(World(g.Wash, t.x + (a.x < t.x ? -2f : 2f), Lane + 1f)); g.Path.Add(World(g.Wash, t.x, Lane - 3f)); }
            g.Path.Add(goal); g.Goal = goal;
            Person(g, false);
        }

        private void Leave(Guest g)
        {
            g.Leaving = true; g.Path.Clear(); Person(g, false);
            float x = Local(g.Wash, g.Car.transform.position).x, road = RoadOut(g.Wash);
            if (g.Bay >= 0) g.Path.Add(World(g.Wash, x, Lane, -1f));   // y = -1 marks reversing
            g.Path.Add(World(g.Wash, x + 5f, Lane + 8f)); g.Path.Add(World(g.Wash, x + 12f, road)); g.Path.Add(World(g.Wash, 55f, road));
        }

        private bool Drive(Guest g, float dt)
        {
            Transform t = g.Car.transform;
            if (g.Path.Count == 0)
            {
                g.Speed = 0f; g.Hull.enabled = true;
                if (g.Place >= 0 && g.Person == null) Person(g, true);
                if (g.Leaving) return true;
                if (g.Bay >= 0) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, 180f + Yaw(g.Wash), 0f), 1f - Mathf.Exp(-4f * dt));
                return false;
            }
            Vector3 goal = g.Path[0]; bool reverse = goal.y < 0f; goal.y = t.position.y;
            Vector3 d = goal - t.position; float dist = d.magnitude;
            // Never drive into the car ahead or the player.
            Vector3 dir = d / Mathf.Max(.01f, dist);
            bool blocked = _guests.Exists(o => o != g && o.Path.Count > 0 == true && o.Uid < g.Uid && Vector3.Dot(o.Car.transform.position - t.position, dir) > 0f && (o.Car.transform.position - t.position).sqrMagnitude < 30f);
            Transform player = PlayerModeController.Instance.FootController.transform;
            Vector3 p = player.position - t.position; if (PlayerModeController.Instance.CurrentMode == ControlMode.OnFoot && Vector3.Dot(p, dir) > 0f && p.sqrMagnitude < 14f) blocked = true;
            bool onRoad = Local(g.Wash, t.position).z > RoadOut(g.Wash) - 3.5f;
            float target = blocked ? 0f : Mathf.Min(onRoad ? 9f : 4.5f, .8f + dist * 1.2f + (g.Path.Count > 1 ? 2f : 0f));
            g.Speed = Mathf.MoveTowards(g.Speed, target, 6f * dt); g.Hull.enabled = !onRoad;
            float step = Mathf.Min(dist, g.Speed * dt);
            t.position += dir * step;
            if (dist > .3f && g.Speed > .1f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(reverse ? -dir : dir), 1f - Mathf.Exp(-3.2f * dt));
            for (int i = 0; i < g.Wheels.Length; i++) if (g.Wheels[i] != null) g.Wheels[i].RotateAround(t.TransformPoint(g.Hubs[i]), t.right, step / .34f * Mathf.Rad2Deg * (reverse ? -1f : 1f));
            if (dist < .35f || step >= dist) g.Path.RemoveAt(0);
            return false;
        }

        private void Person(Guest g, bool show)
        {
            if (!show) { if (g.Person != null) Destroy(g.Person.gameObject); g.Person = null; return; }
            if (_guests.Count(x => x.Person != null) >= 6) return;
            g.Person = Human("BusinessCustomer_" + g.Uid, g.Uid, new Color(.3f, .4f, .55f));
            if (g.Person == null) return;
            g.Person.transform.SetPositionAndRotation(g.Car.transform.position + new Vector3(1.5f, 0f, -.6f), Quaternion.Euler(0f, 180f, 0f));
        }

        private ProceduralHumanoid Human(string name, int seed, Color shirt) => SimKit.Person(name, transform, seed, shirt);

        private void ShowWorker(bool wash, int i, AutoBusiness b)
        {
            int k = (wash ? 4 : 0) + i;
            Guest g = _guests.Find(x => x.Wash == wash && x.Bay == i && !x.Leaving && x.Path.Count == 0);
            BusinessJob j = g == null ? null : b.jobs.Find(x => x.uid == g.Uid);
            bool on = j != null && j.worker != "player";
            if (wash) SimSpray.Rate(_sprays[i], g != null && j != null ? 70f : 0f);
            if (_workers[k] == null) { if (!on) return; _workers[k] = Human("BusinessWorker_" + k, k + 1, wash ? new Color(.15f, .55f, .75f) : new Color(.75f, .35f, .12f)); if (_workers[k] == null) return; }
            ProceduralHumanoid w = _workers[k];
            w.gameObject.SetActive(on);
            if (!on) return;
            Vector3 side = Bay(wash, i) + new Vector3(1.45f, 0f, Mathf.Sin(Time.time * .13f + i) > 0f ? 1.2f : -1.1f);
            w.transform.SetPositionAndRotation(side, Quaternion.Euler(0f, -90f, 0f));
            Vector3 hand = side + new Vector3(-.5f, 1.05f + Mathf.Sin(Time.time * 3f) * .12f, .12f);
            // Palms work on the car body itself; the panel is found with one ray per hand.
            Vector3 rest = hand + new Vector3(0f, -.08f, -.26f);
            bool onRight = Panel(side, ref hand, out Vector3 nr), onLeft = Panel(side, ref rest, out Vector3 nl);
            w.SetDualHandAction(true, rest, hand, onLeft ? 1f : 0f, onRight ? 1f : 0f, 14f, 6f, 0f);
            if (onRight) w.Grip?.Hold(false, HandHold.Face(null, hand, nr));
            if (onLeft) w.Grip?.Hold(true, HandHold.Face(null, rest, nl));
        }

        private static bool Panel(Vector3 stand, ref Vector3 hand, out Vector3 normal)
        {
            normal = Vector3.right;
            Vector3 from = new Vector3(stand.x - .15f, hand.y, hand.z);
            if (!Physics.Raycast(from, Vector3.left, out RaycastHit hit, .75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            hand = hit.point;
            normal = hit.normal;
            return true;
        }

        private void Remove(Guest g) { if (g.Person != null) Destroy(g.Person.gameObject); if (g.Car != null) Destroy(g.Car); }

        // --- The player serves a customer ------------------------------------------------------------------------------

        public static RepairStep[] StepsFor(BusinessJob j, bool wash)
        {
            RepairStep S(string at, string tool, string tr, string en, bool low = false) => new RepairStep { at = at, tool = tool, textTr = tr, textEn = en, low = low, seconds = 1.8f };
            if (!wash) return AutomotiveCatalog.Get<RepairDef>(j.service).steps.Where(s => s.at != "lift").ToArray();
            var steps = new List<RepairStep> { S("doorL", "Foam", "Köpük uygula", "Apply foam"), S("doorR", "Foam", "Diğer tarafı köpükle", "Foam the other side"), S("wheelFL", "Pad", "Jantları fırçala", "Scrub the wheels", true), S("doorL", "Water", "Sol tarafı durula", "Rinse the left side"), S("doorR", "Water", "Sağ tarafı durula", "Rinse the right side") };
            if (j.service == "detail") { steps.Add(S("dash", "Pad", "İç mekanı temizle", "Clean the interior")); steps.Add(S("hood", "Pad", "Cila uygula", "Apply wax")); }
            else steps.Add(S("hood", "Pad", "Kurula", "Dry it off"));
            return steps.ToArray();
        }

        /// <summary>Takes a queued car into a bay and starts the work steps.</summary>
        public bool Serve(BusinessJob j, bool wash, out string why)
        {
            why = "";
            if (_mine != null) { why = En ? "Finish the car you started first." : "Önce başladığın aracı bitir."; return false; }
            PlayerModeController m = PlayerModeController.Instance;
            if (m.CurrentMode != ControlMode.OnFoot || (m.FootController.transform.position - Centre(wash)).sqrMagnitude > 24f * 24f) { why = En ? "Come to the site on foot." : "İşletmeye yaya olarak gel."; return false; }
            if (!BusinessSim.Start(Data(wash), wash, j, "player", out string missing))
            {
                why = missing != null ? (En ? "Out of stock: " : "Stokta yok: ") + AutomotiveCatalog.Get<PartDef>(missing).Name : En ? "Every bay is busy." : "Bütün peronlar dolu.";
                return false;
            }
            _mine = j; _mineWash = wash; _mineSteps = StepsFor(j, wash); _mineStep = 0; _mineQuality = 0f; _mineChecks = 0; _stepDone = _stepStarted = false;
            Sync();
            return true;
        }

        public void ResumeMine() => _stepStarted = false;

        private void WorkOnMine()
        {
            Guest g = _guests.Find(x => x.Uid == _mine.uid && x.Wash == _mineWash);
            if (g == null || g.Path.Count > 0) return;
            AutoServiceLiveActionRunner run = AutoServiceLiveActionRunner.EnsureInstance();
            if (run.IsRunning) return;
            if (_stepDone)
            {
                _stepDone = false; _stepStarted = false; _mineStep++;
                if (_mineStep >= _mineSteps.Length)
                {
                    BusinessJob j = _mine; _mine = null; run.ExtraBay = null;
                    ServiceTools.GetMechanicLevel(out int level, out _, out _);
                    int paid = BusinessSim.Finish(Data(_mineWash), _mineWash, j, (_mineChecks > 0 ? _mineQuality / _mineChecks : .95f) * Mathf.Lerp(.92f, 1.04f, level / 8f), PartsStore.Now);
                    D.mechanicXp += 25;
                    if (_mineWash) { D.totalCarsHandWashed++; D.totalCarWashes++; } else { D.totalServiceCarsCompleted++; D.totalCarsRepaired++; }
                    D.mechanicTotalRevenue += paid; CareerSystem.AddXp(CareerSystem.Garage, paid);
                    GameFeelAudio.PlayCoinChime(); SaveManager.Instance.Save(); VehicleGarage.RaiseChanged();
                    PlayerModeController.Instance.RaiseStatusMessage(En ? $"{j.customer} paid {paid} ₺ into the till" : $"{j.customer} kasaya {paid} ₺ ödedi");
                    return;
                }
            }
            if (_stepStarted) return; // stopped halfway: the business panel offers to continue
            RepairStep s = _mineSteps[_mineStep]; int index = _mineStep;
            Vector3 bay = Bay(_mineWash, g.Bay);
            OwnCarBay.WorkPoint(s.at, out Vector3 part, out Vector3 stand);
            Quaternion turn = Quaternion.Euler(0f, 180f + Yaw(_mineWash), 0f);
            Enum.TryParse(s.tool, out ServiceTool tool);
            run.ExtraBay = bay; _stepStarted = true;
            run.RunAction(bay + turn * stand, bay + turn * part, $"{BusinessSim.ServiceName(_mine, _mineWash)}  {_mineStep + 1}/{_mineSteps.Length} · {s.Text}", new Color(.2f, .8f, .72f), s.low, s.seconds, () =>
            {
                if (_mine == null || index != _mineStep) return;
                if (s.torque) { _mineChecks++; _mineQuality += run.Torque >= .37f && run.Torque <= .63f ? 1f : .7f; }
                _stepDone = true;
            }, tool, s.torque);
        }

        // --- Buildings --------------------------------------------------------------------------------------------------

        private void Rebuild()
        {
            for (int w = 0; w < 2; w++)
            {
                AutoBusiness b = Data(w == 1); int tier = b.owned ? b.tier : -1;
                if (_builtTier[w] == tier) continue;
                _builtTier[w] = tier;
                if (_roots[w] != null) { _roots[w].gameObject.SetActive(false); Destroy(_roots[w].gameObject); }
                if (w == 1) _brushes.Clear();
                Build(w == 1, b, tier);
            }
        }

        private void Build(bool wash, AutoBusiness b, int tier)
        {
            Transform root = _roots[wash ? 1 : 0] = SimKit.Group(wash ? "OwnedCarWash" : "OwnedWorkshop", transform, Centre(wash), Yaw(wash));
            if (!wash) SimKit.ClearPlants(new Bounds(Workshop + new Vector3(0f, 0f, -10f), new Vector3(20f, 10f, 42f)));
            Material asphalt = SimKit.Mat(new Color(.18f, .185f, .2f), .15f), white = SimKit.Mat(new Color(.92f, .92f, .92f), .2f);
            float width = 4 * Pitch + .8f;
            float apron = wash ? 25.1f : 30.4f;
            SimKit.Box("Forecourt", root, new Vector3(0f, .015f, (4.1f + apron) * .5f), new Vector3(width, .03f, apron - 4.1f), asphalt);
            WorldKit.Solid("BackWall", root, new Vector3(0f, 2f, -4.4f), new Vector3(width, 4f, .3f));
            foreach (float x in new[] { -width * .5f, width * .5f }) WorldKit.Solid("SideWall", root, new Vector3(x, 2f, -.4f), new Vector3(.3f, 4f, 8f));
            string name = tier < 0 ? (wash ? T("SATILIK OTO YIKAMA", "CAR WASH FOR SALE") : T("DEVREN OTO TAMİRHANE", "WORKSHOP TO TAKE OVER")) : BusinessSim.Tier(b, wash).Name.ToUpper(En ? System.Globalization.CultureInfo.InvariantCulture : new System.Globalization.CultureInfo("tr-TR"));
            SimKit.Sign(name, root, new Vector3(0f, 4.36f, 4.66f), 180f, .085f, Color.white);
            int bays = tier < 0 ? 0 : BusinessSim.Tier(b, wash).bays;
            WorldKit.Place((wash ? "Service_Wash" : "Service_Repair") + Mathf.Clamp(bays, 0, 4), root, Vector3.zero);
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * Pitch;
                if (i > 0) WorldKit.Solid("Pillar", root, new Vector3(x - Pitch * .5f, 2f, 3.8f), new Vector3(.3f, 4f, .3f));
                if (i >= bays) { WorldKit.Solid("Shutter", root, new Vector3(x, 1.75f, 3.8f), new Vector3(Pitch - .3f, 3.5f, .12f)); continue; }
                if (wash)
                {
                    WorldKit.Place("Service_HoseReel", root, new Vector3(x - 1.2f, 2f, -4.09f));
                    WorldKit.Place("Service_Drum", root, new Vector3(x + 1.1f, .06f, -3.9f), Quaternion.identity, new Vector3(.75f, .72f, .75f), WorldKit.Accent(i + 1)); WorldKit.Solid("Chemical", root, new Vector3(x + 1.1f, .35f, -3.9f), new Vector3(.42f, .64f, .42f));
                    _sprays[i] = SimSpray.Create("BaySpray", root, new Color(.9f, .95f, 1f, .4f), 3.4f, .08f, 28f, .7f, .7f);
                    _sprays[i].transform.localPosition = new Vector3(x + 1.7f, 2.4f, .4f); _sprays[i].transform.localRotation = Quaternion.Euler(30f, -90f, 0f);
                    if (tier >= 2 && i == 2)
                        foreach (float s in new[] { -1.35f, 1.35f })
                        {
                            Transform brush = SimKit.Group("Brush", root, new Vector3(x + s, 1.25f, 1.6f)); _brushes.Add(brush);
                            WorldKit.Place("Service_Brush", brush, Vector3.zero);
                        }
                }
                else
                {
                    WorldKit.Place("Service_ToolChest", root, new Vector3(x + 1.1f, .06f, -3.97f), 0f, WorldKit.Accent(i * 3)); WorldKit.Solid("Tools", root, new Vector3(x + 1.1f, .52f, -3.97f), new Vector3(.88f, .94f, .46f));
                    WorldKit.Place("Service_Bench", root, new Vector3(x - .7f, .06f, -3.8f)); WorldKit.Solid("Bench", root, new Vector3(x - .7f, .5f, -3.85f), new Vector3(1.9f, .96f, .7f));
                    if (tier >= 1) WorldKit.Place("Service_Diag", root, new Vector3(x - .2f, 1.03f, -3.9f), 8f);
                    if (tier >= 2) { WorldKit.Place("Service_TyreStack", root, new Vector3(x - 1.5f, .06f, -3f)); WorldKit.Solid("Tyres", root, new Vector3(x - 1.5f, .4f, -3f), new Vector3(.62f, .7f, .62f)); }
                }
            }
            // Desk and waiting corner outside the shutters.
            float side = wash ? -width * .5f + 1f : width * .5f - 1f;
            Transform desk = SimKit.Group("Desk", root, new Vector3(side, 0f, 6.6f));
            WorldKit.Place("Service_Counter", desk, Vector3.zero, 0f, WorldKit.Accent(wash ? 5 : 3)); WorldKit.Solid("Counter", desk, new Vector3(0f, .53f, 0f), new Vector3(1.5f, 1.06f, .6f));
            for (int i = 0; i < 6; i++) SimKit.Box("SlotLine", root, new Vector3((i - 2.5f) * 3.4f + (i < 3 ? 0f : 0f), .035f, 19f), new Vector3(.1f, .01f, 4.4f), white);
            SimKit.NightLamp(root, new Vector3(0f, 3.7f, 3f), 18f, 22f); SimKit.NightLamp(root, new Vector3(0f, 4.4f, 9f), 20f, 16f);
            InteractableTrigger bizTrig = SimKit.Prompt(wash ? "auto_business_wash" : "auto_business_repair", root, new Vector3(side, .1f, 7.6f), 2.4f,
                wash ? "💬 Sinan Usta ile konuş · Oto Yıkama İşletmesi" : "💬 Cemal Usta ile konuş · Tamirhane İşletmesi",
                wash ? "💬 Talk to Sinan · Car Wash Business" : "💬 Talk to Cemal · Workshop Business");
            bizTrig.Configure(InteractableKind.TownCitizen, wash ? "auto_business_wash" : "auto_business_repair", "ui.btn.talk", 2.4f);
            _deskHosts[wash ? 1 : 0] = SimulationHostNpc.Spawn(
                root,
                wash ? "BusinessWashHost_Sinan" : "BusinessRepairHost_Cemal",
                new Vector3(side, 0f, 5.75f),
                0f,
                wash ? "Sinan Usta" : "Cemal Usta",
                CharacterArchetype.Shopkeeper,
                wash ? new Color(0.14f, 0.56f, 0.74f) : new Color(0.76f, 0.38f, 0.14f),
                new Color(0.13f, 0.16f, 0.22f),
                paletteSeed: wash ? 8 : 9,
                ambientGreetingTr: wash
                    ? "Hoş geldin Deniz! Oto yıkama işletmesine bakmak için masaya gel!"
                    : "Hoş geldin Deniz! Tamirhane işleri için tezgâha buyur!",
                ambientGreetingEn: wash
                    ? "Welcome Deniz! Step up to the counter for the car wash business!"
                    : "Welcome Deniz! Step over to the desk for workshop business!");
            WorldPlacementValidator.AuditBuilt(wash ? "OwnedCarWash" : "OwnedWorkshop", root);
            PlayerModeController.Instance?.RefreshInteractablesCache();
        }

        private static string T(string tr, string en) => En ? en : tr;
    }
}
