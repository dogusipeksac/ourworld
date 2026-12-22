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
    /// The player's workshop and car wash on the northern road. BusinessSim decides what happens; this class shows it:
    /// customers' cars drive in, park, wait beside their owner, go through a bay and leave.
    /// </summary>
    public sealed class BusinessSite : MonoBehaviour
    {
        public static BusinessSite Instance { get; private set; }
        public static readonly Vector3 Workshop = new Vector3(309f, 0f, 312f), Wash = new Vector3(328f, 0f, 312f);
        private const float Lane = 324f, Road = 337.5f, Pitch = 4.1f;
        public static Vector3 Centre(bool wash) => wash ? Wash : Workshop;
        public static Vector3 Bay(bool wash, int i) => Centre(wash) + new Vector3((i - 1.5f) * Pitch, 0f, 0f);
        private static Vector3 Slot(bool wash, int i) => Centre(wash) + new Vector3((i % 4 - 1.5f) * 3.4f, 0f, i < 4 ? 19f : 23.6f);

        private sealed class Guest
        {
            public int Uid; public bool Wash, Leaving; public GameObject Car; public ProceduralHumanoid Person; public BoxCollider Hull;
            public readonly List<Vector3> Path = new List<Vector3>(); public Vector3 Goal; public float Speed; public int Bay = -1, Place = -1; public Transform[] Wheels; public Vector3[] Hubs;
        }

        private readonly List<Guest> _guests = new List<Guest>();
        private readonly Transform[] _roots = new Transform[2];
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
            if (t.InteractableId == "auto_business_repair") BusinessPanel.Open(false);
            else if (t.InteractableId == "auto_business_wash") BusinessPanel.Open(true);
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

        private bool PlayerNear => PlayerModeController.Instance != null && (PlayerModeController.Instance.FootController.transform.position - Workshop).sqrMagnitude < 150f * 150f || Camera.main != null && (Camera.main.transform.position - Workshop).sqrMagnitude < 150f * 150f;

        private void Sync()
        {
            if (!PlayerNear)
            {
                foreach (Guest g in _guests) Remove(g);
                _guests.Clear();
                foreach (ProceduralHumanoid w in _workers) if (w != null) w.gameObject.SetActive(false);
                return;
            }
            foreach (bool wash in new[] { false, true })
            {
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
            GameObject car = KuzeyyakaAutoServiceComplex.CreateCustomerCar(transform);
            if (car == null) return null;
            car.name = "BusinessGuest_" + j.uid;
            Color paint = Paints[j.uid % Paints.Length];
            foreach (Renderer r in car.GetComponentsInChildren<Renderer>()) { Material[] m = r.sharedMaterials; bool hit = false; for (int i = 0; i < m.Length; i++) if (VehicleLookApplier.IsPaint(r, m[i])) { m[i] = new Material(m[i]); m[i].SetColor("_BaseColor", paint); hit = true; } if (hit) r.sharedMaterials = m; }
            var g = new Guest { Uid = j.uid, Wash = wash, Car = car, Hull = car.AddComponent<BoxCollider>() };
            g.Hull.center = new Vector3(0f, .75f, 0f); g.Hull.size = new Vector3(1.75f, 1.2f, 4.1f); g.Hull.enabled = false;
            Rigidbody rb = car.AddComponent<Rigidbody>(); rb.isKinematic = true;
            g.Wheels = car.GetComponentsInChildren<Transform>().Where(t => t.name.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<Renderer>() != null && t.name.IndexOf("steer", StringComparison.OrdinalIgnoreCase) < 0).ToArray();
            g.Hubs = g.Wheels.Select(w => car.transform.InverseTransformPoint(w.GetComponent<Renderer>().bounds.center)).ToArray();
            car.transform.SetPositionAndRotation(new Vector3(Centre(wash).x - 45f, .04f, Road), Quaternion.Euler(0f, 90f, 0f));
            _guests.Add(g);
            return g;
        }

        private void Go(Guest g, Vector3 goal, bool queue)
        {
            Vector3 at = g.Car.transform.position; g.Path.Clear();
            if (at.z > 335f) g.Path.Add(new Vector3(goal.x - 5f, 0f, Road));
            if (queue) g.Path.Add(new Vector3(goal.x, 0f, goal.z + 1.8f));
            else { g.Path.Add(new Vector3(goal.x + (at.x < goal.x ? -2f : 2f), 0f, Lane + 1f)); g.Path.Add(new Vector3(goal.x, 0f, Lane - 3f)); }
            g.Path.Add(goal); g.Goal = goal;
            Person(g, false);
        }

        private void Leave(Guest g)
        {
            g.Leaving = true; g.Path.Clear(); Person(g, false);
            float x = g.Car.transform.position.x;
            if (g.Bay >= 0) g.Path.Add(new Vector3(x, -1f, Lane));   // y = -1 marks reversing
            g.Path.Add(new Vector3(x + 5f, 0f, Lane + 8f)); g.Path.Add(new Vector3(x + 12f, 0f, Road)); g.Path.Add(new Vector3(Centre(g.Wash).x + 55f, 0f, Road));
        }

        private bool Drive(Guest g, float dt)
        {
            Transform t = g.Car.transform;
            if (g.Path.Count == 0)
            {
                g.Speed = 0f; g.Hull.enabled = true;
                if (g.Place >= 0 && g.Person == null) Person(g, true);
                if (g.Leaving) return true;
                if (g.Bay >= 0) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, 180f, 0f), 1f - Mathf.Exp(-4f * dt));
                return false;
            }
            Vector3 goal = g.Path[0]; bool reverse = goal.y < 0f; goal.y = t.position.y;
            Vector3 d = goal - t.position; float dist = d.magnitude;
            // Never drive into the car ahead or the player.
            Vector3 dir = d / Mathf.Max(.01f, dist);
            bool blocked = _guests.Exists(o => o != g && o.Path.Count > 0 == true && o.Uid < g.Uid && Vector3.Dot(o.Car.transform.position - t.position, dir) > 0f && (o.Car.transform.position - t.position).sqrMagnitude < 30f);
            Transform player = PlayerModeController.Instance.FootController.transform;
            Vector3 p = player.position - t.position; if (PlayerModeController.Instance.CurrentMode == ControlMode.OnFoot && Vector3.Dot(p, dir) > 0f && p.sqrMagnitude < 14f) blocked = true;
            float target = blocked ? 0f : Mathf.Min(t.position.z > 334f ? 9f : 4.5f, .8f + dist * 1.2f + (g.Path.Count > 1 ? 2f : 0f));
            g.Speed = Mathf.MoveTowards(g.Speed, target, 6f * dt); g.Hull.enabled = t.position.z < 334f;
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
            w.SetDualHandAction(true, hand + new Vector3(0f, -.08f, -.26f), hand, 1f, 1f, 14f, 6f, 0f);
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
                    KuzeyyakaAutoServiceComplex.GetMechanicLevel(out int level, out _, out _);
                    int paid = BusinessSim.Finish(Data(_mineWash), _mineWash, j, (_mineChecks > 0 ? _mineQuality / _mineChecks : .95f) * Mathf.Lerp(.92f, 1.04f, level / 8f), PartsStore.Now);
                    D.mechanicXp += 25;
                    GameFeelAudio.PlayCoinChime(); SaveManager.Instance.Save(); VehicleGarage.RaiseChanged();
                    PlayerModeController.Instance.RaiseStatusMessage(En ? $"{j.customer} paid {paid} ₺ into the till" : $"{j.customer} kasaya {paid} ₺ ödedi");
                    return;
                }
            }
            if (_stepStarted) return; // stopped halfway: the business panel offers to continue
            RepairStep s = _mineSteps[_mineStep]; int index = _mineStep;
            Vector3 bay = Bay(_mineWash, g.Bay);
            OwnCarBay.WorkPoint(s.at, out Vector3 part, out Vector3 stand);
            Quaternion turn = Quaternion.Euler(0f, 180f, 0f);
            Enum.TryParse(s.tool, out ServiceTool tool);
            run.ExtraBay = bay; _stepStarted = true;
            run.RunAction(bay + turn * stand, bay + turn * part, $"{BusinessSim.ServiceName(_mine, _mineWash)}  {_mineStep + 1}/{_mineSteps.Length} · {s.Text}", new Color(.2f, .8f, .72f), s.low, s.seconds, -1, () =>
            {
                if (_mine == null || index != _mineStep) return;
                if (s.torque) { _mineChecks++; _mineQuality += run.Torque >= .37f && run.Torque <= .63f ? 1f : .7f; }
                _stepDone = true;
            }, tool, false, s.torque);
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
            Transform root = _roots[wash ? 1 : 0] = SimKit.Group(wash ? "OwnedCarWash" : "OwnedWorkshop", transform, Centre(wash));
            Material wall = SimKit.Mat(wash ? new Color(.78f, .86f, .9f) : new Color(.82f, .77f, .68f), .15f), steel = SimKit.Mat(new Color(.14f, .17f, .22f), .5f, .4f), floor = SimKit.Mat(new Color(.44f, .45f, .47f), wash ? .6f : .3f), asphalt = SimKit.Mat(new Color(.18f, .185f, .2f), .15f), white = SimKit.Mat(new Color(.92f, .92f, .92f), .2f), accent = SimKit.Mat(wash ? new Color(.1f, .55f, .75f) : new Color(.8f, .38f, .12f), .4f), rubber = SimKit.Mat(new Color(.07f, .07f, .08f), .1f), red = SimKit.Mat(new Color(.72f, .13f, .12f), .4f), wood = SimKit.Mat(new Color(.5f, .35f, .2f), .2f), glow = SimKit.Mat(new Color(.95f, .97f, 1f), .3f, 0f, 1.5f);
            float width = 4 * Pitch + .8f;
            SimKit.Box("Forecourt", root, new Vector3(0f, .015f, 14.6f), new Vector3(width, .03f, 21f), asphalt);
            SimKit.Box("Floor", root, new Vector3(0f, .03f, -.2f), new Vector3(width, .06f, 8.6f), floor);
            SimKit.Box("BackWall", root, new Vector3(0f, 2f, -4.4f), new Vector3(width, 4f, .3f), wall, true);
            foreach (float x in new[] { -width * .5f, width * .5f }) SimKit.Box("SideWall", root, new Vector3(x, 2f, -.4f), new Vector3(.3f, 4f, 8f), wall, true);
            SimKit.Box("Roof", root, new Vector3(0f, 4.1f, -.2f), new Vector3(width + .8f, .22f, 9.4f), steel);
            SimKit.Box("Fascia", root, new Vector3(0f, 4.35f, 4.45f), new Vector3(width + .8f, .95f, .2f), accent);
            string name = tier < 0 ? (wash ? T("SATILIK OTO YIKAMA", "CAR WASH FOR SALE") : T("SATILIK OTO TAMİRHANE", "WORKSHOP FOR SALE")) : BusinessSim.Tier(b, wash).Name.ToUpper(En ? System.Globalization.CultureInfo.InvariantCulture : new System.Globalization.CultureInfo("tr-TR"));
            SimKit.Sign(name, root, new Vector3(0f, 4.35f, 4.57f), 180f, .085f, Color.white);
            int bays = tier < 0 ? 0 : BusinessSim.Tier(b, wash).bays;
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * Pitch;
                if (i > 0) SimKit.Box("Pillar", root, new Vector3(x - Pitch * .5f, 2f, 3.8f), new Vector3(.22f, 4f, .22f), steel, true);
                if (i >= bays)
                {
                    SimKit.Box("Shutter", root, new Vector3(x, 1.75f, 3.8f), new Vector3(Pitch - .3f, 3.5f, .08f), SimKit.Mat(new Color(.55f, .58f, .6f), .35f, .3f), true);
                    for (int k = 0; k < 8; k++) SimKit.Box("Slat", root, new Vector3(x, .3f + k * .42f, 3.85f), new Vector3(Pitch - .32f, .03f, .03f), steel);
                    continue;
                }
                SimKit.Box("BayLight", root, new Vector3(x, 3.92f, 0f), new Vector3(.14f, .05f, 3f), glow);
                SimKit.Box("BayLine", root, new Vector3(x - 1.5f, .064f, .2f), new Vector3(.1f, .01f, 7f), white); SimKit.Box("BayLine", root, new Vector3(x + 1.5f, .064f, .2f), new Vector3(.1f, .01f, 7f), white);
                if (wash)
                {
                    SimKit.Box("Drain", root, new Vector3(x, .064f, 0f), new Vector3(.25f, .01f, 5f), steel);
                    SimKit.Cyl("Reel", root, new Vector3(x - 1.2f, 2f, -4.15f), .2f, .14f, rubber, false, Quaternion.Euler(90f, 0f, 0f));
                    SimKit.Cyl("Chemical", root, new Vector3(x + 1.1f, .35f, -3.9f), .2f, .6f, accent, true);
                    _sprays[i] = SimSpray.Create("BaySpray", root, new Color(.9f, .95f, 1f, .4f), 3.4f, .08f, 28f, .7f, .7f);
                    _sprays[i].transform.localPosition = new Vector3(x + 1.7f, 2.4f, .4f); _sprays[i].transform.localRotation = Quaternion.Euler(30f, -90f, 0f);
                    if (tier >= 2 && i == 2)
                        foreach (float s in new[] { -1.35f, 1.35f })
                        {
                            Transform brush = SimKit.Group("Brush", root, new Vector3(x + s, 1.25f, 1.6f)); _brushes.Add(brush);
                            SimKit.Cyl("Core", brush, Vector3.zero, .16f, 2.3f, accent);
                            for (int k = 0; k < 8; k++) SimKit.Box("Bristle", brush, Quaternion.Euler(0f, k * 45f, 0f) * new Vector3(0f, 0f, .24f), new Vector3(.05f, 2.2f, .2f), k % 2 == 0 ? accent : white, false, Quaternion.Euler(0f, k * 45f, 0f));
                        }
                }
                else
                {
                    foreach (float s in new[] { -.75f, .75f }) SimKit.Box("Ramp", root, new Vector3(x + s, .075f, 0f), new Vector3(.4f, .03f, 4f), SimKit.Mat(new Color(.95f, .74f, .12f), .3f));
                    Transform chest = SimKit.Group("Tools", root, new Vector3(x + 1.1f, 0f, -4f));
                    SimKit.Box("Body", chest, new Vector3(0f, .48f, 0f), new Vector3(.8f, .94f, .42f), i % 2 == 0 ? red : accent, true);
                    for (int k = 0; k < 4; k++) SimKit.Box("Handle", chest, new Vector3(0f, .2f + k * .2f, .22f), new Vector3(.6f, .02f, .02f), white);
                    SimKit.Box("Bench", root, new Vector3(x - .7f, .88f, -4f), new Vector3(1.7f, .07f, .5f), wood, true);
                    if (tier >= 1) { SimKit.Box("Diagnostic", root, new Vector3(x - .7f, 1.2f, -4.05f), new Vector3(.46f, .34f, .05f), steel); SimKit.Box("DiagnosticScreen", root, new Vector3(x - .7f, 1.2f, -4.02f), new Vector3(.4f, .28f, .01f), SimKit.Mat(new Color(.1f, .5f, .55f), .7f, 0f, 1.2f)); }
                    if (tier >= 2) SimKit.Cyl("Tyres", root, new Vector3(x - 1.5f, .35f, -3.2f), .32f, .7f, rubber, true);
                }
            }
            // Desk and waiting corner outside the shutters.
            float side = wash ? -width * .5f + 1f : width * .5f - 1f;
            Transform desk = SimKit.Group("Desk", root, new Vector3(side, 0f, 6.6f));
            SimKit.Box("Counter", desk, new Vector3(0f, .5f, 0f), new Vector3(1.4f, 1f, .5f), wood, true); SimKit.Box("CounterTop", desk, new Vector3(0f, 1.02f, 0f), new Vector3(1.5f, .05f, .6f), steel);
            SimKit.Box("Awning", desk, new Vector3(0f, 2.6f, 0f), new Vector3(2.2f, .06f, 1.7f), accent); foreach (float x in new[] { -1f, 1f }) SimKit.Cyl("AwningPole", desk, new Vector3(x, 1.3f, -.7f), .035f, 2.6f, steel);
            for (int i = 0; i < 6; i++) SimKit.Box("SlotLine", root, new Vector3((i - 2.5f) * 3.4f + (i < 3 ? 0f : 0f), .035f, 19f), new Vector3(.1f, .01f, 4.4f), white);
            SimKit.NightLamp(root, new Vector3(0f, 3.7f, 3f), 18f, 22f); SimKit.NightLamp(root, new Vector3(0f, 4.4f, 9f), 20f, 16f);
            SimKit.Prompt(wash ? "auto_business_wash" : "auto_business_repair", root, new Vector3(side, .1f, 7.6f), 2.2f, tier < 0 ? "İşletmeyi incele" : "İşletme defteri", tier < 0 ? "Look at the business" : "Business book");
            WorldPlacementValidator.AuditBuilt(wash ? "OwnedCarWash" : "OwnedWorkshop", root);
            PlayerModeController.Instance?.RefreshInteractablesCache();
        }

        private static string T(string tr, string en) => En ? en : tr;
    }
}
