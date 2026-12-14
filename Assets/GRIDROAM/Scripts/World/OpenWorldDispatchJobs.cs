using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Three open-world dispatch jobs, each started at its own kiosk (also listed on the phone's "Para Kazan" sheet):
    ///   • Moto Kurye (Sultan Kargo, Fatih Bulvarı): 3 parcels to 3 doors; pay grows with distance, on-time bonus.
    ///   • Yol Yardım (Petrol Yolu): a broken-down car calls in; drive there, fix it (stay next to it ~5 s), next call
    ///     follows automatically until the shift is ended at the kiosk. Fast arrival bonus.
    ///   • Nakliyat (Seyyid Kutup): load 3 boxes at one house, bring them BY CAR to another house, unload. Pay by
    ///     distance + on-time bonus.
    /// Pay goes through <see cref="CareerSystem"/> (career XP + level bonus). Only one dispatch job runs at a time,
    /// and none while a story mission, a job-board job or the valet shift is active.
    /// </summary>
    public sealed class OpenWorldDispatchJobs : MonoBehaviour
    {
        public enum Kind { None = 0, Courier = 1, Roadside = 2, Moving = 3 }

        private enum Stage { Idle, Deliver, GoToCar, Repairing, Load, Haul, Unload }

        private sealed class Depot
        {
            public Kind Kind;
            public Vector3 Desired;
            public Vector3 Position;
            public InteractableTrigger Trigger;
            public string SignText;
            public Color SignColor;
        }

        // ---------------------------------------------------------------- layout
        private static readonly Vector3 CourierDepotDesired = new Vector3(24.0f, 0.05f, 128.8f);
        private static readonly Vector3 RoadsideDepotDesired = new Vector3(105.0f, 0.05f, 16.0f);
        private static readonly Vector3 MovingDepotDesired = new Vector3(-79.0f, 0.05f, 18.0f);

        /// <summary>Road shoulders where a broken-down car can wait (validated with a clear-spot check at spawn).</summary>
        private static readonly (Vector3 pos, float yaw)[] RoadsideSpots =
        {
            (new Vector3(102.5f, 0.05f, -150f), 0f), (new Vector3(102.5f, 0.05f, -110f), 0f), (new Vector3(102.5f, 0.05f, -40f), 0f),
            (new Vector3(102.5f, 0.05f, 90f), 0f), (new Vector3(102.5f, 0.05f, 120f), 0f), (new Vector3(102.5f, 0.05f, 160f), 0f),
            (new Vector3(-91.5f, 0.05f, -150f), 180f), (new Vector3(-91.5f, 0.05f, -30f), 180f), (new Vector3(-91.5f, 0.05f, 90f), 180f),
            (new Vector3(-91.5f, 0.05f, 140f), 180f), (new Vector3(-40f, 0.05f, -182.5f), 90f), (new Vector3(60f, 0.05f, -182.5f), 90f),
            (new Vector3(-50f, 0.05f, 180.5f), 270f),
            // Istanbul Side Roadside Breakdown Spots (Anadolu & Avrupa Yakası!)
            (new Vector3(-526f, 0.05f,  120f),   0f), // Anadolu Sahil Yolu · Kadıköy
            (new Vector3(-526f, 0.05f, -110f), 180f), // Anadolu Sahil Yolu · Üsküdar
            (new Vector3(-484f, 0.05f,  190f),   0f), // Söğütlüçeşme Cd.
            (new Vector3(-784f, 0.05f,  110f),   0f), // Avrupa Sahil Yolu · Beşiktaş
            (new Vector3(-784f, 0.05f, -120f), 180f), // Avrupa Sahil Yolu · Sultanahmet
            (new Vector3(-835f, 0.05f,   88f),   0f), // Barbaros Blv.
            (new Vector3(-962f, 0.05f,  180f),   0f)  // Tarlabaşı Blv. · Beyoğlu
        };

        private const int CourierParcels = 3;
        private const int MovingBoxes = 3;
        private const float RepairSeconds = 5f;
        private const float RepairRange = 3.6f;
        private const float StopRadius = 3.0f;

        public static OpenWorldDispatchJobs Instance { get; private set; }
        public static bool IsBusy => Instance != null && Instance.Active != Kind.None;

        public Kind Active { get; private set; } = Kind.None;

        private readonly List<Depot> _depots = new List<Depot>(3);
        private readonly List<Material> _mats = new List<Material>(8);
        private Material _markerMat, _boxMat, _kioskMat, _hazardMat;
        private bool _subscribed;
        private bool _built;

        // target marker + its interaction trigger
        private GameObject _marker;
        private TextMesh _markerLabel;
        private InteractableTrigger _stopTrigger;
        private Vector3 _targetPos;
        private string _targetLabelTr = "", _targetLabelEn = "";

        // run state
        private Stage _stage = Stage.Idle;
        private float _stageStartedAt;
        private float _stageDeadline;
        private Vector3 _legFrom;
        private float _legDistance;
        private int _runEarned;
        private int _runCount;
        private float _endConfirmUntil;

        // courier
        private readonly List<PaintableHouse> _courierStops = new List<PaintableHouse>(CourierParcels);
        private int _courierIndex;

        // roadside
        private SedanVehicleController _brokenCar;
        private GameObject _hazardTriangle;
        private float _repairProgress;
        private float _nextCallAt = -1f;
        private int _lastSpot = -1;
        private float _nextSmokeAt;
        private string _brokenFaultTr = "", _brokenFaultEn = "";

        // moving
        private PaintableHouse _moveFrom, _moveTo;
        private readonly List<GameObject> _boxes = new List<GameObject>(MovingBoxes);
        private int _boxesLoaded, _boxesUnloaded;
        private bool _arrivedByCar;

        // HUD
        private GameObject _hud;
        private Text _hudText;
        private float _nextHudRefresh;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null || Instance != null) return;
            new GameObject("OpenWorldDispatchJobs").AddComponent<OpenWorldDispatchJobs>();
        }

        /// <summary>Kiosk position for the phone list (resolved spot once built, else the planned spot).</summary>
        public static Vector3 DepotPosition(Kind kind)
        {
            if (Instance != null)
                foreach (Depot d in Instance._depots) if (d.Kind == kind) return d.Position;
            switch (kind)
            {
                case Kind.Courier: return CourierDepotDesired;
                case Kind.Roadside: return RoadsideDepotDesired;
                default: return MovingDepotDesired;
            }
        }

        public static string CareerFor(Kind kind) =>
            kind == Kind.Courier ? CareerSystem.Courier : kind == Kind.Roadside ? CareerSystem.Roadside : CareerSystem.Moving;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            _markerMat = MakeMat(new Color(0.20f, 0.90f, 1.0f, 1f), 1.8f);
            _boxMat = MakeMat(new Color(0.72f, 0.52f, 0.30f, 1f), 0f);
            _kioskMat = MakeMat(new Color(0.10f, 0.13f, 0.18f, 1f), 0f);
            _hazardMat = MakeMat(new Color(1.0f, 0.25f, 0.12f, 1f), 1.4f);

            BuildDepot(Kind.Courier, CourierDepotDesired, "KARGO · KURYE", new Color(1.0f, 0.62f, 0.15f));
            BuildDepot(Kind.Roadside, RoadsideDepotDesired, "YOL YARDIM", new Color(0.95f, 0.85f, 0.20f));
            BuildDepot(Kind.Moving, MovingDepotDesired, "NAKLİYAT", new Color(0.40f, 0.80f, 0.45f));
            BuildMarker();
            BuildHud();
            _built = true;
            RefreshPrompts();
            ActivityDirectory.Invalidate();

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.OnInteracted += HandleInteracted;
                mode.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            if (_brokenCar != null) Destroy(_brokenCar.gameObject);
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        // ================================================================= world build helpers
        private Material MakeMat(Color c, float emit)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (emit > 0f)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * emit);
            }
            _mats.Add(m);
            return m;
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 worldPos, Vector3 scale, Material mat, bool collider)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.name = name;
            g.transform.SetParent(parent, true);
            g.transform.position = worldPos;
            g.transform.localScale = scale;
            if (!collider) { Collider c = g.GetComponent<Collider>(); if (c != null) Destroy(c); }
            Renderer r = g.GetComponent<Renderer>();
            if (r != null) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            return g;
        }

        private static TextMesh Label(Transform parent, Vector3 worldPos, string text, float size, Color col)
        {
            GameObject g = new GameObject("Label");
            g.transform.SetParent(parent, true);
            g.transform.position = worldPos;
            TextMesh tm = g.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = size;
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            return tm;
        }

        /// <summary>Nearest spot around <paramref name="desired"/> with room for a person-size kiosk on flat ground.</summary>
        private static Vector3 FindClearGround(Vector3 desired, Vector3 halfExtents)
        {
            for (int ring = 0; ring <= 6; ring++)
            {
                int steps = ring == 0 ? 1 : 8;
                for (int s = 0; s < steps; s++)
                {
                    float ang = s * Mathf.PI * 2f / steps;
                    Vector3 p = desired + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (ring * 1.5f);
                    if (!Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.normal.y < 0.95f || hit.point.y > 0.8f || hit.point.y < -0.6f) continue;
                    p.y = hit.point.y + 0.02f;
                    bool blocked = false;
                    foreach (Collider c in Physics.OverlapBox(p + Vector3.up * (halfExtents.y + 0.1f), halfExtents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (c == null) continue;
                        if (c.bounds.size.x > 60f || c.bounds.size.z > 60f) continue; // ground / road slabs
                        blocked = true;
                        break;
                    }
                    if (!blocked) return p;
                }
            }
            return desired;
        }

        private void BuildDepot(Kind kind, Vector3 desired, string sign, Color signColor)
        {
            Vector3 pos = FindClearGround(desired, new Vector3(0.9f, 1.1f, 0.9f));
            Material signMat = MakeMat(signColor, 1.1f);
            GameObject kiosk = Prim(PrimitiveType.Cube, $"DispatchKiosk_{kind}", transform, pos + new Vector3(0f, 0.6f, 0f), new Vector3(0.9f, 1.2f, 0.6f), _kioskMat, collider: true);
            Prim(PrimitiveType.Cube, "Pole", kiosk.transform, pos + new Vector3(0f, 1.55f, 0f), new Vector3(0.08f, 0.8f, 0.08f), _kioskMat, collider: false);
            GameObject board = Prim(PrimitiveType.Cube, "Sign", kiosk.transform, pos + new Vector3(0f, 2.15f, 0f), new Vector3(1.9f, 0.55f, 0.08f), signMat, collider: false);
            TextMesh t1 = Label(board.transform, pos + new Vector3(0f, 2.15f, -0.06f), sign, 0.05f, new Color(0.06f, 0.07f, 0.10f));
            TextMesh t2 = Label(board.transform, pos + new Vector3(0f, 2.15f, 0.06f), sign, 0.05f, new Color(0.06f, 0.07f, 0.10f));
            t2.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            _ = t1;

            InteractableTrigger trig = kiosk.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, $"dispatch_{kind.ToString().ToLowerInvariant()}", "ui.btn.talk", 3.2f);
            _depots.Add(new Depot { Kind = kind, Desired = desired, Position = pos, Trigger = trig, SignText = sign, SignColor = signColor });
        }

        private void BuildMarker()
        {
            _marker = new GameObject("DispatchTargetMarker");
            _marker.transform.SetParent(transform, false);
            Prim(PrimitiveType.Cylinder, "Ring", _marker.transform, Vector3.zero, new Vector3(2.6f, 0.02f, 2.6f), _markerMat, collider: false);
            Prim(PrimitiveType.Cylinder, "Beam", _marker.transform, new Vector3(0f, 2.6f, 0f), new Vector3(0.18f, 2.6f, 0.18f), _markerMat, collider: false);
            _markerLabel = Label(_marker.transform, new Vector3(0f, 5.8f, 0f), "", 0.09f, new Color(0.75f, 0.97f, 1f));
            _markerLabel.gameObject.AddComponent<DispatchBillboard>();
            _stopTrigger = _marker.AddComponent<InteractableTrigger>();
            _stopTrigger.Configure(InteractableKind.InspectObject, "dispatch_stop", "ui.btn.talk", StopRadius);
            _stopTrigger.IsPriorityTarget = true;
            _marker.SetActive(false);
        }

        private void BuildHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_DispatchHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cGo.transform.SetParent(transform, false);
            Canvas canvas = cGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _hud = new GameObject("DispatchHud", typeof(RectTransform), typeof(Image));
            _hud.transform.SetParent(cGo.transform, false);
            RectTransform rt = (RectTransform)_hud.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -132f);
            rt.sizeDelta = new Vector2(660f, 74f);
            Image bg = _hud.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(bg, OurWorldUiKit.PillSprite, new Color(0.05f, 0.08f, 0.13f, 0.88f));
            bg.raycastTarget = false;
            _hudText = OurWorldUiKit.CreateStretchText("Text", _hud.transform, "", 19, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _hudText.raycastTarget = false;
            _hudText.lineSpacing = 1.1f;
            _hud.SetActive(false);
        }

        private void RefreshPrompts()
        {
            foreach (Depot d in _depots)
            {
                if (d.Trigger == null) continue;
                string lv = CareerSystem.Badge(CareerFor(d.Kind));
                if (Active == d.Kind)
                {
                    d.Trigger.SetCustomPrompt("Vardiyayı bitir", "End shift");
                    continue;
                }
                switch (d.Kind)
                {
                    case Kind.Courier:
                        d.Trigger.SetCustomPrompt($"📦 Moto Kurye: 3 paket · 35–110 ₺/paket ({lv})", $"📦 Moto Courier: 3 parcels · 35–110 ₺ each ({lv})");
                        break;
                    case Kind.Roadside:
                        d.Trigger.SetCustomPrompt($"🔧 Yol Yardım: arıza başı 100–200 ₺ ({lv})", $"🔧 Roadside Assist: 100–200 ₺ per fix ({lv})");
                        break;
                    case Kind.Moving:
                        d.Trigger.SetCustomPrompt($"🚚 Nakliyat: 3 koli taşı · 150–320 ₺ ({lv})", $"🚚 Moving Job: haul 3 boxes · 150–320 ₺ ({lv})");
                        break;
                }
            }
        }

        // ================================================================= interaction
        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            if (trig == _stopTrigger) { HandleStopInteract(); return; }
            foreach (Depot d in _depots)
            {
                if (trig != d.Trigger) continue;
                if (Active == Kind.None) TryStart(d.Kind);
                else if (Active == d.Kind) TryEnd();
                else Toast(En ? $"Finish your {CareerSystem.Name(CareerFor(Active))} shift first." : $"Önce {CareerSystem.Name(CareerFor(Active))} vardiyanı bitir.");
                return;
            }
        }

        private static void Toast(string msg) => PlayerModeController.Instance?.RaiseStatusMessage(msg);

        public bool TryStart(Kind kind)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || Active != Kind.None) return false;
            if (JobManager.Instance != null && JobManager.Instance.HasActiveJob)
            {
                Toast(En ? "Finish your current job first." : "Önce elindeki işi bitir.");
                return false;
            }
            if (ValetParkingJob.Instance != null && ValetParkingJob.Instance.IsShiftActive)
            {
                Toast(En ? "End your valet shift first." : "Önce vale vardiyanı bitir.");
                return false;
            }

            if (!OpenWorldMissionGate.AllowJobStart("dispatch_" + kind)) return false;

            _runEarned = 0;
            _runCount = 0;
            bool ok = false;
            Active = kind;
            switch (kind)
            {
                case Kind.Courier: ok = StartCourier(); break;
                case Kind.Roadside: ok = StartRoadside(); break;
                case Kind.Moving: ok = StartMoving(); break;
            }
            if (!ok)
            {
                Active = Kind.None;
                ClearTarget();
                Toast(En ? "No work available right now — try again in a moment." : "Şu an iş yok — birazdan tekrar dene.");
                return false;
            }
            _hud.SetActive(true);
            RefreshPrompts();
            GameFeelAudio.PlayCoinChime();
            return true;
        }

        private void TryEnd()
        {
            bool midTask = (Active == Kind.Courier && _courierIndex < _courierStops.Count) ||
                           (Active == Kind.Moving && _boxesLoaded > 0) ||
                           (Active == Kind.Roadside && _stage == Stage.Repairing);
            if (midTask && Time.time > _endConfirmUntil)
            {
                _endConfirmUntil = Time.time + 6f;
                Toast(En ? "A job is still in progress — its pay will be lost. Press again to end anyway."
                         : "Elinde yarım iş var — ücreti yanar. Yine de bitirmek için tekrar bas.");
                return;
            }
            EndShift(summary: true);
        }

        /// <summary>Ends the active dispatch job (used by the kiosks, mission start and the playtest bot).</summary>
        public void EndShift(bool summary)
        {
            if (Active == Kind.None) return;
            Kind was = Active;
            Active = Kind.None;
            _stage = Stage.Idle;
            ClearTarget();
            if (_brokenCar != null) Destroy(_brokenCar.gameObject);
            _brokenCar = null;
            if (_hazardTriangle != null) Destroy(_hazardTriangle);
            _hazardTriangle = null;
            foreach (GameObject b in _boxes) if (b != null) Destroy(b);
            _boxes.Clear();
            _courierStops.Clear();
            _nextCallAt = -1f;
            _hud.SetActive(false);
            RefreshPrompts();
            PlayerModeController.Instance?.RefreshInteractablesCache();
            if (!summary) return;
            if (_runCount > 0) GameFeelAudio.PlayMilestoneFanfare();
            string name = CareerSystem.Name(CareerFor(was));
            Toast(En ? $"✅ {name} shift over · {_runCount} done · {_runEarned} ₺ earned · {CareerSystem.Badge(CareerFor(was))}"
                     : $"✅ {name} vardiyası bitti · {_runCount} iş · {_runEarned} ₺ kazanç · {CareerSystem.Badge(CareerFor(was))}");
        }

        private void SetTarget(Vector3 pos, string labelTr, string labelEn, string promptTr, string promptEn, bool interactable)
        {
            _targetPos = pos;
            _targetLabelTr = labelTr;
            _targetLabelEn = labelEn;
            _marker.transform.position = new Vector3(pos.x, pos.y + 0.03f, pos.z);
            _marker.SetActive(true);
            _markerLabel.text = En ? labelEn : labelTr;
            _stopTrigger.enabled = interactable;
            _stopTrigger.SetCustomPrompt(promptTr, promptEn);
            PhonePanelController.Instance?.SetCustomWaypoint(pos, En ? labelEn : labelTr);
            PlayerModeController.Instance?.RefreshInteractablesCache();
        }

        private void ClearTarget()
        {
            if (_marker != null) _marker.SetActive(false);
            PhonePanelController phone = PhonePanelController.Instance;
            if (phone != null && phone.HasCustomWaypoint) phone.ClearCustomWaypoint();
            PlayerModeController.Instance?.RefreshInteractablesCache();
        }

        private void BeginLeg(Stage stage, Vector3 from, Vector3 to, float secondsPerMeter, float baseSeconds)
        {
            _stage = stage;
            _legFrom = from;
            _legDistance = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(to.x, 0f, to.z));
            _stageStartedAt = Time.time;
            _stageDeadline = Time.time + baseSeconds + _legDistance * secondsPerMeter;
        }

        private bool OnTime => Time.time <= _stageDeadline;

        private int PayJob(int baseAmount, string reasonTr, string reasonEn)
        {
            int paid = CareerSystem.Pay(CareerFor(Active), baseAmount);
            _runEarned += paid;
            _runCount++;
            NeighborhoodReputation.AddReputation(6);
            GameFeelAudio.PlayCoinChime();
            Toast(En ? $"💸 {reasonEn} +{paid} ₺" : $"💸 {reasonTr} +{paid} ₺");
            return paid;
        }

        private static PlayerModeController Mode => PlayerModeController.Instance;

        private static Vector3 PlayerPos => Mode != null ? Mode.ActiveWorldPosition : Vector3.zero;

        private static List<PaintableHouse> Houses()
        {
            var list = new List<PaintableHouse>();
            foreach (PaintableHouse h in FindObjectsByType<PaintableHouse>(FindObjectsInactive.Exclude))
            {
                if (h == null) continue;
                Vector3 d = h.FrontDoorWorldPosition;
                if (Mathf.Abs(d.x) > 400f || Mathf.Abs(d.z) > 400f || d.y > 1.5f) continue;
                list.Add(h);
            }
            return list;
        }

        private void HandleStopInteract()
        {
            switch (_stage)
            {
                case Stage.Deliver: DeliverParcel(); break;
                case Stage.GoToCar: BeginRepair(); break;
                case Stage.Repairing: Toast(En ? "Repair in progress — stay next to the car." : "Tamir sürüyor — aracın yanında kal."); break;
                case Stage.Load: LoadBox(); break;
                case Stage.Haul: TryArriveWithBoxes(); break;
                case Stage.Unload: UnloadBox(); break;
            }
        }

        // ================================================================= courier
        private bool StartCourier()
        {
            List<PaintableHouse> all = Houses();
            Vector3 depot = DepotPosition(Kind.Courier);
            all.RemoveAll(h => Vector3.Distance(h.FrontDoorWorldPosition, depot) < 30f || Vector3.Distance(h.FrontDoorWorldPosition, depot) > 260f);
            if (all.Count < CourierParcels) return false;

            _courierStops.Clear();
            Vector3 cur = depot;
            for (int i = 0; i < CourierParcels; i++)
            {
                // pick among the 5 nearest unused doors (keeps the route sensible but varied)
                all.Sort((a, b) => Vector3.Distance(a.FrontDoorWorldPosition, cur).CompareTo(Vector3.Distance(b.FrontDoorWorldPosition, cur)));
                int pickFrom = Mathf.Min(5, all.Count);
                PaintableHouse h = null;
                for (int tries = 0; tries < 8 && h == null; tries++)
                {
                    PaintableHouse c = all[Random.Range(0, pickFrom)];
                    if (Vector3.Distance(c.FrontDoorWorldPosition, cur) >= 18f) h = c;
                }
                if (h == null) h = all[0];
                _courierStops.Add(h);
                all.Remove(h);
                cur = h.FrontDoorWorldPosition;
                if (all.Count == 0) break;
            }
            _courierIndex = 0;
            NextCourierStop(DepotPosition(Kind.Courier));
            Toast(En ? $"📦 {_courierStops.Count} parcels loaded! Hop on a bike or car and deliver them — on time = +40% bonus."
                     : $"📦 {_courierStops.Count} paket yüklendi! Bir bisiklet ya da araca atla ve teslim et — zamanında teslim +%40 bonus.");
            return _courierStops.Count > 0;
        }

        private void NextCourierStop(Vector3 from)
        {
            PaintableHouse h = _courierStops[_courierIndex];
            Vector3 door = h.FrontDoorWorldPosition;
            BeginLeg(Stage.Deliver, from, door, 0.16f, 40f);
            SetTarget(door, $"📦 Paket {_courierIndex + 1}/{_courierStops.Count}", $"📦 Parcel {_courierIndex + 1}/{_courierStops.Count}",
                "📦 Paketi teslim et", "📦 Deliver the parcel", interactable: true);
        }

        private void DeliverParcel()
        {
            if (_courierIndex >= _courierStops.Count) return;
            int basePay = Mathf.Clamp(30 + Mathf.RoundToInt(_legDistance * 0.35f), 35, 110);
            bool onTime = OnTime;
            if (onTime) basePay = Mathf.RoundToInt(basePay * 1.4f);
            GameFeelAudio.SpawnBurst(_targetPos + Vector3.up * 1.2f, new Color(1f, 0.7f, 0.2f), 12, 0.7f);
            PayJob(basePay, onTime ? "Paket zamanında teslim!" : "Paket teslim edildi.", onTime ? "Parcel delivered on time!" : "Parcel delivered.");
            if (SaveManager.Instance != null) SaveManager.Instance.Data.courierParcelsDelivered++;

            Vector3 from = _targetPos;
            _courierIndex++;
            if (_courierIndex < _courierStops.Count)
            {
                NextCourierStop(from);
                return;
            }
            // route bonus, then back to the depot for a new round
            int bonus = CareerSystem.Pay(CareerSystem.Courier, 25, countsAsJob: false);
            _runEarned += bonus;
            _stage = Stage.Idle;
            ClearTarget();
            Toast(En ? $"🏁 Route done! +{bonus} ₺ route bonus. Back to Sultan Kargo for a new round, or end the shift there."
                     : $"🏁 Tur tamam! +{bonus} ₺ tur bonusu. Yeni tur için Sultan Kargo'ya dön ya da orada vardiyayı bitir.");
            EndShift(summary: true);
        }

        // ================================================================= roadside
        private bool StartRoadside()
        {
            if (AmbientTrafficManager.Instance == null || AmbientTrafficManager.Instance.DrivableCarPrefab == null) return false;
            Toast(En ? "🔧 Roadside shift started! Calls will come in — drive to the broken car and fix it. Arrive fast for a bonus."
                     : "🔧 Yol yardım vardiyası başladı! Çağrı gelecek — arızalı araca git ve tamir et. Hızlı varırsan bonus var.");
            return SpawnBrokenCar();
        }

        private static readonly (string tr, string en)[] Faults =
        {
            ("Akü bitmiş", "Dead battery"), ("Lastik patlamış", "Flat tyre"), ("Motor hararet yaptı", "Engine overheated"),
            ("Marş basmıyor", "Won't start"), ("Kayış koptu", "Snapped belt"), ("Yakıt pompası arızalı", "Fuel pump failure"),
        };

        private bool SpawnBrokenCar()
        {
            GameObject prefab = AmbientTrafficManager.Instance != null ? AmbientTrafficManager.Instance.DrivableCarPrefab : null;
            if (prefab == null) return false;
            Vector3 player = PlayerPos;
            var candidates = new List<int>();
            for (int i = 0; i < RoadsideSpots.Length; i++)
            {
                float d = Vector3.Distance(player, RoadsideSpots[i].pos);
                if (i != _lastSpot && d > 45f && d < 320f) candidates.Add(i);
            }
            if (candidates.Count == 0) for (int i = 0; i < RoadsideSpots.Length; i++) if (i != _lastSpot) candidates.Add(i);
            int spot = candidates[Random.Range(0, candidates.Count)];
            _lastSpot = spot;

            Quaternion rot = Quaternion.Euler(0f, RoadsideSpots[spot].yaw, 0f);
            GameObject go = Instantiate(prefab, RoadsideSpots[spot].pos + Vector3.up * 0.25f, rot);
            go.name = "RoadsideBrokenCar";
            go.SetActive(true);
            SedanVehicleController car = go.GetComponent<SedanVehicleController>();
            if (car == null) { Destroy(go); return false; }
            Vector3 clear = SedanVehicleController.FindClearSpot(car, RoadsideSpots[spot].pos, rot);
            go.transform.position = clear + Vector3.up * 0.25f;
            car.SetFuel(0.3f);
            // the stranded car is not drivable: its trigger becomes the job's "fix it" point
            InteractableTrigger carTrig = go.GetComponent<InteractableTrigger>();
            if (carTrig != null) Destroy(carTrig);
            _brokenCar = car;

            var fault = Faults[Random.Range(0, Faults.Length)];
            _brokenFaultTr = fault.tr;
            _brokenFaultEn = fault.en;
            if (_hazardTriangle != null) Destroy(_hazardTriangle);
            _hazardTriangle = Prim(PrimitiveType.Cube, "HazardTriangle", transform, clear - go.transform.forward * 4.5f + Vector3.up * 0.3f,
                new Vector3(0.6f, 0.55f, 0.06f), _hazardMat, collider: false);
            _hazardTriangle.transform.rotation = rot * Quaternion.Euler(0f, 0f, 45f);

            Vector3 side = clear + go.transform.right * 1.6f;
            BeginLeg(Stage.GoToCar, player, side, 0.14f, 40f);
            _repairProgress = 0f;
            SetTarget(side, $"🔧 {fault.tr}", $"🔧 {fault.en}", $"🔧 Arızayı onar ({fault.tr})", $"🔧 Fix it ({fault.en})", interactable: true);
            RealWorldDetailsSystem.PlayCarAlarmChirp(clear, highTone: true);
            Toast(En ? $"📞 New call: {fault.en}! Car marked on your map — {Mathf.RoundToInt(_legDistance)} m away."
                     : $"📞 Yeni çağrı: {fault.tr}! Araç haritanda işaretli — {Mathf.RoundToInt(_legDistance)} m uzakta.");
            return true;
        }

        private void BeginRepair()
        {
            PlayerModeController mode = Mode;
            if (mode == null) return;
            if (mode.CurrentMode != ControlMode.OnFoot)
            {
                Toast(En ? "Step out of the vehicle to work on the car." : "Araca bakmak için önce araçtan in.");
                return;
            }
            _stage = Stage.Repairing;
            _stopTrigger.SetCustomPrompt("🔧 Tamir ediliyor…", "🔧 Repairing…");
            Toast(En ? "🔧 Repairing — stay next to the car." : "🔧 Tamir başladı — aracın yanında kal.");
        }

        private void TickRepair()
        {
            if (_brokenCar == null) { EndShift(summary: true); return; }
            PlayerModeController mode = Mode;
            bool near = mode != null && mode.CurrentMode == ControlMode.OnFoot &&
                        Vector3.Distance(PlayerPos, _brokenCar.transform.position) <= RepairRange + 1.2f;
            if (near) _repairProgress += Time.deltaTime / RepairSeconds;
            if (Time.time >= _nextSmokeAt)
            {
                _nextSmokeAt = Time.time + 0.6f;
                GameFeelAudio.SpawnBurst(_brokenCar.transform.position + _brokenCar.transform.forward * 1.8f + Vector3.up * 1.1f,
                    near ? new Color(1f, 0.85f, 0.4f) : new Color(0.55f, 0.55f, 0.55f), 5, 0.4f);
            }
            if (_repairProgress < 1f) return;

            bool fast = (_stageDeadline - _stageStartedAt) > 0f && Time.time <= _stageDeadline + RepairSeconds + 3f;
            int basePay = Mathf.Clamp(90 + Mathf.RoundToInt(_legDistance * 0.3f), 100, 200);
            if (fast) basePay = Mathf.RoundToInt(basePay * 1.3f);
            PayJob(basePay, fast ? "Hızlı yol yardımı!" : "Araç tamir edildi.", fast ? "Speedy roadside fix!" : "Car fixed.");
            if (SaveManager.Instance != null) SaveManager.Instance.Data.roadsideCarsFixed++;
            GameFeelAudio.SpawnBurst(_brokenCar.transform.position + Vector3.up * 1.4f, new Color(0.3f, 1f, 0.5f), 16, 0.9f);

            Destroy(_brokenCar.gameObject, 1.2f);
            _brokenCar = null;
            if (_hazardTriangle != null) Destroy(_hazardTriangle, 1.2f);
            _hazardTriangle = null;
            _stage = Stage.Idle;
            ClearTarget();
            _nextCallAt = Time.time + Random.Range(6f, 10f);
            Toast(En ? "📞 Waiting for the next call… (end the shift at the Yol Yardım kiosk)" : "📞 Sıradaki çağrı bekleniyor… (vardiyayı Yol Yardım kulübesinde bitir)");
        }

        // ================================================================= moving
        private bool StartMoving()
        {
            List<PaintableHouse> all = Houses();
            Vector3 depot = DepotPosition(Kind.Moving);
            List<PaintableHouse> fromCands = all.FindAll(h => Vector3.Distance(h.FrontDoorWorldPosition, depot) is > 20f and < 140f);
            if (fromCands.Count == 0) return false;
            _moveFrom = fromCands[Random.Range(0, fromCands.Count)];
            Vector3 a = _moveFrom.FrontDoorWorldPosition;
            List<PaintableHouse> toCands = all.FindAll(h => h != _moveFrom && Vector3.Distance(h.FrontDoorWorldPosition, a) is > 90f and < 240f);
            if (toCands.Count == 0) toCands = all.FindAll(h => h != _moveFrom && Vector3.Distance(h.FrontDoorWorldPosition, a) > 50f);
            if (toCands.Count == 0) return false;
            _moveTo = toCands[Random.Range(0, toCands.Count)];

            _boxesLoaded = _boxesUnloaded = 0;
            _arrivedByCar = false;
            foreach (GameObject b in _boxes) if (b != null) Destroy(b);
            _boxes.Clear();
            Vector3 right = Vector3.Cross(Vector3.up, (a - depot).normalized);
            for (int i = 0; i < MovingBoxes; i++)
            {
                Vector3 p = a + right * (1.2f + i * 0.75f) + Vector3.up * 0.3f;
                _boxes.Add(Prim(PrimitiveType.Cube, $"MovingBox_{i}", transform, p, new Vector3(0.6f, 0.55f, 0.6f), _boxMat, collider: false));
            }
            BeginLeg(Stage.Load, depot, a, 0.2f, 60f);
            SetTarget(a, "🚚 Koliler", "🚚 Boxes", $"📦 Koliyi yükle (0/{MovingBoxes})", $"📦 Load a box (0/{MovingBoxes})", interactable: true);
            Toast(En ? "🚚 Moving job! Bring a car to the marked house, load the 3 boxes, then drive them to the new address."
                     : "🚚 Nakliyat işi! İşaretli eve araçla git, 3 koliyi yükle, sonra yeni adrese götür.");
            return true;
        }

        private void LoadBox()
        {
            if (_boxesLoaded >= MovingBoxes) return;
            if (Mode != null && Mode.CurrentMode != ControlMode.OnFoot) { Toast(En ? "Step out to load boxes." : "Koli yüklemek için araçtan in."); return; }
            GameObject b = _boxes.Count > _boxesLoaded ? _boxes[_boxesLoaded] : null;
            if (b != null) b.SetActive(false);
            _boxesLoaded++;
            GameFeelAudio.PlayUiClick();
            if (_boxesLoaded < MovingBoxes)
            {
                _stopTrigger.SetCustomPrompt($"📦 Koliyi yükle ({_boxesLoaded}/{MovingBoxes})", $"📦 Load a box ({_boxesLoaded}/{MovingBoxes})");
                return;
            }
            Vector3 b2 = _moveTo.FrontDoorWorldPosition;
            BeginLeg(Stage.Haul, _moveFrom.FrontDoorWorldPosition, b2, 0.16f, 70f);
            SetTarget(b2, "🚚 Yeni adres", "🚚 New address", "📦 Kolileri indir", "📦 Unload the boxes", interactable: true);
            Toast(En ? $"🚚 All boxes loaded! Drive them to the new address ({Mathf.RoundToInt(_legDistance)} m) — boxes travel by car only."
                     : $"🚚 Koliler yüklendi! Yeni adrese araçla götür ({Mathf.RoundToInt(_legDistance)} m) — koliler sadece araçla taşınır.");
        }

        private void TryArriveWithBoxes()
        {
            if (!_arrivedByCar)
            {
                Toast(En ? "The boxes are too heavy to carry — drive here with a car." : "Koliler elde taşınmaz — buraya bir araçla gel.");
                return;
            }
            if (Mode != null && Mode.CurrentMode != ControlMode.OnFoot) { Toast(En ? "Step out to unload." : "Kolileri indirmek için araçtan in."); return; }
            _stage = Stage.Unload;
            UnloadBox();
        }

        private void UnloadBox()
        {
            if (_boxesUnloaded >= MovingBoxes) return;
            Vector3 door = _moveTo.FrontDoorWorldPosition;
            Vector3 right = Vector3.Cross(Vector3.up, (door - _moveFrom.FrontDoorWorldPosition).normalized);
            GameObject b = _boxes.Count > _boxesUnloaded ? _boxes[_boxesUnloaded] : null;
            if (b != null)
            {
                b.transform.position = door + right * (1.2f + _boxesUnloaded * 0.75f) + Vector3.up * 0.3f;
                b.SetActive(true);
            }
            _boxesUnloaded++;
            GameFeelAudio.PlayUiClick();
            if (_boxesUnloaded < MovingBoxes)
            {
                _stopTrigger.SetCustomPrompt($"📦 Koliyi indir ({_boxesUnloaded}/{MovingBoxes})", $"📦 Unload a box ({_boxesUnloaded}/{MovingBoxes})");
                return;
            }
            bool onTime = OnTime;
            int basePay = Mathf.Clamp(80 + Mathf.RoundToInt(_legDistance * 0.9f), 150, 320);
            if (onTime) basePay = Mathf.RoundToInt(basePay * 1.25f);
            PayJob(basePay, onTime ? "Nakliyat zamanında bitti!" : "Nakliyat tamamlandı.", onTime ? "Move finished on time!" : "Move complete.");
            if (SaveManager.Instance != null) SaveManager.Instance.Data.movingJobsDone++;
            foreach (GameObject box in _boxes) if (box != null) Destroy(box, 4f);
            _boxes.Clear();
            EndShift(summary: true);
        }

        // ================================================================= tick
        private void Update()
        {
            if (!_built || Active == Kind.None) return;

            MissionManager mm = MissionManager.Instance;
            if (mm != null && !mm.IsInFreeRoam)
            {
                EndShift(summary: false);
                Toast(En ? "Dispatch job cancelled — a story mission started." : "İş iptal edildi — hikâye görevi başladı.");
                return;
            }

            if (Active == Kind.Roadside)
            {
                if (_stage == Stage.Repairing) TickRepair();
                else if (_stage == Stage.Idle && _nextCallAt > 0f && Time.time >= _nextCallAt)
                {
                    _nextCallAt = -1f;
                    if (!SpawnBrokenCar()) _nextCallAt = Time.time + 8f;
                }
            }
            if (Active == Kind.Moving && _stage == Stage.Haul && !_arrivedByCar && Mode != null && Mode.IsDriving &&
                Vector3.Distance(PlayerPos, _targetPos) < 16f)
            {
                _arrivedByCar = true;
                Toast(En ? "🚚 Arrived! Step out and unload the boxes." : "🚚 Vardın! Araçtan in ve kolileri indir.");
            }

            if (Time.unscaledTime >= _nextHudRefresh)
            {
                _nextHudRefresh = Time.unscaledTime + 0.2f;
                RefreshHud();
            }
        }

        private void RefreshHud()
        {
            if (_hudText == null) return;
            string career = CareerSystem.Badge(CareerFor(Active));
            float left = _stageDeadline - Time.time;
            string timer = _stage == Stage.Deliver || _stage == Stage.GoToCar || _stage == Stage.Haul || _stage == Stage.Load
                ? (left > 0f ? $"⏱ {Mathf.CeilToInt(left)} sn" : (En ? "⏱ late" : "⏱ geç kaldın"))
                : "";
            if (En && timer.EndsWith(" sn")) timer = timer.Replace(" sn", " s");
            float dist = Vector3.Distance(PlayerPos, _targetPos);
            string line1, line2;
            switch (_stage)
            {
                case Stage.Deliver:
                    line1 = En ? $"📦 Parcel {_courierIndex + 1}/{_courierStops.Count} · {Mathf.RoundToInt(dist)} m" : $"📦 Paket {_courierIndex + 1}/{_courierStops.Count} · {Mathf.RoundToInt(dist)} m";
                    break;
                case Stage.GoToCar:
                    line1 = En ? $"🔧 {_brokenFaultEn} · {Mathf.RoundToInt(dist)} m" : $"🔧 {_brokenFaultTr} · {Mathf.RoundToInt(dist)} m";
                    break;
                case Stage.Repairing:
                    line1 = En ? $"🔧 Repairing {Mathf.RoundToInt(Mathf.Clamp01(_repairProgress) * 100f)}%" : $"🔧 Tamir %{Mathf.RoundToInt(Mathf.Clamp01(_repairProgress) * 100f)}";
                    break;
                case Stage.Load:
                    line1 = En ? $"🚚 Load boxes {_boxesLoaded}/{MovingBoxes} · {Mathf.RoundToInt(dist)} m" : $"🚚 Koli yükle {_boxesLoaded}/{MovingBoxes} · {Mathf.RoundToInt(dist)} m";
                    break;
                case Stage.Haul:
                    line1 = En ? $"🚚 Drive to new address · {Mathf.RoundToInt(dist)} m" : $"🚚 Yeni adrese sür · {Mathf.RoundToInt(dist)} m";
                    break;
                case Stage.Unload:
                    line1 = En ? $"🚚 Unload {_boxesUnloaded}/{MovingBoxes}" : $"🚚 Koli indir {_boxesUnloaded}/{MovingBoxes}";
                    break;
                default:
                    line1 = En ? "📞 Waiting for the next call…" : "📞 Sıradaki çağrı bekleniyor…";
                    break;
            }
            line2 = En ? $"{career} · shift {_runEarned} ₺" : $"{career} · vardiya {_runEarned} ₺";
            _hudText.text = string.IsNullOrEmpty(timer) ? $"{line1}\n{line2}" : $"{line1}  ·  {timer}\n{line2}";
        }
    }

    /// <summary>Keeps a world-space label facing the camera.</summary>
    public sealed class DispatchBillboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }
}
