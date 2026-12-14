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
    /// <summary>
    /// Pillar 5: Aydos Castle & Rooftop Parkour Courses + 8 Phone Camera Photography Quests:
    /// - 3 physical 3D Parkour courses (Aydos Castle Climb, Hamidiye Rooftops, Atlas Mall Skywalk) with
    ///   solid stepping ledges, glowing checkpoint rings, live timer HUD & fall-rescue respawn.
    /// - 8 Photography Quests evaluated live via the real Main Camera frustum & distance right from Photo Mode!
    /// </summary>
    public sealed class ParkourAndPhotoQuestManager : MonoBehaviour
    {
        public static ParkourAndPhotoQuestManager Instance { get; private set; }

        public struct ParkourCourseDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public string DescTr;
            public string DescEn;
            public int RewardTl;
            public Vector3 StartPos;
            public Vector3[] Platforms;
        }

        public struct PhotoQuestDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public string HintTr;
            public string HintEn;
            public Vector3 SubjectPos;
            public float MaxDist;
            public bool SpecialCar;
            public bool SpecialPet;
            public bool SpecialNight;
            public OurWorldIconId IconId;
        }

        public static readonly ParkourCourseDef[] ParkourCourses =
        {
            new ParkourCourseDef
            {
                Id = "pk_aydos_castle",
                NameTr = "Tarihi Fener Kalesi Tırmanış Parkuru",
                NameEn = "Historic Fener Castle Climb Parkour",
                DescTr = "Kale surları boyunca 8 taş basamaktan zirve bayrağına çık (+300 ₺)",
                DescEn = "Scale 8 ascending stone fortress ledges up to the summit flag (+300 ₺)",
                RewardTl = 300,
                StartPos = new Vector3(236f, 0.25f, -138f),
                Platforms = new[]
                {
                    new Vector3(237.8f, 0.72f, -135.6f),
                    new Vector3(239.8f, 1.48f, -133.4f),
                    new Vector3(241.9f, 2.24f, -131.2f),
                    new Vector3(244.0f, 3.00f, -129.0f),
                    new Vector3(245.8f, 3.76f, -126.5f),
                    new Vector3(244.2f, 4.52f, -123.9f),
                    new Vector3(242.0f, 5.28f, -121.8f),
                    new Vector3(239.5f, 6.04f, -120.5f)
                }
            },
            new ParkourCourseDef
            {
                Id = "pk_hamidiye_rooftops",
                NameTr = "Çınarlı Çatı & İskele Parkuru",
                NameEn = "Çınarlı Rooftop & Scaffold Parkour",
                DescTr = "Selman Sokağı üstünde 8 iskele & çatı atlayışı (+320 ₺)",
                DescEn = "Leap across 8 elevated rooftop scaffolds above Selman St. (+320 ₺)",
                RewardTl = 320,
                StartPos = new Vector3(-46f, 0.25f, 12f),
                Platforms = new[]
                {
                    new Vector3(-43.8f, 0.72f, 14.0f),
                    new Vector3(-41.2f, 1.48f, 15.6f),
                    new Vector3(-38.3f, 2.24f, 16.8f),
                    new Vector3(-35.3f, 3.00f, 16.5f),
                    new Vector3(-32.3f, 3.76f, 16.0f),
                    new Vector3(-29.3f, 4.52f, 16.6f),
                    new Vector3(-26.3f, 5.28f, 17.4f),
                    new Vector3(-23.2f, 6.04f, 17.0f)
                }
            },
            new ParkourCourseDef
            {
                Id = "pk_atlas_skywalk",
                NameTr = "Kuzey Plaza AVM Gökyüzü Parkuru",
                NameEn = "Kuzey Plaza Mall Skywalk Parkour",
                DescTr = "AVM meydanında 6 turkuaz gökyüzü platformu (+280 ₺)",
                DescEn = "Sprint across 6 turquoise sky platforms by Kuzey Plaza Mall (+280 ₺)",
                RewardTl = 280,
                // East grassy verge, completely clear of P8 parking bay, entrance and İETT bus shelter.
                StartPos = new Vector3(-91.5f, 0.25f, -53.3f),
                Platforms = new[]
                {
                    new Vector3(-91.5f, 0.72f, -56.45f),
                    new Vector3(-90.6f, 1.48f, -59.45f),
                    new Vector3(-91.0f, 2.24f, -62.55f),
                    new Vector3(-90.2f, 3.00f, -65.5f),
                    new Vector3(-91.0f, 3.76f, -68.55f),
                    new Vector3(-90.4f, 4.52f, -71.9f)
                }
            }
        };

        public static readonly PhotoQuestDef[] PhotoQuests =
        {
            new PhotoQuestDef { Id = "photo_clocktower", NameTr = "Fatih Saat Kulesi", NameEn = "Fatih Clock Tower", HintTr = "Saat Kulesi Meydanı'nda kuleyi kadraja al", HintEn = "Frame the Clock Tower at Fatih Plaza", SubjectPos = new Vector3(0f, 6f, 138f), MaxDist = 52f, IconId = OurWorldIconId.CameraPhoto },
            new PhotoQuestDef { Id = "photo_lake",       NameTr = "Sultanbeyli Göleti", NameEn = "Sultanbeyli Lake", HintTr = "Gölet iskelesinden su ve kuğuları çek", HintEn = "Snap the turquoise lake from the pier", SubjectPos = new Vector3(-196f, 1f, 0f), MaxDist = 64f, IconId = OurWorldIconId.Speedboat },
            new PhotoQuestDef { Id = "photo_castle",     NameTr = "Tarihi Aydos Kalesi", NameEn = "Historic Aydos Castle", HintTr = "Turgut Reis'te Aydos Kalesi'ni fotoğrafla", HintEn = "Capture historic Aydos Castle", SubjectPos = new Vector3(244f, 5f, -124f), MaxDist = 72f, IconId = OurWorldIconId.ParkourBoot },
            new PhotoQuestDef { Id = "photo_mall",       NameTr = "5 Katlı Atlas AVM", NameEn = "5-Level Atlas Mall", HintTr = "Hamidiye Atlas AVM ön meydanından çek", HintEn = "Shoot Hamidiye Atlas Mall facade", SubjectPos = new Vector3(-116f, 9f, -38f), MaxDist = 68f, IconId = OurWorldIconId.BusinessShop },
            new PhotoQuestDef { Id = "photo_farm",       NameTr = "Aydos Çiftliği", NameEn = "Aydos Farm Valley", HintTr = "Aydos Yeşil Vadi Çiftliği'ni fotoğrafla", HintEn = "Capture Aydos Farm windmill & crops", SubjectPos = new Vector3(168f, 3f, 0f), MaxDist = 65f, IconId = OurWorldIconId.FarmSunflower },
            new PhotoQuestDef { Id = "photo_car",        NameTr = "Otomobil & Modifiye", NameEn = "Car & Tuning Shot", HintTr = "Herhangi bir arabanın yakın çekimini al", HintEn = "Snap a close-up of any car", SpecialCar = true, MaxDist = 22f, IconId = OurWorldIconId.CarCoupe },
            new PhotoQuestDef { Id = "photo_pet",        NameTr = "Evcil Hayvan / Dost", NameEn = "Pet or Street Animal", HintTr = "Evcil hayvanının veya sokak kedisinin fotosu", HintEn = "Photo of your pet or a street cat/dog", SpecialPet = true, MaxDist = 24f, IconId = OurWorldIconId.PetDog },
            new PhotoQuestDef { Id = "photo_night",      NameTr = "Gece İstanbul Işıkları", NameEn = "Istanbul Night Lights", HintTr = "Akşam/Gece saatlerinde (18:30+) fotoğraf çek", HintEn = "Take any scenic shot at night (18:30+)", SpecialNight = true, MaxDist = 999f, IconId = OurWorldIconId.RaceFlag }
        };

        public bool IsParkourActive => _activeCourseIdx >= 0;

        private int _activeCourseIdx = -1;
        private int _cpIdx;
        private float _courseTimer;
        private GameObject _activeRingGo;
        private readonly List<Material> _mats = new List<Material>(8);

        private Canvas _canvas;
        private GameObject _pkHud;
        private Text _pkHudText;
        private Image _shutterFlash;
        private float _flashAlpha;
        private bool _subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_ParkourAndPhotoQuests");
            go.AddComponent<ParkourAndPhotoQuestManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildParkourStructures();
            BuildHud();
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

        private void BuildParkourStructures()
        {
            Material[] courseMats =
            {
                MakeMat(new Color(0.74f, 0.68f, 0.58f)), // Fortress stone
                MakeMat(new Color(0.86f, 0.54f, 0.22f)), // Construction scaffold timber
                MakeMat(new Color(0.16f, 0.80f, 0.78f), new Color(0.10f, 0.50f, 0.52f) * 0.4f) // Skywalk glass/teal
            };
            Material pillarMat = MakeMat(new Color(0.18f, 0.22f, 0.28f));
            Material goldFlag = MakeMat(new Color(0.98f, 0.78f, 0.20f), new Color(0.95f, 0.72f, 0.16f) * 1.1f);

            for (int c = 0; c < ParkourCourses.Length; c++)
            {
                ParkourCourseDef def = ParkourCourses[c];
                GameObject root = new GameObject($"ParkourCourse_{def.Id}");
                root.transform.SetParent(transform, false);

                // Start Pylon + Trigger
                GameObject startGo = new GameObject($"Start_{def.Id}");
                startGo.transform.SetParent(root.transform, false);
                startGo.transform.position = def.StartPos;

                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.transform.SetParent(startGo.transform, false);
                post.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                post.transform.localScale = new Vector3(0.22f, 1.35f, 0.22f);
                post.GetComponent<Renderer>().sharedMaterial = pillarMat;

                GameObject banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
                banner.transform.SetParent(startGo.transform, false);
                banner.transform.localPosition = new Vector3(0f, 2.55f, 0f);
                banner.transform.localScale = new Vector3(1.5f, 0.65f, 0.16f);
                Destroy(banner.GetComponent<Collider>());
                banner.GetComponent<Renderer>().sharedMaterial = goldFlag;

                SphereCollider sc = startGo.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 3.0f;
                InteractableTrigger trig = startGo.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, def.Id, def.NameTr, 3.2f);
                trig.SetCustomPrompt($"Parkuru Başlat: {def.NameTr} (+{def.RewardTl} ₺)", $"Start Parkour: {def.NameEn} (+{def.RewardTl} ₺)");

                // Solid walkable jumping platforms!
                for (int p = 0; p < def.Platforms.Length; p++)
                {
                    Vector3 pos = def.Platforms[p];
                    GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pad.name = $"Pad_{c}_{p}";
                    pad.transform.SetParent(root.transform, false);
                    pad.transform.position = pos;
                    pad.transform.localScale = p == def.Platforms.Length - 1
                        ? new Vector3(3.6f, 0.36f, 3.6f)
                        : new Vector3(2.85f, 0.32f, 2.85f);
                    pad.GetComponent<Renderer>().sharedMaterial = p == def.Platforms.Length - 1 ? goldFlag : courseMats[c];

                    // Grounded support column beneath each platform so nothing looks awkwardly unanchored
                    GameObject leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    leg.transform.SetParent(root.transform, false);
                    leg.transform.position = new Vector3(pos.x, pos.y * 0.5f, pos.z);
                    leg.transform.localScale = new Vector3(0.26f, pos.y * 0.5f, 0.26f);
                    Destroy(leg.GetComponent<Collider>());
                    leg.GetComponent<Renderer>().sharedMaterial = pillarMat;
                }
            }
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            for (int i = 0; i < ParkourCourses.Length; i++)
            {
                if (trig.InteractableId == ParkourCourses[i].Id)
                {
                    StartParkourCourse(i);
                    return;
                }
            }
        }

        public static bool IsParkourCompleted(string id)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null && d.completedParkourIds != null && d.completedParkourIds.Contains(id);
        }

        public static bool IsPhotoCompleted(string id)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null && d.completedPhotoQuestIds != null && d.completedPhotoQuestIds.Contains(id);
        }

        public static int CompletedParkourCount =>
            SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.completedParkourIds != null
                ? SaveManager.Instance.Data.completedParkourIds.Count : 0;

        public static int CompletedPhotoCount =>
            SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.completedPhotoQuestIds != null
                ? SaveManager.Instance.Data.completedPhotoQuestIds.Count : 0;

        public void StartParkourCourse(int courseIdx)
        {
            if (courseIdx < 0 || courseIdx >= ParkourCourses.Length) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null) return;

            if (pm.IsDriving) pm.TryExitVehicle();
            ParkourCourseDef def = ParkourCourses[courseIdx];
            pm.FootController.TeleportTo(def.StartPos + Vector3.up * 0.15f, Quaternion.LookRotation((def.Platforms[0] - def.StartPos).normalized, Vector3.up));

            _activeCourseIdx = courseIdx;
            _cpIdx = 0;
            _courseTimer = 0f;
            SpawnCheckpointRing(def.Platforms[0] + Vector3.up * 0.9f);
            PhonePanelController.Instance?.SetCustomWaypoint(def.Platforms[0]);
            _pkHud.SetActive(true);
            GameFeelAudio.PlayMilestoneFanfare();

            bool en = LocalizationService.IsEnglish;
            pm.RaiseStatusMessage(en
                ? $"🏃 PARKOUR STARTED: {def.NameEn}! Jump across all {def.Platforms.Length} platforms!"
                : $"🏃 PARKUR BAŞLADI: {def.NameTr}! {def.Platforms.Length} platformu atlayarak zirveye çık!");
        }

        public void CancelParkour()
        {
            _activeCourseIdx = -1;
            if (_activeRingGo != null) Destroy(_activeRingGo);
            if (_pkHud != null) _pkHud.SetActive(false);
        }

        public void RespawnAtLastParkourPad()
        {
            if (_activeCourseIdx < 0) return;
            ParkourCourseDef def = ParkourCourses[_activeCourseIdx];
            Vector3 safe = _cpIdx > 0 ? def.Platforms[_cpIdx - 1] + Vector3.up * 0.45f : def.StartPos + Vector3.up * 0.2f;
            PlayerModeController.Instance?.FootController?.TeleportTo(safe, Quaternion.identity);
        }

        private void SpawnCheckpointRing(Vector3 pos)
        {
            if (_activeRingGo != null) Destroy(_activeRingGo);
            _activeRingGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _activeRingGo.name = "ParkourCheckpointRing";
            _activeRingGo.transform.SetParent(transform, false);
            _activeRingGo.transform.position = pos;
            _activeRingGo.transform.localScale = new Vector3(1.9f, 0.12f, 1.9f);
            Destroy(_activeRingGo.GetComponent<Collider>());
            _activeRingGo.GetComponent<Renderer>().sharedMaterial = MakeMat(new Color(1f, 0.82f, 0.18f), new Color(1f, 0.78f, 0.14f) * 2.0f);
        }

        private void Update()
        {
            if (_flashAlpha > 0f && _shutterFlash != null)
            {
                _flashAlpha = Mathf.Max(0f, _flashAlpha - Time.unscaledDeltaTime * 2.8f);
                _shutterFlash.color = new Color(1f, 1f, 1f, _flashAlpha);
            }

            if (_activeCourseIdx < 0) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.IsModalLocked) return;

            _courseTimer += Time.deltaTime;
            ParkourCourseDef def = ParkourCourses[_activeCourseIdx];
            Vector3 target = def.Platforms[_cpIdx];

            if (_activeRingGo != null)
            {
                _activeRingGo.transform.position = target + new Vector3(0f, 0.85f + Mathf.Sin(Time.time * 4f) * 0.15f, 0f);
            }

            Vector3 pPos = pm.ActiveWorldPosition;
            Vector3 d = pPos - target;
            d.y = 0f;
            if (d.sqrMagnitude <= 4.2f && Mathf.Abs(pPos.y - target.y) <= 2.2f)
            {
                GameFeelAudio.PlayCoinChime();
                _cpIdx++;
                if (_cpIdx >= def.Platforms.Length)
                {
                    CompleteParkour(def);
                    return;
                }
                SpawnCheckpointRing(def.Platforms[_cpIdx] + Vector3.up * 0.9f);
                PhonePanelController.Instance?.SetCustomWaypoint(def.Platforms[_cpIdx]);
            }

            bool en = LocalizationService.IsEnglish;
            _pkHudText.text = en
                ? $"<b>{def.NameEn}</b>\nPlatform {_cpIdx}/{def.Platforms.Length} · {_courseTimer:0.0}s"
                : $"<b>{def.NameTr}</b>\nPlatform {_cpIdx}/{def.Platforms.Length} · {_courseTimer:0.0}sn";
        }

        private void CompleteParkour(ParkourCourseDef def)
        {
            float finTime = _courseTimer;
            CancelParkour();

            SaveManager sm = SaveManager.Instance;
            bool firstTime = !IsParkourCompleted(def.Id);
            int reward = firstTime ? def.RewardTl : Mathf.RoundToInt(def.RewardTl * 0.4f);
            if (sm != null && sm.Data != null)
            {
                if (sm.Data.completedParkourIds == null) sm.Data.completedParkourIds = new List<string>();
                if (firstTime) sm.Data.completedParkourIds.Add(def.Id);
                sm.AddMoney(reward);
                sm.Save();
            }
            NeighborhoodReputation.AddReputation(firstTime ? 60 : 20);
            GameFeelAudio.PlayMilestoneFanfare();
            GameFeelAudio.SpawnBurst(def.Platforms[def.Platforms.Length - 1] + Vector3.up * 1.2f, new Color(1f, 0.84f, 0.20f), 22, 0.95f);
            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"🏆 PARKOUR COMPLETE ({finTime:0.0}s)! {def.NameEn} · +{reward} ₺!"
                : $"🏆 PARKUR TAMAMLANDI ({finTime:0.0}sn)! {def.NameTr} · +{reward} ₺!");
        }

        // =====================================================================
        // PHONE CAMERA PHOTOGRAPHY QUEST EVALUATION
        // =====================================================================
        public void CapturePhotoQuestShot()
        {
            _flashAlpha = 0.88f;
            GameFeelAudio.PlayUiClick();

            Camera cam = Camera.main;
            PlayerModeController pm = PlayerModeController.Instance;
            if (cam == null || pm == null) return;

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
            bool en = LocalizationService.IsEnglish;

            for (int i = 0; i < PhotoQuests.Length; i++)
            {
                PhotoQuestDef q = PhotoQuests[i];
                if (IsPhotoCompleted(q.Id)) continue;

                bool matched = false;
                if (q.SpecialNight)
                {
                    matched = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
                }
                else if (q.SpecialCar)
                {
                    SedanVehicleController[] cars = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude);
                    for (int c = 0; c < cars.Length; c++)
                    {
                        if (IsInCameraFrame(camPos, camFwd, cars[c].transform.position + Vector3.up * 0.8f, q.MaxDist))
                        {
                            matched = true;
                            break;
                        }
                    }
                }
                else if (q.SpecialPet)
                {
                    if (PetCompanionManager.Instance != null && PetCompanionManager.Instance.HasPet)
                    {
                        matched = true;
                    }
                    else
                    {
                        StreetCatController[] cats = FindObjectsByType<StreetCatController>(FindObjectsInactive.Exclude);
                        for (int k = 0; k < cats.Length; k++)
                        {
                            if (IsInCameraFrame(camPos, camFwd, cats[k].transform.position, q.MaxDist)) { matched = true; break; }
                        }
                    }
                }
                else
                {
                    matched = IsInCameraFrame(camPos, camFwd, q.SubjectPos, q.MaxDist);
                }

                if (matched)
                {
                    SaveManager sm = SaveManager.Instance;
                    if (sm != null && sm.Data != null)
                    {
                        if (sm.Data.completedPhotoQuestIds == null) sm.Data.completedPhotoQuestIds = new List<string>();
                        sm.Data.completedPhotoQuestIds.Add(q.Id);
                        sm.AddMoney(120);
                        sm.Save();
                    }
                    NeighborhoodReputation.AddReputation(25);
                    GameFeelAudio.PlayMilestoneFanfare();
                    string nm = en ? q.NameEn : q.NameTr;
                    pm.RaiseStatusMessage(en
                        ? $"📸 PHOTO QUEST COMPLETE: {nm}! ({CompletedPhotoCount}/{PhotoQuests.Length}) · +120 ₺ & +25 Rep!"
                        : $"📸 FOTOĞRAF GÖREVİ TAMAM: {nm}! ({CompletedPhotoCount}/{PhotoQuests.Length}) · +120 ₺ & +25 Saygınlık!");
                    return;
                }
            }

            pm.RaiseStatusMessage(en
                ? "📸 Nice shot! Aim at Clock Tower, Lake, Fener Castle, Mall, Farm, a Car, a Pet, or Night skyline for Photo Rewards!"
                : "📸 Harika kare! Ödüllü fotoğraf görevleri için Saat Kulesi, Gölet, Fener Kalesi, AVM, Çiftlik, Araba, Evcil Hayvan veya Gece manzarasını çek!");
        }

        private static bool IsInCameraFrame(Vector3 camPos, Vector3 camFwd, Vector3 targetPos, float maxDist)
        {
            Vector3 to = targetPos - camPos;
            float dist = to.magnitude;
            if (dist > maxDist || dist < 0.5f) return false;
            return Vector3.Dot(camFwd, to / dist) >= 0.45f;
        }

        private void BuildHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_ParkourAndPhoto", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 172;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            RectTransform pkSafe = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            // Camera White Shutter Flash
            GameObject fl = new GameObject("ShutterFlash", typeof(RectTransform), typeof(Image));
            fl.transform.SetParent(cGo.transform, false);
            RectTransform frt = (RectTransform)fl.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            _shutterFlash = fl.GetComponent<Image>();
            _shutterFlash.color = new Color(1f, 1f, 1f, 0f);
            _shutterFlash.raycastTarget = false;

            // Parkour Live HUD
            _pkHud = new GameObject("ParkourHud", typeof(RectTransform), typeof(Image));
            _pkHud.transform.SetParent(pkSafe, false);
            RectTransform rt = (RectTransform)_pkHud.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -78f); rt.sizeDelta = new Vector2(640f, 80f);
            OurWorldUiKit.ApplyRounded(_pkHud.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.05f, 0.09f, 0.16f, 0.92f));
            OurWorldUiKit.AddHairlineBorder(_pkHud.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.AccentGold);
            OurWorldItemIcons.AttachLeftIconBadge(_pkHud.transform, OurWorldItemIcons.Get(OurWorldIconId.ParkourBoot), 54f, 12f, OurWorldUiKit.AccentGold);

            _pkHudText = OurWorldUiKit.CreateStretchText("PkTxt", _pkHud.transform, "", 18, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft, 78f, 6f);
            _pkHudText.supportRichText = true;
            _pkHudText.rectTransform.offsetMax = new Vector2(-264f, -6f);

            bool en = LocalizationService.IsEnglish;
            Button retry = OurWorldUiKit.CreatePillButton("BtnPkRespawn", _pkHud.transform, en ? "Checkpoint" : "Son Pad", 16,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _, RespawnAtLastParkourPad);
            RectTransform rrt = (RectTransform)retry.transform;
            rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(1f, 0.5f);
            rrt.anchoredPosition = new Vector2(-124f, 0f); rrt.sizeDelta = new Vector2(130f, 52f);

            Button stop = OurWorldUiKit.CreatePillButton("BtnPkStop", _pkHud.transform, en ? "Exit" : "Çık", 16,
                new Color(0.56f, 0.18f, 0.18f), Color.white, Color.clear, out _, CancelParkour);
            RectTransform strt = (RectTransform)stop.transform;
            strt.anchorMin = strt.anchorMax = strt.pivot = new Vector2(1f, 0.5f);
            strt.anchoredPosition = new Vector2(-12f, 0f); strt.sizeDelta = new Vector2(102f, 52f);
            _pkHud.SetActive(false);
        }
    }
}
