using System;
using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Lightweight living-city daily rhythm orchestrator for Sultanbeyli / Hamidiye.
    /// Makes the neighborhood feel genuinely alive and working across all 24 hours with minimal mobile cost:
    /// - Time-of-day working shift NPCs (ONLY 1 active at a time!):
    ///     * 06:00-12:00: Belediye Temizlik Görevlisi (orange high-vis vest + broom sweeping Selman Sokağı)
    ///     * 12:00-21:00: Esnaf Dağıtım Kuryesi (carrying wooden crate between Bakkal No:58 & shops)
    ///     * 21:00-06:00: Mahalle Bekçisi (navy uniform patrolling Selman Sokağı & Park at night)
    /// - Daytime Municipal / Bakery Delivery Utility Vehicle (07:00-19:00, culled >75m, emissive amber beacon, 0 extra lights).
    /// - Contextual Turkish/English shopkeeper & street life callouts near the player (every 15-22s, zero GC).
    /// </summary>
    public sealed class CityLifeOrchestrator : MonoBehaviour
    {
        public static CityLifeOrchestrator Instance { get; private set; }

        private enum ShiftRole { None, MorningSweeper, AfternoonPorter, NightWatchman }

        // Selman Sokağı & Hamidiye core sidewalk patrol points
        private static readonly Vector3[] SweeperRoute =
        {
            new(-42f, 0.08f,  4.8f),
            new(-16f, 0.08f,  4.8f),
            new( 14f, 0.08f,  4.8f),
            new( 44f, 0.08f,  4.8f),
            new( 44f, 0.08f, -4.8f),
            new( 14f, 0.08f, -4.8f),
            new(-16f, 0.08f, -4.8f),
            new(-42f, 0.08f, -4.8f)
        };

        private static readonly Vector3[] PorterRoute =
        {
            new( 26f, 0.08f, -4.8f), // Bakkal No:58 side
            new(  4f, 0.08f, -4.8f),
            new(-20f, 0.08f, -4.8f),
            new(-20f, 0.08f,  4.8f),
            new(  4f, 0.08f,  4.8f),
            new( 26f, 0.08f,  4.8f)
        };

        private static readonly Vector3[] WatchmanRoute =
        {
            new(-48f, 0.08f,  4.8f),
            new(-20f, 0.08f,  4.8f),
            new( 12f, 0.08f,  4.8f),
            new( 36f, 0.08f,  4.8f),
            new( 36f, 0.08f, -4.8f),
            new( 12f, 0.08f, -4.8f),
            new(-20f, 0.08f, -4.8f),
            new(-48f, 0.08f, -4.8f)
        };

        // Service vehicle loop along Selman Sokağı (eastbound z=-1.35, westbound z=+1.35)
        private static readonly Vector3[] ServiceVanRoute =
        {
            new(-72f, 0.04f, -1.7f),
            new( 24f, 0.04f, -1.7f), // brief delivery stop near Bakkal No:58
            new( 78f, 0.04f, -1.7f),
            new( 78f, 0.04f,  1.7f),
            new(-18f, 0.04f,  1.7f), // brief stop near Hamidiye Park
            new(-72f, 0.04f,  1.7f)
        };

        private readonly LanePassing _vanPass = new LanePassing();
        private readonly Collider[] _vanOverlapHits = new Collider[8];
        private readonly RaycastHit[] _vanCastHits = new RaycastHit[8];

        private static readonly string[] MorningLinesTr =
        {
            "Günaydın komşu! Sokaklar tertemiz oldu.",
            "Sabah mesaisi başladı, fırından mis gibi ekmek kokusu geliyor!",
            "Belediye temizliği tamam, hayırlı işler!"
        };
        private static readonly string[] MorningLinesEn =
        {
            "Good morning neighbor! Streets are spotless today.",
            "Morning shift started — fresh bread aroma from the bakery!",
            "Municipal sweep done, have a great day!"
        };

        private static readonly string[] AfternoonLinesTr =
        {
            "Bakkal No:58'e taze sebze kasaları yetişiyor!",
            "Öğlen servisi yoğun, esnafa kolay gelsin!",
            "Taze ekmek ve süt dağıtımı devam ediyor."
        };
        private static readonly string[] AfternoonLinesEn =
        {
            "Fresh produce crates heading to Bakkal No:58!",
            "Busy midday delivery shift for neighborhood shops!",
            "Fresh bread and dairy distribution underway."
        };

        private static readonly string[] NightLinesTr =
        {
            "İyi geceler komşu, mahalle bizden sorulur.",
            "Gece devriyesi sakin, her şey yolunda.",
            "Geç saatte dikkatli ol, iyi akşamlar!"
        };
        private static readonly string[] NightLinesEn =
        {
            "Good evening neighbor, the neighborhood is in safe hands.",
            "Night patrol is calm, all clear on Selman Street.",
            "Stay safe out late, good night!"
        };

        private ShiftRole _currentShift = ShiftRole.None;
        private GameObject _workerRoot;
        private ProceduralHumanoid _workerHumanoid;
        private Rigidbody _workerRb;
        private HandTool _workerPropBroom, _workerPropCrate, _workerPropTorch;
        private readonly SweepLane _workerLane = new SweepLane();
        private float _workerHands;
        private int _workerWpIdx;
        private float _workerPauseTimer;
        private float _workerGreetTimer = 8f;

        private GameObject _serviceVanRoot;
        private Renderer _vanBeaconRend;
        private int _vanWpIdx;
        private float _vanStopTimer;
        private Vehicle.VehicleRig _vanRig;
        private float _vanSpeed;

        private Material _orangeVestMat;
        private Material _navyMat;
        private Material _woodMat;
        private Material _vanWhiteMat;
        private Material _vanStripeMat;
        private Material _amberOnMat;
        private Material _amberOffMat;

        private float _shiftCheckTimer;
        private float _beaconClock;

        // Dynamic proximity crowd (5 pooled citizens on Low, 10 on Medium): tops up the street the player is in, anywhere on the map
        private sealed class RoamingCitizen
        {
            public GameObject Root;
            public ProceduralHumanoid Humanoid;
            public Rigidbody Rb;
            public Vector3 Dir, Goal;
            public NpcDailyMind Mind;
            public int Turns;
            public float Speed;
            public float TurnTimer;
            public float ChatTimer;
            public int Seed;
        }
        private readonly System.Collections.Generic.List<RoamingCitizen> _crowd = new(4);
        private static readonly string[] CityChatterTr =
        {
            "K10 otobüsü birazdan gelir, durağa yetişelim.",
            "Sıcak simit ve soğuk ayran gibisi yok!",
            "Bugün Kuzeyyaka çok güzel, hava mis gibi.",
            "Kuzey Plaza AVM'ye uğrayıp biraz alışveriş yapayım.",
            "Akşam çay bahçesinde buluşalım komşu!"
        };
        private static readonly string[] CityChatterEn =
        {
            "The K10 bus should arrive soon, let's head to the stop.",
            "Nothing beats a warm simit and cold ayran!",
            "Kuzeyyaka feels so lively today!",
            "Heading over to Kuzey Plaza Mall for some shopping.",
            "Let's meet at the tea garden this evening!"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_CityLifeOrchestrator");
            go.AddComponent<CityLifeOrchestrator>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildMaterials();
        }

        private IEnumerator Start()
        {
            // Wait a few frames so scene builders & player rig finish initializing cleanly
            yield return null;
            yield return null;
            yield return null;
            yield return null;
            SpawnWorkingShiftNpc();
            SpawnServiceVan();
            ApplyShiftForCurrentHour(force: true);
            yield return SpawnProximityCrowdPool();
        }

        private void OnDestroy()
        {
            if (_orangeVestMat != null) Destroy(_orangeVestMat);
            if (_navyMat != null) Destroy(_navyMat);
            if (_woodMat != null) Destroy(_woodMat);
            if (_vanWhiteMat != null) Destroy(_vanWhiteMat);
            if (_vanStripeMat != null) Destroy(_vanStripeMat);
            if (_amberOnMat != null) Destroy(_amberOnMat);
            if (_amberOffMat != null) Destroy(_amberOffMat);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || MainMenuController.IsMenuActive) return;

            Vector3 playerPos = mode.ActiveWorldPosition;

            // Check time-of-day shift switch every 2.5 seconds (zero hot-path overhead)
            _shiftCheckTimer -= dt;
            if (_shiftCheckTimer <= 0f)
            {
                _shiftCheckTimer = 2.5f;
                ApplyShiftForCurrentHour(force: false);
            }

            UpdateWorkingNpc(dt, playerPos);
            UpdateServiceVan(dt, playerPos);
            UpdateProximityCrowd(dt, playerPos);
        }

        private void ApplyShiftForCurrentHour(bool force)
        {
            float hr = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 11f;
            ShiftRole desired = (hr >= 6f && hr < 12f)
                ? ShiftRole.MorningSweeper
                : ((hr >= 12f && hr < 21f) ? ShiftRole.AfternoonPorter : ShiftRole.NightWatchman);

            if (!force && desired == _currentShift) return;
            _currentShift = desired;
            _workerWpIdx = 0;
            _workerPauseTimer = 0f;

            if (_workerPropBroom != null) { _workerLane.Drop(_workerHumanoid, _workerPropBroom); _workerPropCrate.Hide(); _workerPropTorch.Hide(); }
            _workerHands = 0f;

            if (_workerRoot != null)
            {
                Vector3[] route = GetActiveWorkerRoute();
                _workerRoot.transform.position = route[0];
            }
        }

        private Vector3[] GetActiveWorkerRoute()
        {
            return _currentShift switch
            {
                ShiftRole.MorningSweeper => SweeperRoute,
                ShiftRole.AfternoonPorter => PorterRoute,
                _ => WatchmanRoute
            };
        }

        private void HoldShiftTool(Transform tr, float dt)
        {
            if (_workerHumanoid == null || _workerPropBroom == null) return;
            _workerHands = Mathf.Min(1f, _workerHands + dt / .5f);
            switch (_currentShift)
            {
                case ShiftRole.MorningSweeper: _workerLane.Round(_workerHumanoid, tr, _workerPropBroom, _workerPauseTimer > .5f, dt); break;
                case ShiftRole.AfternoonPorter: CarriedGoods.Crate(_workerHumanoid, tr, _workerPropCrate, .40f, _workerHands); break;
                default: CarriedGoods.Torch(_workerHumanoid, tr, _workerPropTorch, _workerHands); break;
            }
        }

        private void UpdateWorkingNpc(float dt, Vector3 playerPos)
        {
            if (_workerRoot == null) return;

            float sqDist = (_workerRoot.transform.position - playerPos).sqrMagnitude;
            bool inRange = sqDist <= 68f * 68f;
            if (_workerRoot.activeSelf != inRange) _workerRoot.SetActive(inRange);
            if (!inRange) return;

            Transform tr = _workerRoot.transform;
            HoldShiftTool(tr, dt);
            if (_workerPauseTimer > 0f)
            {
                _workerPauseTimer -= dt;
                _workerHumanoid?.SetLocomotion(0f, true, 0f);
                return;
            }

            Vector3[] route = GetActiveWorkerRoute();
            Vector3 target = route[_workerWpIdx];
            Vector3 toTarget = target - tr.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist < 1.1f)
            {
                _workerWpIdx = (_workerWpIdx + 1) % route.Length;
                // Brief realistic work pause at corners / shopfronts
                _workerPauseTimer = _currentShift switch { ShiftRole.AfternoonPorter => 2.8f, ShiftRole.MorningSweeper => 4.2f, _ => 1.6f };
                return;
            }

            Vector3 dir = toTarget / dist;
            float speed = _currentShift == ShiftRole.AfternoonPorter ? 1.55f : 1.38f;
            NpcWay way = NpcPathPlanner.Steer(tr, target, out Vector3 steer);
            tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(steer, Vector3.up), 1f - Mathf.Exp(-7f * dt));
            if (way != NpcWay.Go)
            {
                if (way == NpcWay.Blocked) { _workerWpIdx = (_workerWpIdx + 1) % route.Length; _workerPauseTimer = 0.8f; }
                _workerHumanoid?.SetLocomotion(0f, true, 0f);
                return;
            }
            Vector3 pRef = steer;
            NpcSmartNavigation.MoveActorSafely(tr, _workerRb, steer * (speed * dt), ref pRef, false, 0.30f);
            NpcPathPlanner.SettleOnGround(tr, dt);
            _workerHumanoid?.SetLocomotion(NpcPathPlanner.ShownSpeed(tr, speed, dt), true, 0f, steer);

            // Friendly contextual greeting when player walks nearby (throttled every 16-22s)
            _workerGreetTimer -= dt;
            if (_workerGreetTimer <= 0f && sqDist <= 14f * 14f)
            {
                _workerGreetTimer = UnityEngine.Random.Range(16f, 22f);
                bool en = LocalizationService.IsEnglish;
                string speaker = _currentShift switch
                {
                    ShiftRole.MorningSweeper => en ? "Street Sweeper" : "Belediye Temizlik",
                    ShiftRole.AfternoonPorter => en ? "Shop Delivery" : "Esnaf Kuryesi",
                    _ => en ? "Night Watchman" : "Mahalle Bekçisi"
                };

                // Night watchman blows whistle if player is wanted!
                if (_currentShift == ShiftRole.NightWatchman && PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsWanted)
                {
                    NeighborhoodConsequenceSystem.EnsureInstance().PlayZabitaWhistle(0.55f);
                    NpcSpeechBubbleManager.Say(tr, speaker,
                        en ? "Hey! Stop right there — police are looking for you!" : "Hey! Dur bakalım — polis seni arıyor!",
                        3.2f, NpcBubbleMood.Alert, 2.08f);
                }
                else
                {
                    string[] pool = _currentShift switch
                    {
                        ShiftRole.MorningSweeper => en ? MorningLinesEn : MorningLinesTr,
                        ShiftRole.AfternoonPorter => en ? AfternoonLinesEn : AfternoonLinesTr,
                        _ => en ? NightLinesEn : NightLinesTr
                    };
                    string line = pool[UnityEngine.Random.Range(0, pool.Length)];
                    NpcSpeechBubbleManager.Say(tr, speaker, line, 3.4f, NpcBubbleMood.Friendly, 2.08f);
                }
            }
        }

        private void UpdateServiceVan(float dt, Vector3 playerPos)
        {
            if (_serviceVanRoot == null) return;

            float hr = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 11f;
            bool daytimeWork = hr >= 7f && hr <= 19f;
            float sqDist = (_serviceVanRoot.transform.position - playerPos).sqrMagnitude;
            bool show = daytimeWork && sqDist <= 78f * 78f;
            if (_serviceVanRoot.activeSelf != show) _serviceVanRoot.SetActive(show);
            if (!show) return;

            // Flash emissive amber municipal beacon (0 real-time PointLights!)
            _beaconClock += dt * 4.5f;
            if (_vanBeaconRend != null)
            {
                _vanBeaconRend.sharedMaterial = (Mathf.FloorToInt(_beaconClock) % 2 == 0) ? _amberOnMat : _amberOffMat;
            }

            if (_vanStopTimer > 0f)
            {
                _vanStopTimer -= dt;
                _vanSpeed = Mathf.Lerp(_vanSpeed, 0f, 1f - Mathf.Exp(-6f * dt));
                return;
            }

            Transform tr = _serviceVanRoot.transform;
            Vector3 target = ServiceVanRoute[_vanWpIdx];
            Vector3 toT = target - tr.position;
            toT.y = 0f;
            float dist = toT.magnitude;

            if (dist < 2.2f)
            {
                // Brief delivery/cleaning stop at Bakkal No:58 (wp 1) and Park (wp 4)
                if (_vanWpIdx == 1 || _vanWpIdx == 4) _vanStopTimer = 4.5f;
                _vanWpIdx = (_vanWpIdx + 1) % ServiceVanRoute.Length;
                return;
            }

            Vector3 dir = toT / dist;
            // Real forward obstacle check starting CLEAR of the van's own BoxCollider (+2.55m ahead) + bumper overlap guard!
            bool immediateBlock = false;
            bool blocked = false;
            Collider ahead = null;
            Vector3 bumperCenter = tr.position + tr.forward * 2.70f + Vector3.up * 0.85f;
            int nearCount = Physics.OverlapBoxNonAlloc(bumperCenter, new Vector3(0.80f, 0.55f, 0.55f), _vanOverlapHits, tr.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nearCount; i++)
            {
                Collider c = _vanOverlapHits[i];
                if (VanIgnores(tr, c)) continue;
                ahead = c;
                immediateBlock = true;
                blocked = true;
                break;
            }
            if (!blocked)
            {
                int castCount = Physics.BoxCastNonAlloc(tr.position + tr.forward * 2.35f + Vector3.up * 0.85f, new Vector3(0.80f, 0.55f, 0.30f),
                    tr.forward, _vanCastHits, tr.rotation, 6.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < castCount; i++)
                {
                    RaycastHit h = _vanCastHits[i];
                    if (h.collider == null || h.normal.y > 0.76f || VanIgnores(tr, h.collider)) continue;
                    blocked = true;
                    ahead = h.collider;
                    if (h.distance < 1.2f) immediateBlock = true;
                    break;
                }
            }

            Vector3 from = ServiceVanRoute[(_vanWpIdx + ServiceVanRoute.Length - 1) % ServiceVanRoute.Length], leg = target - from; leg.y = 0f; leg.Normalize();
            bool onLeg = Vector3.Dot(tr.forward, leg) > 0.8f;
            _vanPass.Step(tr, onLeg ? leg : tr.forward, ahead, blocked, onLeg ? dist : 0f, _vanSpeed * dt, dt);
            if (dist > 9f)
            {
                Vector3 aim = from + leg * (Vector3.Dot(tr.position - from, leg) + 6f) + Vector3.Cross(leg, Vector3.up) * _vanPass.Side - tr.position; aim.y = 0f;
                if (aim.sqrMagnitude > 1f) dir = aim.normalized;
            }

            float targetSpd = blocked ? 0f : 6.2f;
            _vanSpeed = immediateBlock ? 0f : Mathf.MoveTowards(_vanSpeed, targetSpd, (blocked ? 20f : 4.5f) * dt);
            tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-4.5f * dt));
            if (_vanSpeed > 0.02f)
            {
                tr.position += tr.forward * (_vanSpeed * dt);
                _vanRig?.Roll(_vanSpeed * dt);
            }
        }

        private bool VanIgnores(Transform van, Collider c)
        {
            if (c == null || c.transform.IsChildOf(van) || (_vanPass.Around != null && c.transform.IsChildOf(_vanPass.Around))) return true;
            AmbientTrafficManager.ColliderMeta m = AmbientTrafficManager.GetColliderMeta(c);
            if (m.IsGroundOrRoadName) return true;
            // Whatever drives by in the other lane is not in the way.
            return m.IsVehicle && Mathf.Abs(Vector3.Dot(c.bounds.center - van.position, van.right)) > 1.85f && Mathf.Abs(Vector3.Dot(m.VehicleTransform.forward, van.forward)) > .7f;
        }

        private void SpawnWorkingShiftNpc()
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, transform);
            hum.name = "CityLife_ShiftWorker";
            hum.transform.position = SweeperRoute[0];

            Collider[] oldCols = hum.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < oldCols.Length; i++) Destroy(oldCols[i]);
            CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.30f;
            cap.height = 1.76f;
            cap.center = new Vector3(0f, 0.88f, 0f);
            _workerRb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);
            MixamoNpcSkin.TryAttach(hum, CharacterArchetype.Worker, new Color(0.92f, 0.42f, 0.08f), leatherCoat: false, tintStrength: 0.78f);

            // Role-specific handheld props (toggled by time-of-day shift)
            _workerPropBroom = HandTool.On(SweepLane.Broom(hum.transform, "Sweep_ShiftBroom"));

            Transform crate = new GameObject("Work_DeliveryCrate").transform;
            crate.SetParent(hum.transform, false);
            PropBox(crate, "Crate", Vector3.zero, new Vector3(0.40f, 0.28f, 0.30f), _woodMat);
            _workerPropCrate = HandTool.On(crate);

            Transform torch = new GameObject("Work_Flashlight").transform;
            torch.SetParent(hum.transform, false);
            PropBox(torch, "TorchBody", Vector3.zero, new Vector3(0.05f, 0.05f, 0.24f), _navyMat);
            PropBox(torch, "TorchLens", new Vector3(0f, 0f, 0.13f), new Vector3(0.06f, 0.06f, 0.02f), _amberOnMat);
            _workerPropTorch = HandTool.On(torch);

            _workerRoot = hum.gameObject;
            _workerHumanoid = hum;
        }

        private void SpawnServiceVan()
        {
            _serviceVanRoot = new GameObject("CityLife_MunicipalServiceCar");
            _serviceVanRoot.transform.SetParent(transform, false);
            _serviceVanRoot.transform.position = ServiceVanRoute[0];
            _serviceVanRoot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            WorldPhysicsSolidifier.EnsureBoxCollider(_serviceVanRoot, new Vector3(0f, 0.72f, 0f), new Vector3(1.99f, 1.82f, 5.04f));
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(_serviceVanRoot);

            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_CustomerCar", _serviceVanRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (fbx != null)
            {
                _vanRig = fbx.GetComponent<Vehicle.VehicleRig>();
                Renderer[] rends = fbx.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rends.Length; r++)
                {
                    Material[] ms = rends[r].sharedMaterials;
                    bool mod = false;
                    for (int m = 0; m < ms.Length; m++)
                    {
                        if (ms[m] == null) continue;
                        string mn = ms[m].name;
                        if (mn.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = _vanWhiteMat;
                            mod = true;
                        }
                    }
                    if (mod) rends[r].sharedMaterials = ms;
                }
                PropBox(_serviceVanRoot.transform, "MunicipalStripeL", new Vector3(-0.96f, 0.62f, 0f), new Vector3(0.03f, 0.22f, 3.60f), _vanStripeMat);
                PropBox(_serviceVanRoot.transform, "MunicipalStripeR", new Vector3( 0.96f, 0.62f, 0f), new Vector3(0.03f, 0.22f, 3.60f), _vanStripeMat);
            }

            // Emissive amber municipal work beacon on roof (0 PointLights!)
            GameObject beacon = PropBox(_serviceVanRoot.transform, "AmberWorkBeacon", new Vector3(0f, 2.28f, -0.15f), new Vector3(0.46f, 0.14f, 0.22f), _amberOnMat);
            _vanBeaconRend = beacon != null ? beacon.GetComponent<Renderer>() : null;
        }

        private IEnumerator SpawnProximityCrowdPool()
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) yield break;

            bool lowTier = GraphicsProfileManager.Instance != null &&
                           GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            int poolCount = lowTier ? 7 : 16;
            CharacterArchetype[] archs =
            {
                CharacterArchetype.CasualFemale, CharacterArchetype.CasualMale, CharacterArchetype.SportyYouth, CharacterArchetype.ElderMale,
                CharacterArchetype.ElderFemale, CharacterArchetype.CasualMale, CharacterArchetype.CasualFemale, CharacterArchetype.Worker,
                CharacterArchetype.SportyYouth, CharacterArchetype.CasualFemale
            };
            Color[] shirts =
            {
                new Color(0.20f, 0.46f, 0.66f), new Color(0.76f, 0.30f, 0.22f), new Color(0.22f, 0.54f, 0.38f), new Color(0.48f, 0.34f, 0.58f),
                new Color(0.62f, 0.52f, 0.42f), new Color(0.24f, 0.27f, 0.33f), new Color(0.84f, 0.70f, 0.34f), new Color(0.36f, 0.42f, 0.28f),
                new Color(0.86f, 0.84f, 0.78f), new Color(0.70f, 0.34f, 0.46f)
            };

            for (int i = 0; i < poolCount; i++)
            {
                if (template == null) yield break;
                ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, transform);
                hum.name = $"CityLife_CrowdCitizen_{i + 1:00}";
                Collider[] oldCols = hum.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < oldCols.Length; c++) Destroy(oldCols[c]);
                CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
                cap.radius = 0.28f;
                cap.height = 1.74f;
                cap.center = new Vector3(0f, 0.87f, 0f);
                Rigidbody rb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);
                MixamoNpcSkin.TryAttach(hum, archs[i % archs.Length], shirts[i % shirts.Length], leatherCoat: false, tintStrength: 0.78f);

                bool elder = archs[i % archs.Length] == CharacterArchetype.ElderMale || archs[i % archs.Length] == CharacterArchetype.ElderFemale;
                var rc = new RoamingCitizen
                {
                    Root = hum.gameObject,
                    Humanoid = hum,
                    Rb = rb,
                    Dir = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward,
                    Speed = elder ? 1.05f : 1.25f + (i % 3) * 0.22f,
                    TurnTimer = 0f,
                    ChatTimer = 10f + i * 6.5f,
                    Seed = i
                };
                rc.Mind = new NpcDailyMind(hum.transform, rb, hum, LocalizationService.IsEnglish ? "Neighbor" : "Mahalleli", rc.Speed, 2.05f, elder: elder, greetOnly: false);
                hum.gameObject.SetActive(false);
                _crowd.Add(rc);
                yield return null;                                             // one body per frame: no hitch while the world opens
            }
        }

        // The regular people of the island live mostly round its centre. The crowd fills up what is missing where the player is, so every
        // district has a lively street, and stays away where there are enough people already.
        private const float CrowdRange = 52f;
        private int _crowdWanted;
        private float _crowdCount;

        private int CrowdWanted(Vector3 at)
        {
            // Everybody counts, players on a pitch and guests at a stand too.
            int others = 0;
            foreach (ProceduralHumanoid h in FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude))
                if (h.transform.parent != transform && (h.transform.position - at).sqrMagnitude < CrowdRange * CrowdRange) others++;
            bool street = NpcSmartNavigation.IsOnVehicleRoadway(at, out _, out _, 30f);
            float hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;
            int lively = !street ? 8 : hour < 6f ? 6 : hour < 7.5f || hour > 22.5f ? 11 : 20;
            return Mathf.Clamp(lively - others, 0, _crowd.Count);
        }

        private void UpdateProximityCrowd(float dt, Vector3 playerPos)
        {
            if (_crowd.Count == 0 || PrisonSystem.IsPlayerInPrison) return;

            _crowdCount -= dt;
            if (_crowdCount <= 0f) { _crowdCount = 2.5f; _crowdWanted = CrowdWanted(playerPos); }
            bool placed = false;

            for (int i = 0; i < _crowd.Count; i++)
            {
                RoamingCitizen c = _crowd[i];
                if (c == null || c.Root == null) continue;
                Transform tr = c.Root.transform;
                float sqDist = (tr.position - playerPos).sqrMagnitude;
                bool wanted = i < _crowdWanted;

                // Whoever is left behind turns up again further along the player's street; whoever is not needed goes when nobody looks.
                if (c.Root.activeSelf && (sqDist > CrowdRange * CrowdRange || (!wanted && !InView(tr.position) && sqDist > 15f * 15f)))
                {
                    c.Mind.Cancel();
                    c.TurnTimer = 0f;                                          // still held the time of the last walk, up to 40 s
                    c.Root.SetActive(false);
                }
                if (!c.Root.activeSelf)
                {
                    if (!wanted || placed || (c.TurnTimer -= dt) > 0f) continue;
                    placed = true;                                             // at most one search for a free place per frame
                    if (!RelocateCitizenNear(c, playerPos)) { c.TurnTimer = .5f; continue; }
                    c.TurnTimer = 0f;
                    c.Root.SetActive(true);
                    NpcPathPlanner.ResetMotion(tr);
                    c.Humanoid?.SetLocomotion(0f, true, 0f);
                    continue;
                }

                // Yield to moving/maneuvering vehicles (including slow parking maneuvers) before ambient mind or walking.
                if (NpcSmartNavigation.TryAvoidManeuveringVehicle(tr, c.Dir, out Vector3 evadeDir))
                {
                    c.Mind.Cancel();
                    if (evadeDir.sqrMagnitude > 0.01f)
                    {
                        float evadeSpd = Mathf.Max(c.Speed, 1.45f);
                        Vector3 evRef = evadeDir;
                        bool moved = NpcSmartNavigation.MoveActorSafely(tr, c.Rb, evadeDir * (evadeSpd * dt), ref evRef, false, 0.28f, urgent: true);
                        if (moved)
                        {
                            tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(evadeDir, Vector3.up), 1f - Mathf.Exp(-10f * dt));
                            NpcPathPlanner.SettleOnGround(tr, dt);
                            c.Humanoid?.SetLocomotion(NpcPathPlanner.ShownSpeed(tr, evadeSpd, dt), true, 0f, evadeDir);
                        }
                        else
                        {
                            NpcPathPlanner.ResetMotion(tr);
                            NpcPathPlanner.SettleOnGround(tr, dt);
                            c.Humanoid?.SetLocomotion(0f, true, 0f);
                        }
                    }
                    else
                    {
                        NpcPathPlanner.NotifyWaiting(tr);
                        NpcPathPlanner.SettleOnGround(tr, dt);
                        c.Humanoid?.SetLocomotion(0f, true, 0f);
                    }
                    continue;
                }

                if (!c.Mind.Seated && NpcPathPlanner.OverWater(tr.position))
                {
                    c.Mind.Cancel();
                    NpcPathPlanner.ResetMotion(tr);
                    c.TurnTimer = 0f;
                    c.Root.SetActive(false);
                    continue;
                }

                if (c.Mind.Tick(dt, playerPos, sqDist, false)) continue;

                // Everybody is on the way somewhere: along the pavement they walk on, 14 to 25 m further, then the next place.
                c.TurnTimer -= dt;
                Vector3 left = c.Goal - tr.position; left.y = 0f;
                NpcWay way = NpcWay.Blocked;
                Vector3 steer = tr.forward;
                if (c.TurnTimer > 0f && left.sqrMagnitude > 1f) way = NpcPathPlanner.Steer(tr, c.Goal, out steer);
                if (way == NpcWay.Blocked)
                {
                    // Out over the water by whatever accident: gone at once, back on a pavement in a moment.
                    if (NpcPathPlanner.OverWater(tr.position)) { c.Mind.Cancel(); NpcPathPlanner.ResetMotion(tr); c.TurnTimer = 0f; c.Root.SetActive(false); continue; }
                    if (NpcSmartNavigation.IsInsideSportsCourt(tr.position, 0.1f))
                    {
                        c.Mind.Cancel();
                        NpcPathPlanner.ResetMotion(tr);
                        c.TurnTimer = 0f;
                        if (InView(tr.position))
                        {
                            tr.position = NpcSmartNavigation.PushOutOfSportsCourt(tr.position, 1.1f);
                            c.Goal = tr.position;
                        }
                        else
                        {
                            c.Root.SetActive(false);
                        }
                        continue;
                    }
                    c.TurnTimer = 40f;
                    float turn = (c.Turns++ & 3) == 3 ? 180f : UnityEngine.Random.Range(-70f, 70f);
                    c.Dir = Quaternion.Euler(0f, turn, 0f) * tr.forward;
                    c.Dir.y = 0f;
                    c.Goal = NpcSmartNavigation.SnapPointOffRoadwayToSidewalk(tr.position + c.Dir.normalized * UnityEngine.Random.Range(14f, 25f));
                }
                if (way != NpcWay.Go)
                {
                    NpcPathPlanner.ResetMotion(tr);
                    NpcPathPlanner.SettleOnGround(tr, dt);
                    c.Humanoid?.SetLocomotion(0f, true, 0f);
                    continue;
                }
                Vector3 pRef = steer;
                bool stepped = NpcSmartNavigation.MoveActorSafely(tr, c.Rb, steer * (c.Speed * dt), ref pRef, false, 0.28f);
                if (stepped)
                {
                    tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(steer, Vector3.up), 1f - Mathf.Exp(-6f * dt));
                    NpcPathPlanner.SettleOnGround(tr, dt);
                    c.Humanoid?.SetLocomotion(NpcPathPlanner.ShownSpeed(tr, c.Speed, dt), true, 0f, steer);
                }
                else
                {
                    NpcPathPlanner.ResetMotion(tr);
                    NpcPathPlanner.SettleOnGround(tr, dt);
                    c.Humanoid?.SetLocomotion(0f, true, 0f);
                }

                c.ChatTimer -= dt;
                if (c.ChatTimer <= 0f && sqDist <= 11f * 11f)
                {
                    c.ChatTimer = UnityEngine.Random.Range(18f, 28f);
                    bool en = LocalizationService.IsEnglish;
                    string[] pool = en ? CityChatterEn : CityChatterTr;
                    NpcSpeechBubbleManager.Say(tr, en ? "Neighbor" : "Mahalleli", pool[(c.Seed + UnityEngine.Random.Range(0, pool.Length)) % pool.Length], 3.0f, NpcBubbleMood.Friendly, 2.05f);
                }
            }
        }

        private static bool InView(Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(at + Vector3.up);
            return v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.1f && v.y < 1.1f;
        }

        /// <summary>A place on a pavement 18 to 46 m away: nobody appears right in front of the player. No place at sea, on a bridge or indoors.</summary>
        private static bool RelocateCitizenNear(RoamingCitizen c, Vector3 playerPos)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                // Streets first; in parks, on squares and along the shore any open ground will do.
                if (!NpcPathPlanner.OpenSpot(c.Root.transform, playerPos, 18f, 46f, out Vector3 at, 4, street: attempt < 2)) continue;
                if ((at - playerPos).sqrMagnitude < 34f * 34f && InView(at)) continue;
                if ((at - PrisonSystem.CompoundCenter).sqrMagnitude < 22f * 22f) continue;
                if (NpcSmartNavigation.IsInsideSportsCourt(at, 1.0f)) continue;
                c.Root.transform.position = at;
                c.Dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                c.Root.transform.rotation = Quaternion.LookRotation(c.Dir);
                c.Goal = at;
                return true;
            }
            return false;
        }

        private static GameObject PropBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            if (lit == null) return;
            _orangeVestMat = MakeMat(lit, new Color(0.96f, 0.44f, 0.08f), 0.30f);
            _navyMat = MakeMat(lit, new Color(0.10f, 0.16f, 0.28f), 0.25f);
            _woodMat = MakeMat(lit, new Color(0.58f, 0.40f, 0.22f), 0.22f);
            _vanWhiteMat = MakeMat(lit, new Color(0.93f, 0.94f, 0.95f), 0.68f);
            _vanStripeMat = MakeMat(lit, new Color(0.95f, 0.48f, 0.10f), 0.55f);
            _amberOnMat = MakeMat(lit, new Color(1.0f, 0.68f, 0.10f), 0.85f, new Color(1.0f, 0.62f, 0.08f) * 3.0f);
            _amberOffMat = MakeMat(lit, new Color(0.42f, 0.26f, 0.06f), 0.60f);
        }

        private static Material MakeMat(Shader sh, Color col, float smooth, Color? emission = null)
        {
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }
    }
}
