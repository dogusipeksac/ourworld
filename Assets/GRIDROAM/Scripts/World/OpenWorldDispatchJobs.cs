using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Three open-world dispatch jobs, each started at its own kiosk (also listed on the phone's "Para Kazan" sheet):
    ///   • Moto Kurye (Sultan Kargo): parcels with weight/size &amp; fragile flag, delivery time windows, motorbike/car
    ///     crash damage to fragile parcels, and "customer not home" (leave at neighbour vs retry later).
    ///   • Yol Yardım (Petrol Yolu): 4 distinct call types (flat tyre, dead battery, out of fuel, tow needed) each
    ///     with its own procedure &amp; tool, plus diagnosis choice where wrong tools waste time.
    ///   • Nakliyat (Seyyid Kutup): standard/heavy/fragile cargo — heavy items need 2 trips or a hand dolly,
    ///     fragile items break if dropped/rushed/crashed, and customers leave a star rating.
    /// Pay flows through <see cref="CareerSystem.Pay"/> via <see cref="GigsProgression"/> (80–450 ₺ per-run cap).
    /// </summary>
    public sealed class OpenWorldDispatchJobs : MonoBehaviour
    {
        public enum Kind { None = 0, Courier = 1, Roadside = 2, Moving = 3 }

        private enum Stage { Idle, Deliver, NotHomeChoice, GoToCar, Diagnose, Repairing, Load, Haul, Unload }

        private sealed class Depot
        {
            public Kind Kind;
            public Vector3 Desired;
            public Vector3 Position;
            public InteractableTrigger Trigger;
            public SimulationHostNpc Host;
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
            (new Vector3(-91.5f, 0.05f, -150f), 180f), (new Vector3(-91.5f, 0.05f, 90f), 180f),
            (new Vector3(-91.5f, 0.05f, 140f), 180f), (new Vector3(-40f, 0.05f, -182.5f), 90f), (new Vector3(60f, 0.05f, -182.5f), 90f),
            (new Vector3(-50f, 0.05f, 180.5f), 270f),
            // Istanbul Side Roadside Breakdown Spots (Anadolu & Avrupa Yakası!)
            (new Vector3(-526f, 0.05f,  120f),   0f),
            (new Vector3(-526f, 0.05f, -110f), 180f),
            (new Vector3(-484f, 0.05f,  190f),   0f),
            (new Vector3(-784f, 0.05f,  110f),   0f),
            (new Vector3(-784f, 0.05f, -120f), 180f),
            (new Vector3(-835f, 0.05f,   88f),   0f),
            (new Vector3(-962f, 0.05f,  180f),   0f)
        };

        /// <summary>Branches away from the centre, so that work is never on the other side of the map.</summary>
        private static readonly (Kind kind, Vector3 pos)[] Branches =
        {
            (Kind.Courier, new Vector3(166f, 0.05f, 196f)), (Kind.Courier, new Vector3(-170f, 0.05f, -196f)),
            (Kind.Moving, new Vector3(-172f, 0.05f, 206f)), (Kind.Moving, new Vector3(20f, 0.05f, -194f)),
            (Kind.Roadside, new Vector3(-508f, 0.05f, 186f)), (Kind.Roadside, new Vector3(-816f, 0.05f, -180f)), (Kind.Roadside, new Vector3(-60f, 0.05f, -276f))
        };

        /// <summary>Every kiosk that stands somewhere, for the phone map.</summary>
        public static IEnumerable<(Kind kind, Vector3 pos)> Kiosks()
        {
            if (Instance == null) yield break;
            foreach (Depot d in Instance._depots) yield return (d.Kind, d.Position);
        }

        private const int CourierParcelsCount = 3;
        private const int MovingItemsCount = 3;
        private const float RepairRange = 3.6f;
        private const float StopRadius = 3.0f;

        public static OpenWorldDispatchJobs Instance { get; private set; }
        public static bool IsBusy => Instance != null && Instance.Active != Kind.None;

        public Kind Active { get; private set; } = Kind.None;

        // Public read-only telemetry & test hooks
        public int RunEarnedTl => _runEarned;
        public int LastCompletedRunEarnedTl => _lastRunEarned;
        public int RunCompletedCount => _runCount;
        public GigContractTier ActiveContractTier => _activeTier;
        public CourierParcel ActiveCourierParcel =>
            Active == Kind.Courier && _courierIndex >= 0 && _courierIndex < _courierParcels.Count ? _courierParcels[_courierIndex] : null;
        public bool IsAwaitingNotHomeChoice => Active == Kind.Courier && _stage == Stage.NotHomeChoice;
        public RoadsideCallType CurrentRoadsideCallType => _roadsideCallType;
        public bool IsAwaitingRoadsideDiagnosis => Active == Kind.Roadside && _stage == Stage.Diagnose;
        public int RoadsideWrongDiagnosisCount => _diagnosisWrongCount;
        public IReadOnlyList<MovingCargoItem> ActiveMovingItems => _movingItems;
        public float LastMovingCustomerStars => _lastMovingStars;
        public Vector3 CurrentTargetPosition => _targetPos;

        /// <summary>Optional test overrides (reset automatically after each job start).</summary>
        public bool ForceNotHomeOnNextCourier { get; set; }
        public bool ForceFragileOnNextCourier { get; set; }
        public RoadsideCallType? ForceNextRoadsideType { get; set; }
        public bool ForceHeavyAndFragileOnNextMove { get; set; }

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
        private GigContractTier _activeTier = GigContractTier.Standard;
        private float _stageStartedAt;
        private float _stageDeadline;
        private Vector3 _legFrom;
        private float _legDistance;
        private int _runEarned;
        private int _lastRunEarned;
        private int _runCount;
        private float _endConfirmUntil;

        // collision monitoring (vehicle & motorbike)
        private SedanVehicleController _hookedVehicle;
        private float _prevBikeSpeedKmh;
        private float _lastImpactAt = -10f;

        // courier
        private readonly List<CourierParcel> _courierParcels = new List<CourierParcel>(6);
        private int _courierIndex;
        private int _courierGoodDeliveries;
        private int _courierTotalDeliveries;

        // roadside
        private SedanVehicleController _brokenCar;
        private GameObject _hazardTriangle;
        private RoadsideCallType _roadsideCallType;
        private RoadsideCallDef _roadsideDef;
        private float _diagnoseIdleTimer;
        private int _diagnosisWrongCount;
        private bool _diagnosedAccurately;
        private float _repairDuration = 4.5f;
        private float _repairProgress;
        private float _nextCallAt = -1f;
        private int _lastSpot = -1;
        private float _nextSmokeAt;

        // moving
        private PaintableHouse _moveFrom, _moveTo;
        private readonly List<MovingCargoItem> _movingItems = new List<MovingCargoItem>(4);
        private int _movingLoadIdx, _movingUnloadIdx;
        private bool _arrivedByCar;
        private float _lastCargoActionAt = -10f;
        private float _lastMovingStars = 4.0f;

        // HUD + contextual action buttons
        private GameObject _hud;
        private Text _hudText;
        private string _lastHudText = string.Empty;
        private float _nextHudRefresh;
        private GameObject _choiceBar;
        private Button[] _choiceBtns;
        private Text[] _choiceBtnTexts;
        private Action[] _choiceActions;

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
            {
                // Several branches: the one the player stands at or is closest to.
                Vector3 me = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
                Depot best = null;
                foreach (Depot d in Instance._depots)
                    if (d.Kind == kind && (best == null || (d.Position - me).sqrMagnitude < (best.Position - me).sqrMagnitude)) best = d;
                if (best != null) return best.Position;
            }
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
            foreach ((Kind kind, Vector3 pos) in Branches)
                BuildDepot(kind, pos, kind == Kind.Courier ? "KARGO · KURYE" : kind == Kind.Roadside ? "YOL YARDIM" : "NAKLİYAT",
                    kind == Kind.Courier ? new Color(1.0f, 0.62f, 0.15f) : kind == Kind.Roadside ? new Color(0.95f, 0.85f, 0.20f) : new Color(0.40f, 0.80f, 0.45f));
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
            UnhookVehicleCollision();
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
                        if (c.bounds.size.x > 60f || c.bounds.size.z > 60f) continue;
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
            WorldKit.Dress(kiosk, "Prop_DispatchKiosk", 0.6f, WorldKit.AccentOf(signColor));
            GameObject board = new GameObject("Sign");
            board.transform.SetParent(kiosk.transform, false);
            Label(board.transform, pos + new Vector3(0f, 2.15f, -0.06f), sign, 0.05f, new Color(0.06f, 0.07f, 0.10f));
            TextMesh t2 = Label(board.transform, pos + new Vector3(0f, 2.15f, 0.06f), sign, 0.05f, new Color(0.06f, 0.07f, 0.10f));
            t2.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            InteractableTrigger trig = kiosk.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.TownCitizen, $"dispatch_{kind.ToString().ToLowerInvariant()}", "ui.btn.talk", 3.2f);

            (string hostName, CharacterArchetype arch, Color shirt, int seed, string greetTr, string greetEn) meta = kind switch
            {
                Kind.Courier => ("Barış Şef", CharacterArchetype.SportyYouth, new Color(0.92f, 0.44f, 0.12f), 1,
                    "Selam Deniz! Hazır paketler var, kurye vardiyasına çıkalım mı?",
                    "Hey Deniz! Fresh parcels are waiting — ready for a courier run?"),
                Kind.Roadside => ("Serkan Usta", CharacterArchetype.Worker, new Color(0.86f, 0.66f, 0.14f), 3,
                    "Kolay gelsin Deniz! Yolda kalan araç anonsları düşüyor, bakacak mısın?",
                    "Hey Deniz! Breakdown calls are coming in — want to take the shift?"),
                _ => ("Tarık Şef", CharacterArchetype.Worker, new Color(0.22f, 0.56f, 0.34f), 5,
                    "Selam Deniz! Bugün taşınacak ev eşyaları var, nakliyata var mısın?",
                    "Hey Deniz! Moving orders are lined up — want to join the crew?")
            };

            SimulationHostNpc host = SimulationHostNpc.Spawn(
                transform,
                $"DispatchHost_{kind}_{_depots.Count}",
                pos + new Vector3(0.88f, 0f, -0.25f),
                340f,
                meta.hostName,
                meta.arch,
                meta.shirt,
                new Color(0.13f, 0.15f, 0.20f),
                meta.seed + _depots.Count,
                meta.greetTr,
                meta.greetEn,
                snapToGround: true);

            _depots.Add(new Depot { Kind = kind, Desired = desired, Position = pos, Trigger = trig, Host = host, SignText = sign, SignColor = signColor });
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
            _stopTrigger.MovesAtRuntime = true;
            _stopTrigger.IsPriorityTarget = true;
            _marker.SetActive(false);
        }

        private void BuildHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_DispatchHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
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
            rt.anchoredPosition = new Vector2(0f, -124f);
            rt.sizeDelta = new Vector2(780f, 82f);
            Image bg = _hud.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(bg, OurWorldUiKit.PillSprite, new Color(0.05f, 0.08f, 0.13f, 0.90f));
            bg.raycastTarget = false;
            _hudText = OurWorldUiKit.CreateStretchText("Text", _hud.transform, "", 18, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _hudText.raycastTarget = false;
            _hudText.lineSpacing = 1.12f;

            // Contextual choice bar (Roadside diagnosis / Courier not-home / Moving dolly buy)
            _choiceBar = new GameObject("DispatchChoiceBar", typeof(RectTransform));
            _choiceBar.transform.SetParent(_hud.transform, false);
            RectTransform crt = (RectTransform)_choiceBar.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, -88f);
            crt.sizeDelta = new Vector2(880f, 54f);

            _choiceBtns = new Button[4];
            _choiceBtnTexts = new Text[4];
            _choiceActions = new Action[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                GameObject bGo = new GameObject("Choice" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                bGo.transform.SetParent(_choiceBar.transform, false);
                RectTransform brt = (RectTransform)bGo.transform;
                brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = new Vector2(-330f + i * 220f, 0f);
                brt.sizeDelta = new Vector2(210f, 48f);
                Image bImg = bGo.GetComponent<Image>();
                OurWorldUiKit.ApplyRounded(bImg, OurWorldUiKit.PillSprite, new Color(0.14f, 0.24f, 0.36f, 0.95f));
                Button btn = bGo.GetComponent<Button>();
                btn.targetGraphic = bImg;
                btn.onClick.AddListener(() => _choiceActions[idx]?.Invoke());
                Text bt = OurWorldUiKit.CreateStretchText("Lbl", bGo.transform, "", 15, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
                bt.raycastTarget = false;
                _choiceBtns[i] = btn;
                _choiceBtnTexts[i] = bt;
                bGo.SetActive(false);
            }
            _choiceBar.SetActive(false);
            _hud.SetActive(false);
        }

        private void HideChoices()
        {
            if (_choiceBar != null) _choiceBar.SetActive(false);
            if (_choiceBtns == null) return;
            for (int i = 0; i < _choiceBtns.Length; i++)
            {
                if (_choiceBtns[i] != null) _choiceBtns[i].gameObject.SetActive(false);
                _choiceActions[i] = null;
            }
        }

        private void ShowChoices(params (string label, Action action)[] options)
        {
            HideChoices();
            if (_choiceBar == null || options == null || options.Length == 0) return;
            if (EventSystem.current == null)
            {
                GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                DontDestroyOnLoad(es);
            }
            int n = Mathf.Min(options.Length, _choiceBtns.Length);
            float spacing = n <= 2 ? 300f : 218f;
            float width = n <= 2 ? 280f : 208f;
            float startX = -0.5f * (n - 1) * spacing;
            for (int i = 0; i < n; i++)
            {
                RectTransform brt = (RectTransform)_choiceBtns[i].transform;
                brt.anchoredPosition = new Vector2(startX + i * spacing, 0f);
                brt.sizeDelta = new Vector2(width, 48f);
                _choiceBtnTexts[i].text = options[i].label;
                _choiceActions[i] = options[i].action;
                _choiceBtns[i].gameObject.SetActive(true);
            }
            _choiceBar.SetActive(true);
        }

        private void RefreshPrompts()
        {
            foreach (Depot d in _depots)
            {
                if (d.Trigger == null) continue;
                string careerId = CareerFor(d.Kind);
                float rating = GigsProgression.GetRating(careerId); // level and contract are in the phone; the pill has two rows
                if (Active == d.Kind)
                {
                    string hostNm = d.Host != null ? d.Host.DisplayName : "Sorumlu";
                    d.Trigger.SetCustomPrompt($"💬 {hostNm} · Vardiyayı Yönet", $"💬 {hostNm} · Manage Shift");
                    continue;
                }
                switch (d.Kind)
                {
                    case Kind.Courier:
                        d.Trigger.SetCustomPrompt($"💬 Barış Şef ile konuş · Moto Kurye (★{rating:0.0})", $"💬 Talk to Barış · Moto Courier (★{rating:0.0})");
                        break;
                    case Kind.Roadside:
                        d.Trigger.SetCustomPrompt($"💬 Serkan Usta ile konuş · Yol Yardım (★{rating:0.0})", $"💬 Talk to Serkan · Roadside Assist (★{rating:0.0})");
                        break;
                    case Kind.Moving:
                        d.Trigger.SetCustomPrompt($"💬 Tarık Şef ile konuş · Nakliyat (★{rating:0.0})", $"💬 Talk to Tarık · Moving Job (★{rating:0.0})");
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
                if (Active != Kind.None && Active != d.Kind)
                {
                    Toast(En ? $"Finish your {CareerSystem.Name(CareerFor(Active))} shift first." : $"Önce {CareerSystem.Name(CareerFor(Active))} vardiyanı bitir.");
                    return;
                }
                OpenDepotConversation(d);
                return;
            }
        }

        private void OpenDepotConversation(Depot d)
        {
            string careerId = CareerFor(d.Kind);
            float rating = GigsProgression.GetRating(careerId);
            bool isActiveHere = Active == d.Kind;

            SimulationHostConversationSpec spec;
            switch (d.Kind)
            {
                case Kind.Courier:
                    spec = new SimulationHostConversationSpec
                    {
                        HostNpc = d.Host,
                        FallbackSpeaker = d.Trigger != null ? d.Trigger.transform : transform,
                        NpcName = "Barış Şef",
                        RoleTr = "Vardiya Amiri  ·  Sultan Kargo & Moto Kurye",
                        RoleEn = "Dispatch Supervisor  ·  Sultan Moto Courier",
                        BadgeTr = $"80–450 ₺  ·  ★{rating:0.0}",
                        BadgeEn = $"80–450 ₺  ·  ★{rating:0.0}",
                        AccentColor = new Color(1.0f, 0.62f, 0.15f, 1f),
                        IsCurrentlyActive = isActiveHere,
                        GreetingTr = "Hoş geldin Deniz! Tezgâhta sıcak teslimat paketleri bekliyor. Kurye vardiyasına çıkmak ister misin?",
                        GreetingEn = "Welcome, Deniz! We've got express parcels waiting on the rack. Ready to ride a courier route?",
                        WantStartChoiceTr = "1. Barış Şef, kurye işine başlamak istiyorum",
                        WantStartChoiceEn = "1. I'd like to start a moto courier shift",
                        PlayerWantStartLineTr = "Merhaba Barış Şef, kurye işine başlamak istiyorum. Kısaca ne yapmam lazım?",
                        PlayerWantStartLineEn = "Hi Barış, I want to start the courier job. What's the plan?",
                        BriefingTr = "Sana 3 paketlik bir teslimat rotası veriyorum. Haritadaki mavi işaretli adreslere süre dolmadan ulaş ve paketi teslim et. Kırılacak paketlerde kaza yapmamaya dikkat et; alıcı evde yoksa komşuya bırakma veya tekrar deneme kararını kapıda verirsin!",
                        BriefingEn = "I'll assign you a 3-parcel route. Ride to each blue waypoint before the timer runs out. Avoid crashes when carrying fragile parcels — and if a customer isn't home, choose whether to leave it with a neighbor!",
                        ConfirmStartChoiceTr = "1. Anlaştık, paketleri ver çıkayım! ▶",
                        ConfirmStartChoiceEn = "1. Got it, hand me the parcels! ▶",
                        StartSendOffTr = "Yolun açık olsun Deniz, paketleri sağlam ulaştır!",
                        StartSendOffEn = "Ride safe Deniz, deliver them in one piece!",
                        TipReplyTr = "Motor veya araçla sert çarpmalardan kaçınırsan kırılacak paket bonusu tam yatar ve yıldız puanın hızla yükselir!",
                        TipReplyEn = "Avoid hard collisions to keep your fragile parcel bonus intact and boost your courier rating!",
                        ActiveGreetingTr = $"Kurye rotan devam ediyor Deniz (Bu tur kazanç: {_runEarned} ₺). Paketi tamamlayacak mısın, yoksa vardiyayı kapatıyor muyuz?",
                        ActiveGreetingEn = $"Your courier route is active, Deniz (Earned this run: {_runEarned} ₺). Finishing up or ending your shift?",
                        EndActiveChoiceTr = "1. Kurye vardiyasını bitirmek istiyorum",
                        EndActiveChoiceEn = "1. I'd like to end my courier shift",
                        OnStartConfirmed = () => TryStart(Kind.Courier),
                        OnEndActive = () => EndShift(summary: true)
                    };
                    break;

                case Kind.Roadside:
                    spec = new SimulationHostConversationSpec
                    {
                        HostNpc = d.Host,
                        FallbackSpeaker = d.Trigger != null ? d.Trigger.transform : transform,
                        NpcName = "Serkan Usta",
                        RoleTr = "Operasyon Sorumlusu  ·  Acil Yol Yardım",
                        RoleEn = "Operations Lead  ·  Roadside Assistance",
                        BadgeTr = $"100–450 ₺  ·  ★{rating:0.0}",
                        BadgeEn = $"100–450 ₺  ·  ★{rating:0.0}",
                        AccentColor = new Color(0.95f, 0.80f, 0.20f, 1f),
                        IsCurrentlyActive = isActiveHere,
                        GreetingTr = "Selam Deniz! Telsizden yolda kalan sürücülerin çağrıları geliyor. Yol yardım vardiyasına geçmek ister misin?",
                        GreetingEn = "Hey Deniz! Stranded drivers are calling in on the radio. Want to take the roadside assistance shift?",
                        WantStartChoiceTr = "1. Serkan Usta, yol yardım işine başlamak istiyorum",
                        WantStartChoiceEn = "1. I'd like to start the roadside assistance job",
                        PlayerWantStartLineTr = "Serkan Usta merhaba, yol yardım vardiyasına başlamak istiyorum. Ne yapmam gerekiyor?",
                        PlayerWantStartLineEn = "Hi Serkan, I'd like to work roadside assistance. How does it go?",
                        BriefingTr = "Çağrı gelince haritadaki arızalı aracın yanına git. Önce aracın belirtilerine bakıp doğru teşhisi seç (patlak lastik, bitik akü, yakıt bitmesi veya ağır arıza/çekici), sonra doğru ekipmanla müdahale edip sürücüyü yola döndür!",
                        BriefingEn = "Head to the stranded car marked on your map. Inspect the symptoms first to pick the right diagnosis — flat tyre, dead battery, out of fuel, or tow needed — then repair it to get them moving!",
                        ConfirmStartChoiceTr = "1. Tamamdır usta, telsizi aç başlayalım! ▶",
                        ConfirmStartChoiceEn = "1. Ready, turn on the dispatch radio! ▶",
                        StartSendOffTr = "İlk arıza anonsunu gönderiyorum Deniz, kolay gelsin!",
                        StartSendOffEn = "Sending your first breakdown call now, good luck Deniz!",
                        TipReplyTr = "Arızayı ilk seferde doğru teşhis edersen zaman kaybetmezsin ve sürücü tam ücret + yüksek puan verir!",
                        TipReplyEn = "Diagnosing the fault right on the first try saves time and earns full bonus pay!",
                        ActiveGreetingTr = $"Yol yardım telsizi açık Deniz (Bu vardiya kazanç: {_runEarned} ₺). Devam mı, yoksa vardiyayı kapatalım mı?",
                        ActiveGreetingEn = $"Roadside radio is live, Deniz (Earned: {_runEarned} ₺). Keep taking calls or wrap up?",
                        EndActiveChoiceTr = "1. Yol yardım vardiyasını bitirmek istiyorum",
                        EndActiveChoiceEn = "1. End my roadside assistance shift",
                        OnStartConfirmed = () => TryStart(Kind.Roadside),
                        OnEndActive = () => EndShift(summary: true)
                    };
                    break;

                default:
                    spec = new SimulationHostConversationSpec
                    {
                        HostNpc = d.Host,
                        FallbackSpeaker = d.Trigger != null ? d.Trigger.transform : transform,
                        NpcName = "Tarık Şef",
                        RoleTr = "Ekip Şefi  ·  Şehir İçi Nakliyat",
                        RoleEn = "Crew Chief  ·  City Moving & Hauling",
                        BadgeTr = $"120–450 ₺  ·  ★{rating:0.0}",
                        BadgeEn = $"120–450 ₺  ·  ★{rating:0.0}",
                        AccentColor = new Color(0.40f, 0.82f, 0.48f, 1f),
                        IsCurrentlyActive = isActiveHere,
                        GreetingTr = "Hoş geldin Deniz! Mahallede ev taşıyan müşterilerimiz var, sağlam bir nakliyeciye ihtiyacım var. Var mısın?",
                        GreetingEn = "Welcome, Deniz! Neighbors are moving house today and I need a reliable mover. Are you in?",
                        WantStartChoiceTr = "1. Tarık Şef, nakliyat işine başlamak istiyorum",
                        WantStartChoiceEn = "1. I'd like to start the moving job",
                        PlayerWantStartLineTr = "Merhaba Tarık Şef, nakliyat işine başlamak istiyorum. Kısaca anlatır mısın?",
                        PlayerWantStartLineEn = "Hi Tarık, I want to start the moving job. What do I need to do?",
                        BriefingTr = "Önce müşterinin evine gidip eşyaları aracına yükle, ardından yeni evin önüne sürüp tek tek indir. Ağır eşyalarda el arabası çok işine yarar; kırılacak kolileri sarsmadan ve çarpmadan taşırsan müşteri 5 yıldız verir!",
                        BriefingEn = "Drive to the pickup house to load the cargo, haul it smoothly to the new home, and unload each item. Use a hand dolly for heavy pieces and drive gently with fragile boxes for a 5-star payout!",
                        ConfirmStartChoiceTr = "1. Anlaştık şef, adresi ver başlayalım! ▶",
                        ConfirmStartChoiceEn = "1. Got it Chief, send me the pickup address! ▶",
                        StartSendOffTr = "Adresi haritana işaretledim Deniz, beline kuvvet!",
                        StartSendOffEn = "Pinned the pickup house on your map — good luck Deniz!",
                        TipReplyTr = "Yolda sert fren ve kazadan kaçın; eşyalar çiziksiz ulaşırsa hem yıldızın hem kazancın tavan yapar!",
                        TipReplyEn = "Brake smoothly and avoid bumps on the haul — undamaged furniture pays top money!",
                        ActiveGreetingTr = $"Nakliyat mesaisi sürüyor Deniz (Bu vardiya kazanç: {_runEarned} ₺). Taşımaya devam mı, yoksa bitirelim mi?",
                        ActiveGreetingEn = $"Moving shift is underway, Deniz (Earned: {_runEarned} ₺). Keep hauling or call it a day?",
                        EndActiveChoiceTr = "1. Nakliyat vardiyasını bitirmek istiyorum",
                        EndActiveChoiceEn = "1. End my moving shift",
                        OnStartConfirmed = () => TryStart(Kind.Moving),
                        OnEndActive = () => EndShift(summary: true)
                    };
                    break;
            }

            SimulationHostDialoguePanel.OpenConversation(spec);
        }

        private static void Toast(string msg) => PlayerModeController.Instance?.RaiseStatusMessage(msg);

        public bool TryStart(Kind kind)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || Active != Kind.None) return false;
            if (OpenWorldMissionGate.OtherShiftActive(OpenWorldMissionGate.Shift.Dispatch)) return false;
            if (!OpenWorldMissionGate.AllowJobStart("dispatch_" + kind)) return false;

            _runEarned = 0;
            _runCount = 0;
            _activeTier = GigsProgression.GetUnlockedContractTier(CareerFor(kind));
            HideChoices();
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
            bool midTask = (Active == Kind.Courier && _courierIndex < _courierParcels.Count) ||
                           (Active == Kind.Moving && _movingLoadIdx > 0) ||
                           (Active == Kind.Roadside && (_stage == Stage.Repairing || _stage == Stage.Diagnose));
            if (midTask && Time.time > _endConfirmUntil)
            {
                _endConfirmUntil = Time.time + 6f;
                Toast(En ? "A job is still in progress — its pay will be lost. Press again to end anyway."
                         : "Elinde yarım iş var — ücreti yanar. Yine de bitirmek için tekrar bas.");
                return;
            }
            EndShift(summary: true);
        }

        /// <summary>Ends the active dispatch job (used by kiosks, mission start and playtest bots).</summary>
        public void EndShift(bool summary)
        {
            if (Active == Kind.None) return;
            Kind was = Active;
            _lastRunEarned = _runEarned;
            Active = Kind.None;
            _stage = Stage.Idle;
            UnhookVehicleCollision();
            HideChoices();
            ClearTarget();
            if (_brokenCar != null)
            {
                _brokenCar.gameObject.SetActive(false);
                Destroy(_brokenCar.gameObject);
            }
            _brokenCar = null;
            if (_hazardTriangle != null)
            {
                _hazardTriangle.SetActive(false);
                Destroy(_hazardTriangle);
            }
            _hazardTriangle = null;
            for (int i = 0; i < _movingItems.Count; i++)
                if (_movingItems[i].Visual != null) Destroy(_movingItems[i].Visual);
            _movingItems.Clear();
            _courierParcels.Clear();
            _nextCallAt = -1f;
            _hud.SetActive(false);
            RefreshPrompts();
            PlayerModeController.Instance?.RefreshInteractablesCache();
            if (!summary) return;
            if (_runCount > 0) GameFeelAudio.PlayMilestoneFanfare();
            string careerId = CareerFor(was);
            string name = CareerSystem.Name(careerId);
            float rating = GigsProgression.GetRating(careerId);
            Toast(En ? $"✅ {name} shift over · {_runCount} done · {_runEarned} ₺ · ★{rating:0.0} · {CareerSystem.Badge(careerId)}"
                     : $"✅ {name} vardiyası bitti · {_runCount} iş · {_runEarned} ₺ · ★{rating:0.0} · {CareerSystem.Badge(careerId)}");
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

        private int PayDispatch(int desiredTl, string reasonTr, string reasonEn, bool enforceFloor, bool countsAsJob = true)
        {
            string careerId = CareerFor(Active);
            GigsProgression.RegisterDailyActivity();
            float mult = GigsProgression.GetRatingPayMultiplier(careerId)
                       * GigsProgression.GetDailyStreakMultiplier()
                       * GigsProgression.GetContractPayMultiplier(_activeTier);
            int scaled = Mathf.RoundToInt(desiredTl * mult);
            int paid = GigsProgression.PayCappedViaCareer(careerId, scaled, _runEarned, enforceFloor, countsAsJob);
            _runEarned += paid;
            if (countsAsJob) _runCount++;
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
                case Stage.NotHomeChoice:
                    Toast(En ? "Customer not home — choose Leave at Neighbour or Retry Later." : "Müşteri evde yok — Komşuya Bırak veya Sonra Tekrar Dene seç.");
                    break;
                case Stage.GoToCar: BeginDiagnose(); break;
                case Stage.Diagnose:
                    Toast(En ? "Pick the right tool/procedure on the HUD (keys 1-4)." : "HUD üzerinden doğru arıza/aleti seç (1-4 tuşları).");
                    break;
                case Stage.Repairing:
                    Toast(En ? "Repair in progress — stay next to the car." : "Tamir sürüyor — aracın yanında kal.");
                    break;
                case Stage.Load: LoadBox(); break;
                case Stage.Haul: TryArriveWithBoxes(); break;
                case Stage.Unload: UnloadBox(); break;
            }
        }

        // ================================================================= COLLISION HOOKS (COURIER & MOVING)
        private void EnsureVehicleCollisionHook()
        {
            SedanVehicleController cur = Mode != null ? Mode.CurrentVehicle : null;
            if (cur == _hookedVehicle) return;
            UnhookVehicleCollision();
            _hookedVehicle = cur;
            if (_hookedVehicle != null) _hookedVehicle.OnCollisionImpulse += HandleVehicleImpulse;
        }

        private void UnhookVehicleCollision()
        {
            if (_hookedVehicle != null) _hookedVehicle.OnCollisionImpulse -= HandleVehicleImpulse;
            _hookedVehicle = null;
        }

        private void HandleVehicleImpulse(SedanVehicleController car, float impulse)
        {
            if (impulse < 320f || Time.time - _lastImpactAt < 1.2f) return;
            _lastImpactAt = Time.time;
            float sev = Mathf.Clamp01((impulse - 250f) / 1400f);
            if (Active == Kind.Courier && _stage == Stage.Deliver) ReportCourierImpact(sev);
            else if (Active == Kind.Moving && _stage == Stage.Haul) ReportMovingImpact(sev);
        }

        private void MonitorMotorbikeCrash()
        {
            BicycleController bike = Mode != null ? Mode.CurrentBicycle : null;
            if (bike == null) { _prevBikeSpeedKmh = 0f; return; }
            float kmh = bike.SpeedKmh;
            float drop = _prevBikeSpeedKmh - kmh;
            _prevBikeSpeedKmh = kmh;
            if (drop >= 14f && Time.time - _lastImpactAt >= 1.2f)
            {
                _lastImpactAt = Time.time;
                float sev = Mathf.Clamp01(drop / 38f);
                if (Active == Kind.Courier && _stage == Stage.Deliver) ReportCourierImpact(sev);
            }
        }

        // ================================================================= COURIER
        private bool StartCourier()
        {
            List<PaintableHouse> all = Houses();
            Vector3 depot = DepotPosition(Kind.Courier);
            all.RemoveAll(h => Vector3.Distance(h.FrontDoorWorldPosition, depot) < 30f || Vector3.Distance(h.FrontDoorWorldPosition, depot) > 260f);
            if (all.Count < CourierParcelsCount) return false;

            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool allowNotHome = ForceNotHomeOnNextCourier || (d != null && d.courierParcelsDelivered >= 3);
            bool notHomeAssigned = false;

            _courierParcels.Clear();
            _courierGoodDeliveries = 0;
            _courierTotalDeliveries = 0;
            Vector3 cur = depot;
            for (int i = 0; i < CourierParcelsCount; i++)
            {
                all.Sort((a, b) => Vector3.Distance(a.FrontDoorWorldPosition, cur).CompareTo(Vector3.Distance(b.FrontDoorWorldPosition, cur)));
                int pickFrom = Mathf.Min(5, all.Count);
                PaintableHouse h = null;
                for (int tries = 0; tries < 8 && h == null; tries++)
                {
                    PaintableHouse c = all[UnityEngine.Random.Range(0, pickFrom)];
                    if (Vector3.Distance(c.FrontDoorWorldPosition, cur) >= 18f) h = c;
                }
                if (h == null) h = all[0];
                float legDist = Vector3.Distance(cur, h.FrontDoorWorldPosition);
                CourierParcel p = GigsDispatchModels.CreateParcel(h, _activeTier, allowNotHome && !notHomeAssigned, legDist);
                if (i == 0 && ForceFragileOnNextCourier) p.IsFragile = true;
                if (i == 1 && ForceNotHomeOnNextCourier) { p.CustomerNotHome = true; notHomeAssigned = true; }
                else if (p.CustomerNotHome) notHomeAssigned = true;

                _courierParcels.Add(p);
                all.Remove(h);
                cur = h.FrontDoorWorldPosition;
                if (all.Count == 0) break;
            }
            ForceNotHomeOnNextCourier = false;
            ForceFragileOnNextCourier = false;

            _courierIndex = 0;
            NextCourierStop(DepotPosition(Kind.Courier));
            string tierName = GigsProgression.ContractTierName(_activeTier);
            Toast(En ? $"📦 {tierName}: {_courierParcels.Count} parcels loaded! Watch fragile items & delivery windows."
                     : $"📦 {tierName}: {_courierParcels.Count} paket yüklendi! Kırılgan paketlere ve teslimat süresine dikkat.");
            return _courierParcels.Count > 0;
        }

        private void NextCourierStop(Vector3 from)
        {
            HideChoices();
            CourierParcel p = _courierParcels[_courierIndex];
            Vector3 door = p.House.FrontDoorWorldPosition;
            BeginLeg(Stage.Deliver, from, door, 0.16f, Mathf.Max(28f, p.TimeWindowSec - _legDistance * 0.16f));
            _stageDeadline = Time.time + p.TimeWindowSec;
            string frag = p.IsFragile ? (En ? " [FRAGILE]" : " [KIRILGAN]") : "";
            string retry = p.WasDeferredRetry ? (En ? " (Retry)" : " (Tekrar)") : "";
            SetTarget(door,
                $"📦 Paket {_courierIndex + 1}/{_courierParcels.Count}{frag}{retry}",
                $"📦 Parcel {_courierIndex + 1}/{_courierParcels.Count}{frag}{retry}",
                $"📦 Teslim et: {p.ContentsTr} ({p.WeightKg:0.0} kg)",
                $"📦 Deliver: {p.ContentsEn} ({p.WeightKg:0.0} kg)", interactable: true);
        }

        /// <summary>Damages fragile parcels currently being carried (triggered by motorbike/car crashes or tests).</summary>
        public bool ReportCourierImpact(float severity01)
        {
            if (Active != Kind.Courier || _courierIndex < 0 || _courierIndex >= _courierParcels.Count) return false;
            CourierParcel p = _courierParcels[_courierIndex];
            if (!p.IsFragile || p.IsBroken) return false;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            float protect = (d != null && d.hasCourierThermalBox) ? 0.60f : 1.0f;
            float dmg = Mathf.Clamp(22f + Mathf.Clamp01(severity01) * 48f, 20f, 70f) * protect;
            p.Integrity = Mathf.Max(0f, p.Integrity - dmg);
            GameFeelAudio.SpawnBurst(PlayerPos + Vector3.up * 1.1f, new Color(0.95f, 0.3f, 0.25f), 10, 0.5f);
            Toast(p.IsBroken
                ? (En ? $"💥 Crash shattered fragile parcel ({p.ContentsEn})!" : $"💥 Kaza kırılgan paketi ({p.ContentsTr}) kırdı!")
                : (En ? $"⚠️ Impact damaged fragile parcel! Integrity {Mathf.RoundToInt(p.Integrity)}%." : $"⚠️ Darbe kırılgan pakete zarar verdi! Sağlamlık %{Mathf.RoundToInt(p.Integrity)}."));
            return true;
        }

        private void DeliverParcel()
        {
            if (_courierIndex >= _courierParcels.Count) return;
            CourierParcel p = _courierParcels[_courierIndex];

            if (p.CustomerNotHome)
            {
                _stage = Stage.NotHomeChoice;
                Toast(En ? $"🚪 Customer not home for {p.ContentsEn}! Leave at neighbour (80%) or retry later (+15%)?"
                         : $"🚪 {p.ContentsTr} için müşteri evde yok! Komşuya mı bırakalım (%80) yoksa sonra tekrar mı deneyelim (+%15)?");
                ShowChoices(
                    (En ? "1. Leave at Neighbour (80%)" : "1. Komşuya Bırak (%80)", () => ResolveCourierNotHome(true, out _)),
                    (En ? "2. Retry Later (+15%)" : "2. Sonra Tekrar Dene (+%15)", () => ResolveCourierNotHome(false, out _))
                );
                return;
            }

            CompleteParcelDelivery(p, leftAtNeighbour: false);
        }

        public bool ResolveCourierNotHome(bool leaveAtNeighbour, out string feedback)
        {
            if (Active != Kind.Courier || _stage != Stage.NotHomeChoice || _courierIndex >= _courierParcels.Count)
            {
                feedback = En ? "No not-home parcel awaiting decision." : "Bekleyen evde-yok paketi yok.";
                return false;
            }
            CourierParcel p = _courierParcels[_courierIndex];
            HideChoices();
            if (SaveManager.Instance != null) SaveManager.Instance.Data.courierNotHomeResolved++;

            if (leaveAtNeighbour)
            {
                p.CustomerNotHome = false;
                p.DeliveredToNeighbour = true;
                feedback = En ? "Left parcel safely with the neighbour." : "Paket güvenle komşuya bırakıldı.";
                CompleteParcelDelivery(p, leftAtNeighbour: true);
                return true;
            }

            // Retry later: defer to end of route; customer will be home on second attempt
            p.CustomerNotHome = false;
            p.WasDeferredRetry = true;
            _courierParcels.Add(p);
            Vector3 from = _targetPos;
            _courierIndex++;
            feedback = En ? "Deferred parcel — customer will be home later (+15% bonus)." : "Paket ertelendi — müşteri dönüşte evde olacak (+%15 bonus).";
            Toast(feedback);
            NextCourierStop(from);
            return true;
        }

        private void CompleteParcelDelivery(CourierParcel p, bool leftAtNeighbour)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool onTime = OnTime;
            int weightBonus = Mathf.RoundToInt(p.WeightKg * 2.2f) + (int)p.Size * 8;
            int basePay = Mathf.Clamp(34 + Mathf.RoundToInt(_legDistance * 0.30f) + weightBonus, 40, 125);
            if (p.IsFragile && !p.IsDamaged && !p.IsBroken) basePay = Mathf.RoundToInt(basePay * 1.28f);
            if (onTime) basePay = Mathf.RoundToInt(basePay * 1.25f);
            else basePay = Mathf.RoundToInt(basePay * 0.78f);
            if (leftAtNeighbour) basePay = Mathf.RoundToInt(basePay * 0.80f);
            if (p.WasDeferredRetry) basePay = Mathf.RoundToInt(basePay * 1.15f);

            _courierTotalDeliveries++;
            if (p.IsBroken)
            {
                basePay = 0;
                Toast(En ? $"💔 {p.ContentsEn} arrived broken — 0 ₺ paid & rating dropped!" : $"💔 {p.ContentsTr} kırık ulaştı — 0 ₺ ödeme ve puan düştü!");
            }
            else
            {
                if (p.IsDamaged) basePay = Mathf.RoundToInt(basePay * 0.60f);
                else if (onTime) _courierGoodDeliveries++;

                if (p.IsFragile && !p.IsDamaged && d != null) d.courierFragileDelivered++;
                GameFeelAudio.SpawnBurst(_targetPos + Vector3.up * 1.2f, new Color(1f, 0.7f, 0.2f), 12, 0.7f);
                string rTr = p.IsDamaged ? "Paket hasarlı teslim edildi" : (leftAtNeighbour ? "Komşuya teslim edildi" : (onTime ? "Zamanında teslim!" : "Paket teslim edildi"));
                string rEn = p.IsDamaged ? "Delivered damaged" : (leftAtNeighbour ? "Left at neighbour" : (onTime ? "Delivered on time!" : "Parcel delivered"));
                PayDispatch(basePay, rTr, rEn, enforceFloor: false, countsAsJob: true);
            }

            if (d != null) d.courierParcelsDelivered++;

            Vector3 from = _targetPos;
            _courierIndex++;
            if (_courierIndex < _courierParcels.Count)
            {
                NextCourierStop(from);
                return;
            }

            float routeQ = _courierTotalDeliveries > 0 ? Mathf.Clamp01(_courierGoodDeliveries / (float)_courierTotalDeliveries) : 0.5f;
            float newRating = GigsProgression.UpdateRating(CareerSystem.Courier, routeQ);
            int bonus = PayDispatch(30, "Tur bonusu!", "Route bonus!", enforceFloor: _runEarned > 0, countsAsJob: false);
            _stage = Stage.Idle;
            ClearTarget();
            Toast(En ? $"🏁 Courier route done! +{bonus} ₺ bonus · Total {_runEarned} ₺ · ★{newRating:0.0}"
                     : $"🏁 Kurye turu tamam! +{bonus} ₺ bonus · Toplam {_runEarned} ₺ · ★{newRating:0.0}");
            EndShift(summary: true);
        }

        // ================================================================= ROADSIDE
        private bool StartRoadside()
        {
            if (AmbientTrafficManager.Instance == null || AmbientTrafficManager.Instance.DrivableCarPrefab == null) return false;
            Toast(En ? "🔧 Roadside shift started! Drive to the breakdown, diagnose the fault, and use the right tool."
                     : "🔧 Yol yardım vardiyası başladı! Arızalı araca git, teşhis koy ve doğru aletle tamir et.");
            return SpawnBrokenCar();
        }

        private static bool IsFlatGroundRoad(Vector3 pos)
        {
            return Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 9f, ~0, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.95f
                && Mathf.Abs(hit.point.y) <= 0.6f;
        }

        private bool SpawnBrokenCar()
        {
            GameObject prefab = AmbientTrafficManager.Instance != null ? AmbientTrafficManager.Instance.DrivableCarPrefab : null;
            if (prefab == null) return false;
            Vector3 player = PlayerPos;
            var candidates = new List<int>();
            for (int i = 0; i < RoadsideSpots.Length; i++)
            {
                float d = Vector3.Distance(player, RoadsideSpots[i].pos);
                if (i != _lastSpot && d > 45f && d < 320f && IsFlatGroundRoad(RoadsideSpots[i].pos)) candidates.Add(i);
            }
            if (candidates.Count == 0)
            {
                for (int i = 0; i < RoadsideSpots.Length; i++)
                    if (i != _lastSpot && IsFlatGroundRoad(RoadsideSpots[i].pos)) candidates.Add(i);
            }
            if (candidates.Count == 0) for (int i = 0; i < RoadsideSpots.Length; i++) if (i != _lastSpot) candidates.Add(i);
            int spot = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            _lastSpot = spot;

            Quaternion rot = Quaternion.Euler(0f, RoadsideSpots[spot].yaw, 0f);
            Vector3 clear = SedanVehicleController.FindClearSpot(null, RoadsideSpots[spot].pos, rot);
            GameObject go = Instantiate(prefab, clear, rot);
            go.name = "RoadsideBrokenCar";
            go.SetActive(true);
            SedanVehicleController car = go.GetComponent<SedanVehicleController>();
            if (car == null) { Destroy(go); return false; }
            car.TeleportAndReset(clear, rot);
            car.SetFuel(0.25f);
            InteractableTrigger carTrig = go.GetComponent<InteractableTrigger>();
            if (carTrig != null) Destroy(carTrig);
            _brokenCar = car;

            if (ForceNextRoadsideType.HasValue)
            {
                _roadsideCallType = ForceNextRoadsideType.Value;
                ForceNextRoadsideType = null;
            }
            else
            {
                _roadsideCallType = (RoadsideCallType)UnityEngine.Random.Range(0, GigsDispatchModels.RoadsideDefs.Length);
            }
            _roadsideDef = GigsDispatchModels.GetRoadsideDef(_roadsideCallType);
            _diagnosisWrongCount = 0;
            _diagnosedAccurately = false;
            _diagnoseIdleTimer = 0f;

            if (_hazardTriangle != null) Destroy(_hazardTriangle);
            _hazardTriangle = Prim(PrimitiveType.Cube, "HazardTriangle", transform, clear - go.transform.forward * 4.5f + Vector3.up * 0.3f,
                new Vector3(0.6f, 0.55f, 0.06f), _hazardMat, collider: false);
            _hazardTriangle.transform.rotation = rot * Quaternion.Euler(0f, 0f, 45f);

            Vector3 side = clear + go.transform.right * 1.6f;
            BeginLeg(Stage.GoToCar, player, side, 0.14f, 44f);
            _repairProgress = 0f;
            SetTarget(side, $"🔧 {_roadsideDef.TitleTr}", $"🔧 {_roadsideDef.TitleEn}",
                $"🔧 Aracı incele & teşhis et", $"🔧 Inspect & diagnose vehicle", interactable: true);
            RealWorldDetailsSystem.PlayCarAlarmChirp(clear, highTone: true);
            Toast(En ? $"📞 Roadside call ({Mathf.RoundToInt(_legDistance)} m): \"{_roadsideDef.SymptomEn}\""
                     : $"📞 Yol yardım çağrısı ({Mathf.RoundToInt(_legDistance)} m): \"{_roadsideDef.SymptomTr}\"");
            return true;
        }

        private void BeginDiagnose()
        {
            PlayerModeController mode = Mode;
            if (mode == null) return;
            if (mode.CurrentMode != ControlMode.OnFoot)
            {
                Toast(En ? "Step out of the vehicle to inspect the car." : "Araca bakmak için önce araçtan in.");
                return;
            }
            _stage = Stage.Diagnose;
            _diagnoseIdleTimer = 0f;
            _stopTrigger.SetCustomPrompt("🔧 Teşhis seç (HUD 1-4)", "🔧 Pick diagnosis (HUD 1-4)");
            Toast(En ? $"🔍 Symptom: {_roadsideDef.SymptomEn} Pick the right tool (1-4)!"
                     : $"🔍 Belirti: {_roadsideDef.SymptomTr} Doğru aleti seç (1-4)!");
            ShowChoices(
                (En ? "1. Jack & Spare" : "1. Kriko & Stepne", () => TryDiagnoseRoadside(RoadsideCallType.FlatTyre, out _)),
                (En ? "2. Jumper Cables" : "2. Takviye Kablosu", () => TryDiagnoseRoadside(RoadsideCallType.DeadBattery, out _)),
                (En ? "3. Fuel Jerrycan" : "3. Yedek Bidon", () => TryDiagnoseRoadside(RoadsideCallType.OutOfFuel, out _)),
                (En ? "4. Tow Hook" : "4. Çekici Kancası", () => TryDiagnoseRoadside(RoadsideCallType.TowNeeded, out _))
            );
        }

        public bool TryDiagnoseRoadside(RoadsideCallType chosen, out string feedback)
        {
            if (Active != Kind.Roadside || _stage != Stage.Diagnose)
            {
                feedback = En ? "No breakdown awaiting diagnosis." : "Teşhis bekleyen araç yok.";
                return false;
            }
            if (chosen != _roadsideCallType)
            {
                _diagnosisWrongCount++;
                _stageDeadline -= 4.0f;
                if (SaveManager.Instance != null) SaveManager.Instance.Data.roadsideWrongDiagnoses++;
                RoadsideCallDef wrongDef = GigsDispatchModels.GetRoadsideDef(chosen);
                feedback = En
                    ? $"❌ Wrong tool ({wrongDef.ToolEn})! Wasted 4s — check the symptom again."
                    : $"❌ Yanlış alet ({wrongDef.ToolTr})! 4 sn boşa gitti — belirtiye tekrar bak.";
                Toast(feedback);
                return false;
            }

            _diagnosedAccurately = _diagnosisWrongCount == 0;
            StartRoadsideRepair(_roadsideDef.BaseRepairSeconds);
            feedback = En
                ? $"✓ Correct diagnosis ({_roadsideDef.ToolEn})! {_roadsideDef.StepEn}"
                : $"✓ Doğru teşhis ({_roadsideDef.ToolTr})! {_roadsideDef.StepTr}";
            Toast(feedback);
            return true;
        }

        private void StartRoadsideRepair(float durationSec)
        {
            HideChoices();
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            float proMult = (d != null && d.hasRoadsideProKit) ? 0.78f : 1.0f;
            _repairDuration = Mathf.Max(2.2f, durationSec * proMult);
            _repairProgress = 0f;
            _stage = Stage.Repairing;
            _stopTrigger.SetCustomPrompt($"🔧 {_roadsideDef.ToolTr}…", $"🔧 {_roadsideDef.ToolEn}…");
        }

        private void TickDiagnose()
        {
            if (_brokenCar == null) { EndShift(summary: true); return; }
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) TryDiagnoseRoadside(RoadsideCallType.FlatTyre, out _);
                else if (kb.digit2Key.wasPressedThisFrame) TryDiagnoseRoadside(RoadsideCallType.DeadBattery, out _);
                else if (kb.digit3Key.wasPressedThisFrame) TryDiagnoseRoadside(RoadsideCallType.OutOfFuel, out _);
                else if (kb.digit4Key.wasPressedThisFrame) TryDiagnoseRoadside(RoadsideCallType.TowNeeded, out _);
            }

            // Slow manual inspection fallback when standing next to car without choosing a tool
            PlayerModeController mode = Mode;
            bool near = mode != null && mode.CurrentMode == ControlMode.OnFoot &&
                        Vector3.Distance(PlayerPos, _brokenCar.transform.position) <= RepairRange + 1.2f;
            if (near && _diagnosisWrongCount == 0)
            {
                _diagnoseIdleTimer += Time.deltaTime;
                // Long enough to read the symptom and choose a tool; the help is only for a player who is stuck.
                if (_diagnoseIdleTimer >= 15f)
                {
                    _diagnosedAccurately = false;
                    StartRoadsideRepair(4.2f);
                    Toast(En ? $"🔧 Slow inspection finished: {_roadsideDef.StepEn}" : $"🔧 Manuel kontrol bitti: {_roadsideDef.StepTr}");
                }
            }
        }

        private void TickRepair()
        {
            if (_brokenCar == null) { EndShift(summary: true); return; }
            PlayerModeController mode = Mode;
            bool near = mode != null && mode.CurrentMode == ControlMode.OnFoot &&
                        Vector3.Distance(PlayerPos, _brokenCar.transform.position) <= RepairRange + 1.2f;
            if (near) _repairProgress += Time.deltaTime / Mathf.Max(1f, _repairDuration);
            if (Time.time >= _nextSmokeAt)
            {
                _nextSmokeAt = Time.time + 0.6f;
                GameFeelAudio.SpawnBurst(_brokenCar.transform.position + _brokenCar.transform.forward * 1.8f + Vector3.up * 1.1f,
                    near ? new Color(1f, 0.85f, 0.4f) : new Color(0.55f, 0.55f, 0.55f), 5, 0.4f);
            }
            if (_repairProgress < 1f) return;

            bool fast = (_stageDeadline - _stageStartedAt) > 0f && Time.time <= _stageDeadline + _repairDuration + 3f;
            int basePay = Mathf.Clamp(105 + _roadsideDef.BasePayBonusTl + Mathf.RoundToInt(_legDistance * 0.25f), 110, 240);
            if (fast) basePay = Mathf.RoundToInt(basePay * 1.20f);
            if (_diagnosedAccurately) basePay = Mathf.RoundToInt(basePay * 1.15f);
            if (_diagnosisWrongCount > 0) basePay = Mathf.Max(85, Mathf.RoundToInt(basePay * Mathf.Pow(0.86f, _diagnosisWrongCount)));

            float quality = Mathf.Clamp01((fast ? 0.55f : 0.35f) + (_diagnosedAccurately ? 0.45f : 0.25f) - _diagnosisWrongCount * 0.18f);
            float newRating = GigsProgression.UpdateRating(CareerSystem.Roadside, quality);

            // Reset per-call run cap budget for multi-call shifts so each call is individually capped 80–450 TL
            int prevEarned = _runEarned;
            _runEarned = 0;
            int paid = PayDispatch(basePay,
                _diagnosedAccurately ? $"Doğru teşhis & tamir ({_roadsideDef.TitleTr}) ★{newRating:0.0}" : $"Araç tamir edildi ({_roadsideDef.TitleTr})",
                _diagnosedAccurately ? $"Accurate fix ({_roadsideDef.TitleEn}) ★{newRating:0.0}" : $"Vehicle fixed ({_roadsideDef.TitleEn})",
                enforceFloor: true, countsAsJob: true);
            _runEarned = prevEarned + paid;

            if (SaveManager.Instance != null) SaveManager.Instance.Data.roadsideCarsFixed++;
            GameFeelAudio.SpawnBurst(_brokenCar.transform.position + Vector3.up * 1.4f, new Color(0.3f, 1f, 0.5f), 16, 0.9f);

            _brokenCar.gameObject.name = "RoadsideFixedCar";
            Destroy(_brokenCar.gameObject, 1.2f);
            _brokenCar = null;
            if (_hazardTriangle != null) Destroy(_hazardTriangle, 1.2f);
            _hazardTriangle = null;
            _stage = Stage.Idle;
            ClearTarget();
            _nextCallAt = Time.time + UnityEngine.Random.Range(6f, 10f);
            Toast(En ? "📞 Waiting for the next call… (end the shift at the Yol Yardım kiosk)" : "📞 Sıradaki çağrı bekleniyor… (vardiyayı Yol Yardım kulübesinde bitir)");
        }

        // ================================================================= MOVING
        public bool TryBuyMovingDolly(out string feedback)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) { feedback = ""; return false; }
            if (d.hasMovingDolly)
            {
                feedback = En ? "You already own a hand dolly." : "Zaten el araban var.";
                return false;
            }
            if (!SaveManager.Instance.TrySpend(GigsProgression.MovingDollyCostTl))
            {
                feedback = En ? $"Need {GigsProgression.MovingDollyCostTl} ₺ for a hand dolly." : $"El arabası için {GigsProgression.MovingDollyCostTl} ₺ gerekli.";
                return false;
            }
            d.hasMovingDolly = true;
            SaveManager.Instance.Save();
            for (int i = 0; i < _movingItems.Count; i++)
            {
                if (_movingItems[i].Kind == MovingItemWeight.Heavy)
                    _movingItems[i].LoadStepsRequired = 1;
            }
            HideChoices();
            GameFeelAudio.PlayCoinChime();
            feedback = En ? $"Hand dolly bought (-{GigsProgression.MovingDollyCostTl} ₺)! Heavy items now take 1 trip."
                          : $"El arabası alındı (-{GigsProgression.MovingDollyCostTl} ₺)! Ağır eşyalar artık tek tur.";
            Toast(feedback);
            return true;
        }

        public bool ReportMovingImpact(float severity01)
        {
            if (Active != Kind.Moving) return false;
            bool brokeAny = false;
            for (int i = 0; i < _movingItems.Count; i++)
            {
                MovingCargoItem it = _movingItems[i];
                if (it.Kind == MovingItemWeight.Fragile && !it.IsBroken && severity01 >= 0.35f)
                {
                    it.IsBroken = true;
                    brokeAny = true;
                    if (SaveManager.Instance != null) SaveManager.Instance.Data.movingBrokenItems++;
                    Toast(En ? $"💥 Rough handling broke fragile cargo: {it.NameEn}!" : $"💥 Sert darbe kırılgan eşyayı kırdı: {it.NameTr}!");
                    break;
                }
            }
            return brokeAny;
        }

        private bool StartMoving()
        {
            List<PaintableHouse> all = Houses();
            Vector3 depot = DepotPosition(Kind.Moving);
            List<PaintableHouse> fromCands = all.FindAll(h => Vector3.Distance(h.FrontDoorWorldPosition, depot) is > 20f and < 140f);
            if (fromCands.Count == 0) return false;
            _moveFrom = fromCands[UnityEngine.Random.Range(0, fromCands.Count)];
            Vector3 a = _moveFrom.FrontDoorWorldPosition;
            List<PaintableHouse> toCands = all.FindAll(h => h != _moveFrom && Vector3.Distance(h.FrontDoorWorldPosition, a) is > 90f and < 240f);
            if (toCands.Count == 0) toCands = all.FindAll(h => h != _moveFrom && Vector3.Distance(h.FrontDoorWorldPosition, a) > 50f);
            if (toCands.Count == 0) return false;
            _moveTo = toCands[UnityEngine.Random.Range(0, toCands.Count)];

            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool hasDolly = d != null && d.hasMovingDolly;
            bool includeHeavy = ForceHeavyAndFragileOnNextMove || (d != null && d.movingJobsDone >= 1);
            ForceHeavyAndFragileOnNextMove = false;

            for (int i = 0; i < _movingItems.Count; i++)
                if (_movingItems[i].Visual != null) Destroy(_movingItems[i].Visual);
            _movingItems.Clear();

            MovingItemWeight[] plan = includeHeavy
                ? new[] { MovingItemWeight.Heavy, MovingItemWeight.Fragile, MovingItemWeight.Standard }
                : new[] { MovingItemWeight.Standard, MovingItemWeight.Fragile, MovingItemWeight.Standard };

            Vector3 right = Vector3.Cross(Vector3.up, (a - depot).normalized);
            for (int i = 0; i < MovingItemsCount; i++)
            {
                MovingCargoItem item = GigsDispatchModels.CreateMovingItem(plan[i], hasDolly);
                Vector3 scale = item.Kind == MovingItemWeight.Heavy ? new Vector3(0.82f, 0.85f, 0.78f)
                    : item.Kind == MovingItemWeight.Fragile ? new Vector3(0.54f, 0.52f, 0.54f)
                    : new Vector3(0.62f, 0.56f, 0.62f);
                Vector3 p = a + right * (1.2f + i * 0.85f) + Vector3.up * (scale.y * 0.5f);
                item.Visual = Prim(PrimitiveType.Cube, $"MovingBox_{i}", transform, p, scale, _boxMat, collider: false);
                _movingItems.Add(item);
            }

            _movingLoadIdx = 0;
            _movingUnloadIdx = 0;
            _arrivedByCar = false;
            _lastCargoActionAt = -10f;

            BeginLeg(Stage.Load, depot, a, 0.2f, 65f);
            UpdateLoadPrompt();
            if (includeHeavy && !hasDolly)
            {
                ShowChoices((En ? $"Buy Hand Dolly ({GigsProgression.MovingDollyCostTl}₺)" : $"El Arabası Al ({GigsProgression.MovingDollyCostTl}₺)",
                    () => TryBuyMovingDolly(out _)));
            }
            Toast(En ? "🚚 Moving job! Heavy items need 2 trips (or a dolly); fragile items break if rushed or crashed."
                     : "🚚 Nakliyat! Ağır eşyalar 2 tur (veya el arabası) ister; kırılgan eşyalar acelede veya kazada kırılır.");
            return true;
        }

        private void UpdateLoadPrompt()
        {
            if (_movingLoadIdx >= _movingItems.Count) return;
            MovingCargoItem cur = _movingItems[_movingLoadIdx];
            string stepTag = cur.LoadStepsRequired > 1 ? $" [{cur.LoadStepsDone}/{cur.LoadStepsRequired}]" : "";
            SetTarget(_moveFrom.FrontDoorWorldPosition, "🚚 Eşyalar", "🚚 Cargo",
                $"📦 Yükle ({_movingLoadIdx + 1}/{_movingItems.Count}): {cur.NameTr}{stepTag}",
                $"📦 Load ({_movingLoadIdx + 1}/{_movingItems.Count}): {cur.NameEn}{stepTag}", interactable: true);
        }

        private void LoadBox()
        {
            if (_movingLoadIdx >= _movingItems.Count) return;
            if (Mode != null && Mode.CurrentMode != ControlMode.OnFoot)
            {
                Toast(En ? "Step out to load cargo." : "Eşya yüklemek için araçtan in.");
                return;
            }
            MovingCargoItem cur = _movingItems[_movingLoadIdx];
            float sinceLast = Time.time - _lastCargoActionAt;
            _lastCargoActionAt = Time.time;

            if (cur.Kind == MovingItemWeight.Fragile && sinceLast < 0.25f && !cur.IsBroken)
            {
                cur.IsBroken = true;
                if (SaveManager.Instance != null) SaveManager.Instance.Data.movingBrokenItems++;
                Toast(En ? $"💥 Rushed loading dropped {cur.NameEn} — it broke!" : $"💥 Acele ederken {cur.NameTr} düştü ve kırıldı!");
            }

            cur.LoadStepsDone++;
            GameFeelAudio.PlayUiClick();
            if (cur.LoadStepsDone < cur.LoadStepsRequired)
            {
                Toast(En ? $"💪 Heavy item ({cur.NameEn}): trip {cur.LoadStepsDone}/{cur.LoadStepsRequired} — interact again for 2nd lift (or buy a dolly)."
                         : $"💪 Ağır eşya ({cur.NameTr}): {cur.LoadStepsDone}/{cur.LoadStepsRequired}. tur — 2. parça için tekrar etkileşime geç (veya el arabası al).");
                UpdateLoadPrompt();
                return;
            }

            if (cur.Visual != null) cur.Visual.SetActive(false);
            _movingLoadIdx++;
            if (_movingLoadIdx < _movingItems.Count)
            {
                UpdateLoadPrompt();
                return;
            }

            HideChoices();
            Vector3 b2 = _moveTo.FrontDoorWorldPosition;
            BeginLeg(Stage.Haul, _moveFrom.FrontDoorWorldPosition, b2, 0.16f, 75f);
            SetTarget(b2, "🚚 Yeni adres", "🚚 New address", "📦 Eşyaları indir", "📦 Unload cargo", interactable: true);
            Toast(En ? $"🚚 All cargo loaded! Drive carefully to the new address ({Mathf.RoundToInt(_legDistance)} m)."
                     : $"🚚 Tüm eşyalar yüklendi! Yeni adrese dikkatlice sür ({Mathf.RoundToInt(_legDistance)} m).");
        }

        private void TryArriveWithBoxes()
        {
            if (!_arrivedByCar)
            {
                Toast(En ? "The cargo is too heavy to carry — drive here with a car." : "Eşyalar elde taşınmaz — buraya bir araçla gel.");
                return;
            }
            if (Mode != null && Mode.CurrentMode != ControlMode.OnFoot)
            {
                Toast(En ? "Step out to unload." : "Eşyaları indirmek için araçtan in.");
                return;
            }
            _stage = Stage.Unload;
            UnloadBox();
        }

        private void UnloadBox()
        {
            if (_movingUnloadIdx >= _movingItems.Count) return;
            MovingCargoItem cur = _movingItems[_movingUnloadIdx];
            float sinceLast = Time.time - _lastCargoActionAt;
            _lastCargoActionAt = Time.time;

            if (cur.Kind == MovingItemWeight.Fragile && sinceLast < 0.25f && !cur.IsBroken)
            {
                cur.IsBroken = true;
                if (SaveManager.Instance != null) SaveManager.Instance.Data.movingBrokenItems++;
                Toast(En ? $"💥 Dropped {cur.NameEn} while rushing unload!" : $"💥 Acele indirirken {cur.NameTr} kırıldı!");
            }

            cur.UnloadStepsDone++;
            GameFeelAudio.PlayUiClick();
            if (cur.UnloadStepsDone < cur.LoadStepsRequired)
            {
                Toast(En ? $"💪 Heavy item ({cur.NameEn}): unload {cur.UnloadStepsDone}/{cur.LoadStepsRequired} — interact again."
                         : $"💪 Ağır eşya ({cur.NameTr}): indirme {cur.UnloadStepsDone}/{cur.LoadStepsRequired} — tekrar bas.");
                _stopTrigger.SetCustomPrompt(
                    $"📦 İndir ({_movingUnloadIdx + 1}/{_movingItems.Count}): {cur.NameTr} [{cur.UnloadStepsDone}/{cur.LoadStepsRequired}]",
                    $"📦 Unload ({_movingUnloadIdx + 1}/{_movingItems.Count}): {cur.NameEn} [{cur.UnloadStepsDone}/{cur.LoadStepsRequired}]");
                return;
            }

            Vector3 door = _moveTo.FrontDoorWorldPosition;
            Vector3 right = Vector3.Cross(Vector3.up, (door - _moveFrom.FrontDoorWorldPosition).normalized);
            if (cur.Visual != null)
            {
                cur.Visual.transform.position = door + right * (1.2f + _movingUnloadIdx * 0.85f) + Vector3.up * 0.3f;
                cur.Visual.SetActive(true);
            }
            _movingUnloadIdx++;
            if (_movingUnloadIdx < _movingItems.Count)
            {
                MovingCargoItem next = _movingItems[_movingUnloadIdx];
                _stopTrigger.SetCustomPrompt($"📦 İndir ({_movingUnloadIdx + 1}/{_movingItems.Count}): {next.NameTr}",
                    $"📦 Unload ({_movingUnloadIdx + 1}/{_movingItems.Count}): {next.NameEn}");
                return;
            }

            bool onTime = OnTime;
            int brokenCount = 0;
            bool hadHeavy = false;
            for (int i = 0; i < _movingItems.Count; i++)
            {
                if (_movingItems[i].IsBroken) brokenCount++;
                if (_movingItems[i].Kind == MovingItemWeight.Heavy) hadHeavy = true;
            }

            float customerQuality = Mathf.Clamp01((onTime ? 0.45f : 0.25f) + (brokenCount == 0 ? 0.55f : Mathf.Max(0f, 0.35f - brokenCount * 0.35f)));
            _lastMovingStars = GigsProgression.UpdateRating(CareerSystem.Moving, customerQuality);

            int basePay = Mathf.Clamp(115 + Mathf.RoundToInt(_legDistance * 0.85f) + (hadHeavy ? 45 : 0), 150, 340);
            if (onTime) basePay = Mathf.RoundToInt(basePay * 1.18f);
            if (brokenCount == 0) basePay = Mathf.RoundToInt(basePay * 1.12f);
            else basePay = Mathf.Max(80, Mathf.RoundToInt(basePay * Mathf.Pow(0.68f, brokenCount)));

            PayDispatch(basePay,
                brokenCount > 0 ? $"Nakliyat bitti ({brokenCount} kırık) ★{_lastMovingStars:0.0}" : $"Kusursuz nakliyat! ★{_lastMovingStars:0.0}",
                brokenCount > 0 ? $"Move done ({brokenCount} broken) ★{_lastMovingStars:0.0}" : $"Flawless move! ★{_lastMovingStars:0.0}",
                enforceFloor: true, countsAsJob: true);

            if (SaveManager.Instance != null) SaveManager.Instance.Data.movingJobsDone++;
            for (int i = 0; i < _movingItems.Count; i++)
                if (_movingItems[i].Visual != null) Destroy(_movingItems[i].Visual, 4f);
            _movingItems.Clear();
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

            EnsureVehicleCollisionHook();
            if (Active == Kind.Courier)
            {
                MonitorMotorbikeCrash();
                if (_stage == Stage.NotHomeChoice)
                {
                    Keyboard kb = Keyboard.current;
                    if (kb != null)
                    {
                        if (kb.digit1Key.wasPressedThisFrame) ResolveCourierNotHome(true, out _);
                        else if (kb.digit2Key.wasPressedThisFrame) ResolveCourierNotHome(false, out _);
                    }
                }
            }
            else if (Active == Kind.Roadside)
            {
                if (_stage == Stage.Diagnose) TickDiagnose();
                else if (_stage == Stage.Repairing) TickRepair();
                else if (_stage == Stage.Idle && _nextCallAt > 0f && Time.time >= _nextCallAt)
                {
                    _nextCallAt = -1f;
                    if (!SpawnBrokenCar()) _nextCallAt = Time.time + 8f;
                }
            }
            else if (Active == Kind.Moving && _stage == Stage.Haul && !_arrivedByCar && Mode != null && Mode.IsDriving &&
                     Vector3.Distance(PlayerPos, _targetPos) < 16f)
            {
                _arrivedByCar = true;
                Toast(En ? "🚚 Arrived! Step out and unload carefully." : "🚚 Vardın! Araçtan in ve dikkatlice indir.");
            }

            if (Time.unscaledTime >= _nextHudRefresh)
            {
                _nextHudRefresh = Time.unscaledTime + 0.25f;
                RefreshHud();
            }
        }

        private void RefreshHud()
        {
            if (_hudText == null) return;
            string careerId = CareerFor(Active);
            string career = CareerSystem.Badge(careerId);
            float rating = GigsProgression.GetRating(careerId);
            float left = _stageDeadline - Time.time;
            string timer = _stage == Stage.Deliver || _stage == Stage.GoToCar || _stage == Stage.Haul || _stage == Stage.Load
                ? (left > 0f ? (En ? $"⏱ {Mathf.CeilToInt(left)} s" : $"⏱ {Mathf.CeilToInt(left)} sn") : (En ? "⏱ late" : "⏱ geç kaldın"))
                : "";
            float dist = Vector3.Distance(PlayerPos, _targetPos);
            string line1;
            switch (_stage)
            {
                case Stage.Deliver:
                    CourierParcel p = ActiveCourierParcel;
                    string frag = p != null && p.IsFragile ? (En ? $" · Fragile {Mathf.RoundToInt(p.Integrity)}%" : $" · Kırılgan %{Mathf.RoundToInt(p.Integrity)}") : "";
                    line1 = En
                        ? $"📦 Parcel {_courierIndex + 1}/{_courierParcels.Count} ({p?.WeightKg:0.0}kg){frag} · {Mathf.RoundToInt(dist)} m"
                        : $"📦 Paket {_courierIndex + 1}/{_courierParcels.Count} ({p?.WeightKg:0.0}kg){frag} · {Mathf.RoundToInt(dist)} m";
                    break;
                case Stage.NotHomeChoice:
                    line1 = En ? "🚪 Customer not home — choose Neighbour or Retry Later" : "🚪 Müşteri evde yok — Komşuya Bırak veya Sonra Dene";
                    break;
                case Stage.GoToCar:
                    line1 = En ? $"🔧 {_roadsideDef.TitleEn} · {Mathf.RoundToInt(dist)} m" : $"🔧 {_roadsideDef.TitleTr} · {Mathf.RoundToInt(dist)} m";
                    break;
                case Stage.Diagnose:
                    line1 = En ? $"🔍 {_roadsideDef.SymptomEn}" : $"🔍 {_roadsideDef.SymptomTr}";
                    break;
                case Stage.Repairing:
                    line1 = En ? $"🔧 {_roadsideDef.ToolEn} {Mathf.RoundToInt(Mathf.Clamp01(_repairProgress) * 100f)}%" : $"🔧 {_roadsideDef.ToolTr} %{Mathf.RoundToInt(Mathf.Clamp01(_repairProgress) * 100f)}";
                    break;
                case Stage.Load:
                    line1 = En ? $"🚚 Load {_movingLoadIdx}/{_movingItems.Count} · {Mathf.RoundToInt(dist)} m" : $"🚚 Yükle {_movingLoadIdx}/{_movingItems.Count} · {Mathf.RoundToInt(dist)} m";
                    break;
                case Stage.Haul:
                    line1 = En ? $"🚚 Drive carefully to new address · {Mathf.RoundToInt(dist)} m" : $"🚚 Yeni adrese dikkatlice sür · {Mathf.RoundToInt(dist)} m";
                    break;
                case Stage.Unload:
                    line1 = En ? $"🚚 Unload {_movingUnloadIdx}/{_movingItems.Count}" : $"🚚 İndir {_movingUnloadIdx}/{_movingItems.Count}";
                    break;
                default:
                    line1 = En ? "📞 Waiting for the next call…" : "📞 Sıradaki çağrı bekleniyor…";
                    break;
            }
            string line2 = En ? $"{career} · ★{rating:0.0} · shift {_runEarned} ₺" : $"{career} · ★{rating:0.0} · vardiya {_runEarned} ₺";
            string combined = string.IsNullOrEmpty(timer) ? $"{line1}\n{line2}" : $"{line1}  ·  {timer}\n{line2}";
            if (combined != _lastHudText)
            {
                _lastHudText = combined;
                _hudText.text = combined;
            }
        }
    }

    /// <summary>Keeps a world-space label facing the camera.</summary>
    public sealed class DispatchBillboard : MonoBehaviour
    {
        private Camera _cam;
        private float _nextCamLookup;

        private void LateUpdate()
        {
            if (_cam == null && Time.unscaledTime >= _nextCamLookup)
            {
                _cam = Camera.main;
                _nextCamLookup = Time.unscaledTime + 1.0f;
            }
            if (_cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - _cam.transform.position);
        }
    }
}
