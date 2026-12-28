using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    public enum NightRaceMode
    {
        None = 0,
        AydosRival1v1 = 1,
        FatihNightSprint = 2,
        DriftChallenge = 3
    }

    /// <summary>
    /// Pillar 2A: Aydos Night Street Racing, Drift Score Challenge & Auto Meet:
    /// - Neon-lit Auto Meet plaza at Fatih Blvd East (72, 0.15, 132) with 3 parked tuned cars & glowing start arch.
    /// - Opens automatically after 20:00 (or 1-tap "Skip to 20:30 Night" in the illustrated race modal!).
    /// - 1v1 Live AI Rival Racer (with animated wheels, headlights & underglow!) + Checkpoint Sprint + Drift Combo Attack.
    /// - Rewards real Turbo/Nitro/Suspension garage upgrades with faster lap times & higher drift scores!
    /// </summary>
    public sealed class NightRacingAndDriftManager : MonoBehaviour
    {
        public static NightRacingAndDriftManager Instance { get; private set; }

        public static readonly Vector3 AutoMeetPos = new Vector3(72f, 0.15f, 132f);

        // z=135 is the middle of Fatih Bulvarı (shop fronts at 130.3, median at 139.3). The old z=132 line ran along the
        // south kerb, straight into the street lamp at (72,128) and the FATİH BULVARI signs at (92,132) and (-76,132).
        private static readonly Vector3[] AydosCircuitWaypoints =
        {
            new Vector3( 72f, 0.2f, 135f),
            new Vector3(132f, 0.2f, 135f),
            new Vector3(170f, 0.2f, 180f),
            new Vector3(138f, 0.2f,  72f),
            new Vector3(138f, 0.2f, -32f),
            new Vector3( 86f, 0.2f, -72f),
            new Vector3(  4f, 0.2f, -72f),
            new Vector3(  4f, 0.2f,  48f),
            new Vector3(  4f, 0.2f, 135f)
        };

        private static readonly Vector3[] FatihSprintWaypoints =
        {
            new Vector3( 72f, 0.2f, 135f),
            new Vector3(  0f, 0.2f, 135f),
            new Vector3(-76f, 0.2f, 135f),
            new Vector3(-140f,0.2f, 118f),
            new Vector3(-140f,0.2f,  42f),
            new Vector3(-92f, 0.2f, -58f),
            new Vector3(  0f, 0.2f, -72f),
            new Vector3( 84f, 0.2f, -72f),
            new Vector3( 84f, 0.2f,  46f),
            new Vector3( 72f, 0.2f, 135f)
        };

        public bool IsRaceActive => _mode != NightRaceMode.None;
        public NightRaceMode ActiveMode => _mode;

        private NightRaceMode _mode = NightRaceMode.None;
        private Vector3[] _activeCourse;
        private int _cpIndex;
        private float _raceTimer;
        private float _driftScore;
        private float _driftPending;
        private float _driftCombo = 1f;
        private float _driftDecayTimer;
        private float _driftTimeLeft;

        // Live 3D checkpoint gate & AI Rival Tuner Car
        private GameObject _checkpointGateGo;
        private GameObject _rivalCarGo;
        private int _rivalWpIdx;
        private Vehicle.VehicleRig _rivalRig;
        private float _rivalSpeed;
        private bool _rivalFinished;
        private int _tier;
        private float _nextHud;
        private float _nextHeat;
        private Material _gateMaterial;
        private float _performance;
        private Rigidbody _raceBody;
        private RacingCollisionMonitor _impactMonitor;
        private readonly Collider[] _trafficHits = new Collider[12];
        public Vector3 NextCheckpoint => _activeCourse != null && _cpIndex < _activeCourse.Length
            ? _activeCourse[_cpIndex] : Vector3.zero;
        public float DriftBankedScore => _driftScore;
        public float DriftPendingScore => _driftPending;
        public float DriftCombo => _driftCombo;
        public int EntryFee => _mode == NightRaceMode.DriftChallenge ? 40 : CalculateRaceEntryFee(_tier);
        public static int CalculateRaceEntryFee(int tier) => 60 + tier * 25;
        public int PrizePool => CalculateRacePrize(EntryFee, _tier);
        public static int CalculateRacePrize(int entryFee, int tier) => entryFee * 2 + 110 + tier * 35;
        public static int CalculateDriftPrize(int finalScore) => finalScore < 400 ? 0 : Mathf.Clamp(40 + finalScore / 65, 60, 180);

        // Illustrated Race Menu & Live HUD
        private Canvas _canvas;
        private GameObject _menuModal;
        private Text _menuTimeNote;
        private GameObject _raceHud;
        private Text _raceHudTitle;
        private Text _raceHudStats;

        private bool _subscribed;
        private readonly List<Material> _mats = new List<Material>(10);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_NightRacingAndDrift");
            go.AddComponent<NightRacingAndDriftManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildAutoMeetHub();
            BuildUi();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        private Material MakeMat(Color col, Color? emit = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (emit.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit.Value);
            }
            _mats.Add(m);
            return m;
        }

        private void BuildAutoMeetHub()
        {
            GameObject root = new GameObject("Aydos_NightAutoMeet_Plaza");
            root.transform.SetParent(transform, false);
            root.transform.position = AutoMeetPos;

            Material darkSteel = MakeMat(new Color(0.10f, 0.13f, 0.18f));
            Material neonCyan = MakeMat(new Color(0.16f, 0.94f, 0.92f), new Color(0.14f, 0.90f, 0.88f) * 2.2f);
            Material neonMag = MakeMat(new Color(0.98f, 0.22f, 0.62f), new Color(0.98f, 0.18f, 0.56f) * 2.2f);

            // Neon start arch across the avenue (its axis is z = 136, 14.5 m wide): the posts stand beside the road and the beam
            // hangs above the city bus. Lengthwise on the road, the solid posts held the bus up for good.
            MakeBox(root.transform, "ArchL", new Vector3(-1.5f, 2.8f, -4.2f), new Vector3(0.45f, 5.6f, 0.45f), darkSteel, solid: true);
            MakeBox(root.transform, "ArchR", new Vector3(-1.5f, 2.8f, 12.2f), new Vector3(0.45f, 5.6f, 0.45f), darkSteel, solid: true);
            MakeBox(root.transform, "ArchTop", new Vector3(-1.5f, 5.65f, 4f), new Vector3(0.55f, 0.65f, 17f), darkSteel);
            MakeBox(root.transform, "NeonBarTop", new Vector3(-1.5f, 5.42f, 4f), new Vector3(0.63f, 0.12f, 15.8f), neonCyan);
            MakeBox(root.transform, "NeonBarSide", new Vector3(-1.5f, 5.90f, 4f), new Vector3(0.63f, 0.12f, 15.8f), neonMag);

            // 3 Parked Tuned Auto-Meet Display Cars with Neon Underglow!
            // They stand off the avenue and east of the kerbside parking bays (which end at x = 81).
            Color[] showColors = { new Color(0.95f, 0.22f, 0.34f), new Color(0.18f, 0.82f, 0.95f), new Color(0.96f, 0.72f, 0.14f) };
            for (int i = 0; i < 3; i++)
            {
                Vector3 carPos = new Vector3(10.9f + i * 2.8f, 0.06f, 15f);
                SpawnShowroomTunerCar(root.transform, $"MeetCar_{i}", carPos, Quaternion.Euler(0f, 180f, 0f), showColors[i], i % 2 == 0 ? neonCyan : neonMag);
                // solid from the first moment: the general sweep comes by only later, and until then one walked through them
                WorldPhysicsSolidifier.EnsureBoxCollider(root.transform.GetChild(root.transform.childCount - 1).gameObject, new Vector3(0f, 0.72f, 0f), new Vector3(1.92f, 1.32f, 4.35f));
            }

            SphereCollider trigCol = root.AddComponent<SphereCollider>();
            trigCol.isTrigger = true;
            trigCol.radius = 4.6f;
            InteractableTrigger trig = root.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, "aydos_night_race_hub", "Çamtepe Gece Yarışı & Drift", 4.6f);
            trig.SetCustomPrompt("Çamtepe Gece Yarışları & Drift Kulübü (20:00+)", "Çamtepe Night Street Racing & Drift Club (20:00+)");
            WorldPlacementValidator.AuditBuilt("NightAutoMeet", root.transform);
        }

        private void SpawnShowroomTunerCar(Transform parent, string name, Vector3 localPos, Quaternion rot, Color paint, Material underglow)
        {
            GameObject c = new GameObject(name);
            c.transform.SetParent(parent, false);
            c.transform.localPosition = localPos;
            c.transform.localRotation = rot;

            Material bodyMat = MakeMat(paint);
            bodyMat.SetFloat("_Smoothness", 0.88f);
            if (bodyMat.HasProperty("_Metallic")) bodyMat.SetFloat("_Metallic", 0.42f);
            Material glassMat = MakeMat(new Color(0.06f, 0.09f, 0.14f));
            glassMat.SetFloat("_Smoothness", 0.94f);
            Material headMat = MakeMat(new Color(0.88f, 0.96f, 1.0f), new Color(0.75f, 0.92f, 1.0f) * 2.4f);
            Material tailMat = MakeMat(new Color(0.95f, 0.12f, 0.14f), new Color(1.0f, 0.10f, 0.12f) * 2.2f);

            // Real sculpted Blender car FBX (OW_CustomerCar) instead of primitive toy cubes!
            GameObject fbxCar = OurWorldModelLibrary.InstantiateModel("OW_CustomerCar", c.transform, Vector3.zero, Quaternion.identity, new Vector3(1.04f, 0.92f, 1.04f), removeColliders: true);
            if (fbxCar != null)
            {
                Renderer[] rends = fbxCar.GetComponentsInChildren<Renderer>(true);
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
                            ms[m] = bodyMat;
                            mod = true;
                        }
                        else if (mn.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 mn.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = glassMat;
                            mod = true;
                        }
                        else if (mn.IndexOf("Headlight", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = headMat;
                            mod = true;
                        }
                        else if (mn.IndexOf("Taillight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 mn.IndexOf("Brake", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = tailMat;
                            mod = true;
                        }
                    }
                    if (mod) rends[r].sharedMaterials = ms;
                }

                // Real sculpted Blender GT Wing Spoiler
                OurWorldModelLibrary.InstantiateModel("OW_CarSpoilerSport", c.transform, new Vector3(0f, 0.90f, -1.96f), Quaternion.identity, Vector3.one * 0.94f, removeColliders: true);
            }
            else
            {
                Material dark = MakeMat(new Color(0.10f, 0.12f, 0.16f));
                MakeBox(c.transform, "Body", new Vector3(0f, 0.56f, 0f), new Vector3(1.86f, 0.54f, 4.2f), bodyMat);
                MakeBox(c.transform, "Cabin", new Vector3(0f, 1.06f, -0.18f), new Vector3(1.56f, 0.48f, 2.0f), dark);
            }

            // Sleek low-profile neon underglow strip beneath chassis
            MakeBox(c.transform, "Underglow", new Vector3(0f, 0.08f, 0f), new Vector3(1.52f, 0.03f, 3.45f), underglow);
        }

        private static void MakeBox(Transform p, string n, Vector3 pos, Vector3 scl, Material m, bool solid = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scl;
            if (!solid) Destroy(go.GetComponent<Collider>());
            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = m;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig != null && trig.InteractableId == "aydos_night_race_hub")
            {
                OpenRaceMenu();
            }
        }

        public void OpenRaceMenu()
        {
            bool en = LocalizationService.IsEnglish;
            float hr = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 21f;
            bool isNightWindow = hr >= 20f || hr < 5f;
            if (_menuTimeNote != null)
            {
                _menuTimeNote.text = isNightWindow
                    ? (en ? $"🌙 Night Session Open ({Mathf.FloorToInt(hr):00}:00) — Engines warm!" : $"🌙 Gece Seansı Açık ({Mathf.FloorToInt(hr):00}:00) — Motorlar sıcak!")
                    : (en ? $"☀ Currently daytime ({Mathf.FloorToInt(hr):00}:00) — Starting a race automatically fast-forwards to 20:30 Night!" : $"☀ Şu an gündüz ({Mathf.FloorToInt(hr):00}:00) — Yarış başlatınca saat otomatik 20:30 geceye alınır!");
            }
            _menuModal.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
        }

        public void CloseRaceMenu()
        {
            if (_menuModal != null) _menuModal.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
        }

        public void StartNightEvent(NightRaceMode modeType)
        {
            if (IsRaceActive || modeType == NightRaceMode.None) return;
            if (!OurWorld.Automotive.RaceRules.Check(modeType == NightRaceMode.DriftChallenge ? "drift" : "street")) return;
            CloseRaceMenu();
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null) return;

            // Ensure player is in their tuned vehicle right on the Auto Meet start line!
            SedanVehicleController car = pm.IsDriving ? pm.CurrentVehicle : pm.PlayerSedan;
            if (car == null) car = FindAnyObjectByType<SedanVehicleController>();
            if (car == null) return;

            // Auto-repair & top up fuel for the race so your car never stalls or breaks down mid-race!
            VehicleDamageSystem dmg = car.GetComponent<VehicleDamageSystem>();
            dmg?.RepairFull();
            car.RepairVehicleCareVisuals();
            if (car.Fuel < 0.55f) car.SetFuel(1.0f);

            SaveManager sm = SaveManager.Instance;
            if (sm?.Data == null) return;
            _tier = Mathf.Clamp(sm.Data.nightRacesWon / 3, 0, 2);
            int fee = modeType == NightRaceMode.DriftChallenge ? 40 : CalculateRaceEntryFee(_tier);
            if (!sm.TrySpend(fee))
            {
                pm.RaiseStatusMessage(LocalizationService.IsEnglish ? $"Entry fee: {fee} ₺" : $"Katılım ücreti: {fee} ₺");
                return;
            }
            sm.Data.racingLastFee = fee;
            sm.Data.racingLastPrize = 0;
            sm.Data.racingLastScore = 0;
            sm.Save();
            _raceBody = car.GetComponent<Rigidbody>();
            _impactMonitor = car.GetComponent<RacingCollisionMonitor>();
            if (_impactMonitor == null) _impactMonitor = car.gameObject.AddComponent<RacingCollisionMonitor>();
            _impactMonitor.ConsumeImpact();
            _performance = 1f + 0.04f * sm.Data.carSuspensionStage + 0.03f * sm.Data.carTurboStage;
            _performance *= 1f - 0.25f * Mathf.Clamp01(sm.Data.vehicleCareTyreWear);
            _nextHud = _nextHeat = 0f;
            Quaternion startRot = Quaternion.Euler(0f, modeType == NightRaceMode.FatihNightSprint ? -90f : 90f, 0f);
            car.TeleportAndReset(SedanVehicleController.FindClearSpot(car, AutoMeetPos + new Vector3(0f, 0.25f, 2.5f), startRot), startRot);
            if (!pm.IsDriving) pm.TryEnterVehicle(car, snapCamera: true);
            if (!pm.IsDriving || pm.CurrentVehicle != car)
            {
                sm.AddMoney(fee);
                sm.Data.racingLastFee = 0;
                sm.Save();
                pm.RaiseStatusMessage(LocalizationService.IsEnglish ? "Enter your car to race." : "Yarışmak için aracına bin.");
                return;
            }

            // Set authentic night street-racing atmosphere (20:30) if daytime
            if (DayNightCycle.Instance != null)
            {
                float h = DayNightCycle.Instance.CurrentHour;
                if (h >= 5f && h < 20f) DayNightCycle.Instance.SetTimeOfDay(20.5f);
            }

            _mode = modeType;
            _raceTimer = 0f;
            _cpIndex = 1;
            _rivalFinished = false;

            if (modeType == NightRaceMode.DriftChallenge)
            {
                _driftScore = 0f;
                _driftPending = 0f;
                _driftCombo = 1f;
                _driftDecayTimer = 0f;
                _driftTimeLeft = 75f;
                _activeCourse = null;
                DestroyCheckpointAndRival();
            }
            else
            {
                _activeCourse = ClearCourse(modeType == NightRaceMode.AydosRival1v1 ? AydosCircuitWaypoints : FatihSprintWaypoints, car);
                SpawnCheckpointGate(_activeCourse[_cpIndex]);
                PhonePanelController.Instance?.SetCustomWaypoint(_activeCourse[_cpIndex]);

                SpawnRivalCar();
            }

            _raceHud.SetActive(true);
            GameFeelAudio.PlayMilestoneFanfare();
            bool en = LocalizationService.IsEnglish;
            pm.RaiseStatusMessage(modeType == NightRaceMode.DriftChallenge
                ? (en ? $"Drift: 75s · Fee {fee} ₺ · Prize up to 180 ₺" : $"Drift: 75 sn · Katılım {fee} ₺ · Ödül en çok 180 ₺")
                : (en ? $"Tier {_tier + 1} · Entry {fee} ₺ · Winner {PrizePool} ₺ · Traffic risks police heat"
                      : $"Seviye {_tier + 1} · Katılım {fee} ₺ · Kazanan {PrizePool} ₺ · Trafikte polis riski"));
        }

        /// <summary>
        /// Checkpoints are fixed points, but buildings are placed at runtime: Fatih sprint checkpoint 3 (-140, 118)
        /// sat inside an apartment block, so the sprint could never be finished. Shift any covered checkpoint to the
        /// nearest spot a car fits.
        /// </summary>
        private static Vector3[] ClearCourse(Vector3[] course, SedanVehicleController car)
        {
            var result = new Vector3[course.Length];
            for (int i = 0; i < course.Length; i++)
            {
                Vector3 next = course[(i + 1) % course.Length];
                Vector3 dir = next - course[i];
                dir.y = 0f;
                Quaternion rot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir) : Quaternion.identity;
                result[i] = i == 0 ? course[i] : SedanVehicleController.FindClearSpot(car, course[i], rot);
            }
            return result;
        }

        public void CancelActiveEvent()
        {
            _mode = NightRaceMode.None;
            DestroyCheckpointAndRival();
            if (_raceHud != null) _raceHud.SetActive(false);
        }

        private void DestroyCheckpointAndRival()
        {
            if (_checkpointGateGo != null) Destroy(_checkpointGateGo);
            if (_rivalCarGo != null) Destroy(_rivalCarGo);
            _checkpointGateGo = null;
            _rivalCarGo = null;
        }

        private void SpawnCheckpointGate(Vector3 pos)
        {
            if (_checkpointGateGo != null) { _checkpointGateGo.transform.position = pos; return; }
            Material neon = _gateMaterial;
            if (neon == null) _gateMaterial = neon = MakeMat(new Color(0.18f, 0.96f, 0.86f), new Color(0.16f, 0.92f, 0.82f) * 2.2f);
            _checkpointGateGo = new GameObject("NightRace_CheckpointGate");
            _checkpointGateGo.transform.SetParent(transform, false);
            _checkpointGateGo.transform.position = pos;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(_checkpointGateGo.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            ring.transform.localScale = new Vector3(7.5f, 0.08f, 7.5f);
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().sharedMaterial = neon;

            MakeBox(_checkpointGateGo.transform, "PylonL", new Vector3(-3.8f, 2.2f, 0f), new Vector3(0.32f, 4.4f, 0.32f), neon);
            MakeBox(_checkpointGateGo.transform, "PylonR", new Vector3( 3.8f, 2.2f, 0f), new Vector3(0.32f, 4.4f, 0.32f), neon);
        }

        private void SpawnRivalCar()
        {
            if (_rivalCarGo != null) Destroy(_rivalCarGo);
            _rivalCarGo = new GameObject("NightRace_RivalTuner");
            _rivalCarGo.transform.SetParent(transform, false);
            _rivalCarGo.transform.position = _activeCourse[0] - (_activeCourse[1] - _activeCourse[0]).normalized * 6f + Vector3.back * 2.2f; // beside the player, clear of the arch and the parked show cars
            _rivalCarGo.transform.rotation = Quaternion.LookRotation(_activeCourse[1] - _activeCourse[0]);

            WorldPhysicsSolidifier.EnsureBoxCollider(_rivalCarGo, new Vector3(0f, 0.72f, 0f), new Vector3(1.92f, 1.32f, 4.35f));
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(_rivalCarGo);

            Material mag = MakeMat(new Color(0.98f, 0.22f, 0.56f), new Color(0.96f, 0.18f, 0.50f) * 1.8f);
            SpawnShowroomTunerCar(_rivalCarGo.transform, "Visual", Vector3.zero, Quaternion.identity, new Color(0.86f, 0.10f, 0.24f), mag);
            _rivalWpIdx = 1;
            _rivalRig = _rivalCarGo.GetComponentInChildren<Vehicle.VehicleRig>();
            _rivalSpeed = 12.5f;
        }

        private void Update()
        {
            if (_mode == NightRaceMode.None) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.IsModalLocked) return;

            float dt = Time.deltaTime;
            _raceTimer += dt;
            if (!pm.IsDriving || pm.CurrentVehicle == null || _raceTimer > 150f)
            {
                pm.RaiseStatusMessage(LocalizationService.IsEnglish ? "Event forfeited" : "Yarış iptal edildi");
                CancelActiveEvent();
                return;
            }
            if (_raceBody != null && _raceTimer >= _nextHeat)
            {
                _nextHeat = _raceTimer + 2f;
                if (_raceBody.linearVelocity.sqrMagnitude > 196f)
                {
                    int count = Physics.OverlapSphereNonAlloc(pm.ActiveWorldPosition, 12f, _trafficHits, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count; i++)
                    {
                        Rigidbody other = _trafficHits[i].attachedRigidbody;
                        if (other == null || other == _raceBody || other.linearVelocity.sqrMagnitude < 1f) continue;
                        PoliceWantedSystem.Instance?.AddCrimeHeat(0.12f, pm.ActiveWorldPosition,
                            LocalizationService.IsEnglish ? "Street racing" : "Sokak yarışı");
                        break;
                    }
                }
            }

            if (_mode == NightRaceMode.DriftChallenge)
            {
                UpdateDriftChallenge(pm, dt);
                return;
            }

            // Update Rival Car on 1v1 circuit
            if (_rivalCarGo != null && !_rivalFinished && _activeCourse != null)
            {
                Vector3 rTarget = _activeCourse[_rivalWpIdx];
                if (_rivalWpIdx + 1 < _activeCourse.Length)
                {
                    Vector3 incoming = (rTarget - _activeCourse[_rivalWpIdx - 1]).normalized;
                    Vector3 outgoing = (_activeCourse[_rivalWpIdx + 1] - rTarget).normalized;
                    rTarget += (outgoing - incoming) * (1.2f + _tier * 0.5f);
                }
                Vector3 toT = rTarget - _rivalCarGo.transform.position;
                toT.y = 0f;
                if (toT.sqrMagnitude < 36f)
                {
                    _rivalWpIdx++;
                    if (_rivalWpIdx >= _activeCourse.Length) _rivalFinished = true;
                }
                else
                {
                    Quaternion desired = Quaternion.LookRotation(toT.normalized, Vector3.up);
                    _rivalCarGo.transform.rotation = Quaternion.Slerp(_rivalCarGo.transform.rotation, desired, dt * 4.5f);
                    float cornerFactor = Mathf.Clamp01(Vector3.Dot(_rivalCarGo.transform.forward, toT.normalized));
                    float bend = 1f;
                    if (_rivalWpIdx + 1 < _activeCourse.Length)
                    {
                        Vector3 exit = (_activeCourse[_rivalWpIdx + 1] - rTarget).normalized;
                        bend = Mathf.Lerp(0.5f, 1f, (Vector3.Dot(toT.normalized, exit) + 1f) * 0.5f);
                    }
                    float topSpeed = 17f + _tier * 3f;
                    float targetSpd = Mathf.Lerp(8f, topSpeed, cornerFactor);
                    if (toT.magnitude < 22f) targetSpd *= bend;
                    _rivalSpeed = Mathf.MoveTowards(_rivalSpeed, targetSpd, dt * 5f);

                    // Aggressive 1v1 street-racing squeeze when player pulls close alongside or behind!
                    Vector3 moveTarget = rTarget;
                    Vector3 pPos = pm.ActiveWorldPosition;
                    Vector3 toP = pPos - _rivalCarGo.transform.position;
                    toP.y = 0f;
                    float pDist = toP.magnitude;
                    if (pm.IsDriving && pDist > 1.8f && pDist < 15f)
                    {
                        Vector3 rFwd = _rivalCarGo.transform.forward;
                        Vector3 rRight = _rivalCarGo.transform.right;
                        float fwdGap = Vector3.Dot(toP, rFwd);
                        float latGap = Vector3.Dot(toP, rRight);
                        if (fwdGap >= -12f && fwdGap <= 4.5f && Mathf.Abs(latGap) < 5.5f)
                        {
                            float squeezeSide = latGap >= 0f ? 1f : -1f;
                            moveTarget += rRight * (squeezeSide * Mathf.Clamp(Mathf.Abs(latGap) - 1.95f, -1.6f, 2.2f));
                        }

                        // Physical door-to-door squeeze push against the player!
                        if (_raceBody != null && Mathf.Abs(fwdGap) < 4.0f && Mathf.Abs(latGap) < 2.25f)
                        {
                            float pushSign = latGap >= 0f ? 1f : -1f;
                            _raceBody.AddForce((rRight * pushSign + rFwd * 0.1f).normalized * (3.6f * dt * 8f), ForceMode.VelocityChange);
                        }
                    }

                    if (_rivalRig) _rivalRig.Roll(_rivalSpeed * dt);
                    Vector3 nextRPos = Vector3.MoveTowards(_rivalCarGo.transform.position, moveTarget, _rivalSpeed * dt);
                    _rivalCarGo.transform.position = nextRPos;
                }
            }

            // Check player checkpoint progress
            if (pm.IsDriving && _activeCourse != null && _cpIndex < _activeCourse.Length)
            {
                Vector3 d = pm.ActiveWorldPosition - _activeCourse[_cpIndex];
                d.y = 0f;
                if (d.sqrMagnitude <= 72f)
                {
                    GameFeelAudio.PlayCoinChime();
                    _cpIndex++;
                    if (_cpIndex >= _activeCourse.Length)
                    {
                        FinishCircuitRace();
                        return;
                    }
                    SpawnCheckpointGate(_activeCourse[_cpIndex]);
                    PhonePanelController.Instance?.SetCustomWaypoint(_activeCourse[_cpIndex]);
                }
            }

            if (_raceTimer < _nextHud) return;
            _nextHud = _raceTimer + 0.25f;
            bool en = LocalizationService.IsEnglish;
            int totalCp = _activeCourse != null ? _activeCourse.Length - 1 : 1;
            int passed = Mathf.Clamp(_cpIndex - 1, 0, totalCp);
            string rivalLine = _rivalCarGo != null
                ? (_rivalWpIdx > _cpIndex ? (en ? " · Pos: 2nd" : " · Sıra: 2.") : (en ? " · Pos: 1st!" : " · Sıra: 1.!"))
                : string.Empty;
            _raceHudTitle.text = _mode == NightRaceMode.AydosRival1v1
                ? (en ? "AYDOS 1v1 NIGHT RACE" : "AYDOS 1v1 GECE YARIŞI")
                : (en ? "FATIH NIGHT SPRINT" : "FATİH GECE SPRİNTİ");
            _raceHudStats.text = $"{passed}/{totalCp} CP   ·   {_raceTimer:0.0}s{rivalLine} · T{_tier + 1}";
        }

        private void UpdateDriftChallenge(PlayerModeController pm, float dt)
        {
            _driftTimeLeft -= dt;
            bool impact = _impactMonitor != null && _impactMonitor.ConsumeImpact();
            if (impact)
            {
                _driftPending = 0f;
                _driftCombo = 1f;
                _driftDecayTimer = 0f;
            }
            if (pm.IsDriving && pm.CurrentVehicle != null)
            {
                Rigidbody rb = _raceBody;
                if (rb != null)
                {
                    Vector3 vel = rb.linearVelocity;
                    vel.y = 0f;
                    float spd = vel.magnitude;
                    if (!impact && spd > 6.5f)
                    {
                        // Use the physics pose and horizontal velocity, both in world space.
                        Vector3 forward = rb.rotation * Vector3.forward;
                        forward.y = 0f;
                        float slipAngle = Vector3.Angle(forward, vel);
                        if (slipAngle > 14f && slipAngle < 82f)
                        {
                            float gain = (slipAngle * spd) * _performance * dt;
                            _driftPending += gain;
                            _driftCombo = Mathf.Min(4.0f, _driftCombo + dt * 0.35f);
                            _driftDecayTimer = 1.6f;
                        }
                    }
                }
            }

            if (_driftDecayTimer > 0f)
            {
                _driftDecayTimer -= dt;
                if (_driftDecayTimer <= 0f && _driftPending > 0f)
                {
                    _driftScore += _driftPending * _driftCombo;
                    _driftPending = 0f;
                    _driftCombo = 1f;
                    GameFeelAudio.PlayCoinChime();
                }
            }

            bool en = LocalizationService.IsEnglish;
            if (_raceTimer >= _nextHud)
            {
                _nextHud = _raceTimer + 0.25f;
            _raceHudTitle.text = en ? "AYDOS DRIFT CHALLENGE" : "AYDOS DRİFT MÜCADELESİ";
            _raceHudStats.text = en
                ? $"Score: {Mathf.RoundToInt(_driftScore + _driftPending * _driftCombo):N0}   ·   Combo: ×{_driftCombo:0.0}   ·   {Mathf.CeilToInt(Mathf.Max(0f, _driftTimeLeft))}s"
                : $"Skor: {Mathf.RoundToInt(_driftScore + _driftPending * _driftCombo):N0}   ·   Kombo: ×{_driftCombo:0.0}   ·   {Mathf.CeilToInt(Mathf.Max(0f, _driftTimeLeft))}sn";

            }

            if (_driftTimeLeft <= 0f)
            {
                _driftScore += _driftPending * _driftCombo;
                int finalScore = Mathf.RoundToInt(_driftScore);
                // Reward follows the score: a run without a single drift used to pay the 120 ₺ floor for free.
                int reward = CalculateDriftPrize(finalScore);
                SaveManager sm = SaveManager.Instance;
                if (sm != null && sm.Data != null)
                {
                    sm.Data.racingLastScore = finalScore;
                    sm.Data.racingLastPrize = reward;
                    if (finalScore > sm.Data.bestDriftScore) sm.Data.bestDriftScore = finalScore;
                    if (reward > 0) sm.AddMoney(reward);
                    OurWorld.Automotive.RaceRules.Record("drift", reward > 0 ? 1 : 2, reward);
                    sm.Save();
                }
                if (reward > 0)
                {
                    NeighborhoodReputation.AddReputation(45);
                    GameFeelAudio.PlayMilestoneFanfare();
                    pm.RaiseStatusMessage(en
                        ? $"🔥 DRIFT CHALLENGE DONE! Score: {finalScore:N0} pts · Reward: +{reward} ₺!"
                        : $"🔥 DRİFT MÜCADELESİ BİTTİ! Skor: {finalScore:N0} puan · Ödül: +{reward} ₺!");
                }
                else
                {
                    pm.RaiseStatusMessage(en
                        ? $"🔥 Drift challenge over: {finalScore:N0} pts — need 400+ for a reward. Hold handbrake in corners to chain drifts!"
                        : $"🔥 Drift mücadelesi bitti: {finalScore:N0} puan — ödül için en az 400 puan gerek. Virajda el frenini tutup drift zincirle!");
                }
                CancelActiveEvent();
            }
        }

        private void FinishCircuitRace()
        {
            bool won = !_rivalFinished;
            int reward = won ? PrizePool : EntryFee / 2;
            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.Data != null)
            {
                sm.Data.racingLastPrize = reward;
                if (won) sm.Data.nightRacesWon++;
                sm.AddMoney(reward);
                OurWorld.Automotive.RaceRules.Record("street", won ? 1 : 2, reward);
                sm.Save();
            }
            NeighborhoodReputation.AddReputation(won ? 55 : 20);
            GameFeelAudio.PlayMilestoneFanfare();
            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(won
                ? (en ? $"🏆 NIGHT RACE VICTORY ({_raceTimer:0.0}s)! Earned +{reward} ₺ & +55 Rep!" : $"🏆 GECE YARIŞI ZAFERİ ({_raceTimer:0.0}sn)! +{reward} ₺ & +55 Saygınlık!")
                : (en ? $"🏁 Finished 2nd ({_raceTimer:0.0}s) — Earned +{reward} ₺! Upgrade Turbo/Nitro at the Auto Service!" : $"🏁 2. Bitirdin ({_raceTimer:0.0}sn) — +{reward} ₺! Oto Servis'te Turbo/Nitro takıp tekrar dene!"));
            CancelActiveEvent();
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_NightRacing", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 166;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            RectTransform raceSafe = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            // --- Race Mode Picker Modal ---
            _menuModal = new GameObject("NightRaceScrim", typeof(RectTransform), typeof(Image));
            _menuModal.transform.SetParent(cGo.transform, false);
            RectTransform srt = (RectTransform)_menuModal.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            _menuModal.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform modalSafe = OurWorldUiKit.EnsureSafeAreaContainer(_menuModal.transform);
            GameObject card = new GameObject("RaceCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(modalSafe, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(820f, 560f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(0.96f, 0.24f, 0.62f, 0.55f));

            Text hdr = OurWorldUiKit.CreateText("Hdr", card.transform, "AYDOS GECE YARIŞLARI & DRİFT KULÜBÜ", 26, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            RectTransform hrt = hdr.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f); hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(28f, -20f); hrt.sizeDelta = new Vector2(-100f, 38f);

            _menuTimeNote = OurWorldUiKit.CreateText("TimeNote", card.transform, "", 16, FontStyle.Normal, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            RectTransform tnrt = _menuTimeNote.rectTransform;
            tnrt.anchorMin = new Vector2(0f, 1f); tnrt.anchorMax = new Vector2(1f, 1f); tnrt.pivot = new Vector2(0f, 1f);
            tnrt.anchoredPosition = new Vector2(28f, -60f); tnrt.sizeDelta = new Vector2(-56f, 28f);

            Button cl = OurWorldUiKit.CreateCircularIconButton("BtnClose", card.transform, OurWorldUiKit.IconClose, 44f, 18f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, CloseRaceMenu);
            RectTransform clrt = (RectTransform)cl.transform;
            clrt.anchorMin = clrt.anchorMax = clrt.pivot = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-22f, -20f);

            GameObject list = new GameObject("List", typeof(RectTransform));
            list.transform.SetParent(card.transform, false);
            RectTransform lrt = (RectTransform)list.transform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(26f, 24f); lrt.offsetMax = new Vector2(-26f, -104f);
            VerticalLayoutGroup vlg = list.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f; vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = true;

            bool en = LocalizationService.IsEnglish;
            AddModeRow(list.transform, OurWorldIconId.RaceFlag, new Color(0.98f, 0.24f, 0.56f),
                en ? "1v1 Çamtepe Curves Rival Race (60–110 ₺)" : "1v1 Çamtepe Virajları Rakip Yarışı (60–110 ₺)",
                en ? "Beat the Neon Tuner AI across 8 checkpoints at night!" : "8 kontrol noktasında Neon Rakip aracı geç!",
                () => StartNightEvent(NightRaceMode.AydosRival1v1));

            AddModeRow(list.transform, OurWorldIconId.GarageNitro, OurWorldUiKit.AccentTeal,
                en ? "Island Blvd High-Speed Night Sprint (60–110 ₺)" : "Ada Bulvarı Gece Hız Sprinti (60–110 ₺)",
                en ? "9 checkpoints against a tiered rival. Traffic raises police heat." : "9 kontrol noktasında seviyeli rakip. Trafik polis riskini artırır.",
                () => StartNightEvent(NightRaceMode.FatihNightSprint));

            AddModeRow(list.transform, OurWorldIconId.GarageTurbo, OurWorldUiKit.AccentGold,
                en ? "Çamtepe Drift Score Attack (75s · 40 ₺ entry)" : "Çamtepe Drift Puan Mücadelesi (75sn · 40 ₺ katılım)",
                en ? "Slide corners with handbrake to multiply ×4 drift combos!" : "Virajlarda yanlayarak ×4 drift kombosu kas ve rekor kır!",
                () => StartNightEvent(NightRaceMode.DriftChallenge));

            _menuModal.SetActive(false);

            // --- Live Race / Drift HUD ---
            _raceHud = new GameObject("NightRaceHud", typeof(RectTransform), typeof(Image));
            _raceHud.transform.SetParent(raceSafe, false);
            RectTransform rhrt = (RectTransform)_raceHud.transform;
            rhrt.anchorMin = rhrt.anchorMax = rhrt.pivot = new Vector2(0.5f, 1f);
            rhrt.anchoredPosition = new Vector2(0f, -78f); rhrt.sizeDelta = new Vector2(600f, 80f);
            OurWorldUiKit.ApplyRounded(_raceHud.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.06f, 0.08f, 0.15f, 0.92f));
            OurWorldUiKit.AddHairlineBorder(_raceHud.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(0.98f, 0.24f, 0.56f, 0.65f));
            OurWorldItemIcons.AttachLeftIconBadge(_raceHud.transform, OurWorldItemIcons.Get(OurWorldIconId.RaceFlag), 54f, 12f, new Color(0.98f, 0.24f, 0.56f, 0.55f));

            _raceHudTitle = OurWorldUiKit.CreateText("Title", _raceHud.transform, "", 17, FontStyle.Bold, new Color(0.98f, 0.42f, 0.72f), TextAnchor.MiddleLeft);
            RectTransform rht = _raceHudTitle.rectTransform;
            rht.anchorMin = new Vector2(0f, 0.52f); rht.anchorMax = new Vector2(1f, 1f);
            rht.offsetMin = new Vector2(78f, 0f); rht.offsetMax = new Vector2(-128f, -4f);

            _raceHudStats = OurWorldUiKit.CreateText("Stats", _raceHud.transform, "", 22, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            RectTransform rhs = _raceHudStats.rectTransform;
            rhs.anchorMin = new Vector2(0f, 0f); rhs.anchorMax = new Vector2(1f, 0.56f);
            rhs.offsetMin = new Vector2(78f, 4f); rhs.offsetMax = new Vector2(-128f, 0f);

            Button exitRace = OurWorldUiKit.CreatePillButton("BtnCancelRace", _raceHud.transform, "Çık", 18,
                new Color(0.56f, 0.18f, 0.18f), Color.white, Color.clear, out _, CancelActiveEvent);
            RectTransform exrt = (RectTransform)exitRace.transform;
            exrt.anchorMin = exrt.anchorMax = exrt.pivot = new Vector2(1f, 0.5f);
            exrt.anchoredPosition = new Vector2(-12f, 0f); exrt.sizeDelta = new Vector2(108f, 52f);
            _raceHud.SetActive(false);
        }

        private static void AddModeRow(Transform parent, OurWorldIconId icon, Color accent, string title, string desc, Action onClick)
        {
            GameObject row = new GameObject("RaceModeRow", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(parent, false);
            Image bg = OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg);
            OurWorldUiKit.AddHairlineBorder(row.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(accent.r, accent.g, accent.b, 0.45f));
            OurWorldItemIcons.AttachLeftIconBadge(row.transform, OurWorldItemIcons.Get(icon), 72f, 16f, accent);

            Text t = OurWorldUiKit.CreateStretchText("Label", row.transform,
                $"<b>{title}</b>\n<size=16><color=#B8CBD9>{desc}</color></size>",
                21, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, 102f, 8f);
            t.supportRichText = true;

            Button btn = row.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());
        }
    }
}
