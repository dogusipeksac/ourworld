using System;
using System.Collections;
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
    /// Istanbul Transit & Dolmuş Systems (Pillar 1):
    /// 1. Working M5 Sultanbeyli Metro Line across 4 real stations (Mehmet Akif M5, Hasanpaşa M5,
    ///    Saat Kulesi Merkez, Abdurrahmangazi Meydan) with illustrated Station Picker modal & train transit animation.
    /// 2. Classic Istanbul Blue-White Dolmuş Minibus Driver Shift:
    ///    - Drive a 6-stop loop picking up waiting passengers at glowing blue shelters.
    ///    - Interactive 1-tap "Para Üstü Ver" (Give Change) mini-challenge for authentic Istanbul dolmuş tips!
    /// </summary>
    public sealed class TransitAndDolmusManager : MonoBehaviour
    {
        public static TransitAndDolmusManager Instance { get; private set; }

        public struct MetroStationDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public string SubtitleTr;
            public string SubtitleEn;
            public Vector3 KioskPos;
            public Vector3 ArrivalPos;
        }

        public static readonly MetroStationDef[] MetroStations =
        {
            new MetroStationDef
            {
                Id = "metro_mehmetakif", NameTr = "M5 Sultanbeyli Merkez (Mehmet Akif)", NameEn = "M5 Sultanbeyli Central (Mehmet Akif)",
                SubtitleTr = "Erdoğan Cd. & M5 Ana İstasyon", SubtitleEn = "Erdoğan Ave & Main M5 Hub",
                KioskPos = new Vector3(-6f, 0.15f, 252f), ArrivalPos = new Vector3(-6f, 0.2f, 248f)
            },
            new MetroStationDef
            {
                Id = "metro_hasanpasa", NameTr = "M5 Hasanpaşa & Millet Parkı", NameEn = "M5 Hasanpaşa & Millet Park",
                SubtitleTr = "Millet Parkı & Kuzeybatı Hat", SubtitleEn = "Millet Park & NW Line",
                KioskPos = new Vector3(-180f, 0.15f, 186f), ArrivalPos = new Vector3(-176f, 0.2f, 184f)
            },
            new MetroStationDef
            {
                Id = "metro_saatkulesi", NameTr = "M5 Hamidiye · Saat Kulesi", NameEn = "M5 Hamidiye · Clock Tower",
                SubtitleTr = "Ada Bulvarı & Mahalle Merkezi", SubtitleEn = "Island Blvd & Town Center",
                KioskPos = new Vector3(14f, 0.15f, 134f), ArrivalPos = new Vector3(10f, 0.2f, 130f)
            },
            new MetroStationDef
            {
                Id = "metro_abdurrahmangazi", NameTr = "M5 Abdurrahmangazi Meydan", NameEn = "M5 Abdurrahmangazi Square",
                SubtitleTr = "Kent Meydanı & Belediye", SubtitleEn = "City Square & Municipality",
                KioskPos = new Vector3(172f, 0.15f, 186f), ArrivalPos = new Vector3(168f, 0.2f, 182f)
            }
        };

        private struct DolmusStopDef
        {
            public string NameTr;
            public string NameEn;
            public Vector3 Pos;
        }

        private static readonly DolmusStopDef[] DolmusStops =
        {
            new DolmusStopDef { NameTr = "Fatih Saat Kulesi Durağı",   NameEn = "Clock Tower Stop",          Pos = new Vector3(  16f, 0.15f, 126f) },
            new DolmusStopDef { NameTr = "Selman Sokağı · Bakkal Önü", NameEn = "Selman St. · Market",       Pos = new Vector3(   4f, 0.15f,   8f) },
            new DolmusStopDef { NameTr = "Kuzey Plaza AVM Kapısı",  NameEn = "Kuzey Plaza Mall Gate",  Pos = new Vector3(-116f, 0.15f, -58f) },
            new DolmusStopDef { NameTr = "Taşköprü Semt Pazarı",     NameEn = "Taşköprü Open Market",    Pos = new Vector3(-176f, 0.15f,-174f) },
            new DolmusStopDef { NameTr = "Büyük Meydan Meydanı",    NameEn = "Büyük Meydan Square",    Pos = new Vector3( 172f, 0.15f, 180f) },
            new DolmusStopDef { NameTr = "M5 Rüzgarlı Son Durak",   NameEn = "M5 Rüzgarlı Terminal",   Pos = new Vector3( -12f, 0.15f, 266f) }
        };

        private const int MetroFareTl = 15;
        private const int DolmusFareTl = 15;

        public TransportShift DolmusShift { get; } = new TransportShift();
        public Vector3 DolmusTarget => DolmusStops[_stopIdx].Pos;
        public bool WaitingForChange => _waitingForChange;
        public int ExpectedChange => _expectedChange;
        private float _fillUntil;
        private const int DolmusCapacity = 8;
        public bool IsDolmusShiftActive { get; private set; }
        public int DolmusCurrentStopIndex => _stopIdx;
        public int DolmusOnboardCount => _onboardCount;

        private int _stopIdx;
        private int _stopsCompleted;
        private int _onboardCount;
        private int _shiftEarned, _terminalFare;
        private GameObject _stopBeaconGo;
        private GameObject _dolmusHatGo;
        private SedanVehicleController _dolmusVehicle;

        // Metro Station Picker UI & Dolmuş Change-Giving Mini-HUD
        private Canvas _canvas;
        private GameObject _metroModal;
        private RectTransform _metroList;
        private int _currentMetroIdx = -1;
        private GameObject _metroRideOverlay;
        private Text _metroRideText;
        private Image _metroRideBar;

        private GameObject _dolmusHud;
        private Text _dolmusHudText;
        private GameObject _changeModal;
        private Text _changePromptText;
        private readonly Button[] _changeBtns = new Button[3];
        private readonly Text[] _changeBtnLabels = new Text[3];
        private int _expectedChange;
        private int _pendingBoarders;
        private bool _waitingForChange;

        private bool _subscribed;
        private readonly List<Material> _mats = new List<Material>(8);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_TransitAndDolmus");
            go.AddComponent<TransitAndDolmusManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildWorldKiosks();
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
            DolmusShift.EndTracking();
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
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

        private void BuildWorldKiosks()
        {
            Material metroRed = MakeMat(new Color(0.86f, 0.14f, 0.18f), new Color(0.65f, 0.08f, 0.10f) * 0.6f);
            Material darkSteel = MakeMat(new Color(0.14f, 0.18f, 0.24f));
            Material dolmusBlue = MakeMat(new Color(0.12f, 0.54f, 0.92f), new Color(0.10f, 0.44f, 0.85f) * 0.6f);
            Material goldMat = MakeMat(new Color(0.98f, 0.78f, 0.22f), new Color(0.95f, 0.72f, 0.18f) * 0.7f);

            // 1. Place M5 Metro Turnstile Kiosks at all 4 Stations
            for (int i = 0; i < MetroStations.Length; i++)
            {
                MetroStationDef st = MetroStations[i];
                GameObject k = new GameObject($"M5_Kiosk_{st.Id}");
                k.transform.SetParent(transform, false);
                k.transform.position = st.KioskPos;

                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.transform.SetParent(k.transform, false);
                pillar.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                pillar.transform.localScale = new Vector3(0.75f, 2.7f, 0.45f);
                pillar.GetComponent<Renderer>().sharedMaterial = darkSteel;

                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.transform.SetParent(k.transform, false);
                cap.transform.localPosition = new Vector3(0f, 2.85f, 0f);
                cap.transform.localScale = new Vector3(1.15f, 0.55f, 0.55f);
                cap.GetComponent<Renderer>().sharedMaterial = metroRed;
                Destroy(cap.GetComponent<Collider>());

                SphereCollider trigCol = k.AddComponent<SphereCollider>();
                trigCol.isTrigger = true;
                trigCol.radius = 2.8f;
                InteractableTrigger trig = k.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, st.Id, st.NameTr, 3.0f);
                trig.SetCustomPrompt($"Ada Raylı Hattı'ya Bin ({MetroFareTl} ₺) · {st.NameTr}", $"Ride Ada Raylı Hattı ({MetroFareTl} ₺) · {st.NameEn}");
            }

            // 2. Place Dolmuş Durağı Board near Clock Tower (16, 0.15, 126)
            GameObject dStop = new GameObject("Istanbul_Dolmus_Stand");
            dStop.transform.SetParent(transform, false);
            dStop.transform.position = new Vector3(18.5f, 0.15f, 124.5f);

            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(dStop.transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            pole.transform.localScale = new Vector3(0.14f, 1.4f, 0.14f);
            pole.GetComponent<Renderer>().sharedMaterial = darkSteel;

            GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.transform.SetParent(dStop.transform, false);
            sign.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            sign.transform.localScale = new Vector3(1.45f, 0.72f, 0.16f);
            sign.GetComponent<Renderer>().sharedMaterial = dolmusBlue;
            Destroy(sign.GetComponent<Collider>());

            GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crown.transform.SetParent(dStop.transform, false);
            crown.transform.localPosition = new Vector3(0f, 2.98f, 0f);
            crown.transform.localScale = new Vector3(1.1f, 0.16f, 0.22f);
            crown.GetComponent<Renderer>().sharedMaterial = goldMat;
            Destroy(crown.GetComponent<Collider>());

            SphereCollider dCol = dStop.AddComponent<SphereCollider>();
            dCol.isTrigger = true;
            dCol.radius = 3.2f;
            InteractableTrigger dTrig = dStop.AddComponent<InteractableTrigger>();
            dTrig.Configure(InteractableKind.InspectObject, "dolmus_shift_stand", "Kuzeyyaka Adası Dolmuş Durağı", 3.4f);
            dTrig.SetCustomPrompt("Dolmuş Şoförlüğü Başlat (6 Durak · Para Üstü)", "Start Kuzeyyaka Island Dolmuş Shift (6 Stops · Give Change)");
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            for (int i = 0; i < MetroStations.Length; i++)
            {
                if (trig.InteractableId == MetroStations[i].Id)
                {
                    OpenMetroModal(i);
                    return;
                }
            }
            if (trig.InteractableId == "dolmus_shift_stand")
            {
                if (IsDolmusShiftActive) StopDolmusShift(completed: false);
                else StartDolmusShift();
            }
        }

        // =====================================================================
        // 1. WORKING M5 METRO STATION PICKER & ANIMATED TRAIN TRANSIT
        // =====================================================================
        public void OpenMetroModal(int currentStationIndex = -1)
        {
            _currentMetroIdx = currentStationIndex;
            bool en = LocalizationService.IsEnglish;

            for (int i = _metroList.childCount - 1; i >= 0; i--) Destroy(_metroList.GetChild(i).gameObject);

            for (int i = 0; i < MetroStations.Length; i++)
            {
                int targetIdx = i;
                MetroStationDef st = MetroStations[i];
                bool isHere = i == currentStationIndex;

                GameObject row = new GameObject($"Station_{i}", typeof(RectTransform), typeof(Image));
                row.transform.SetParent(_metroList, false);
                row.AddComponent<LayoutElement>().preferredHeight = 96f;
                Image bg = OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite,
                    isHere ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceBg);
                OurWorldUiKit.AddHairlineBorder(row.transform, OurWorldUiKit.SubCardOutlineSprite,
                    isHere ? OurWorldUiKit.AccentTeal : OurWorldUiKit.BorderSubtle);

                OurWorldItemIcons.AttachLeftIconBadge(row.transform, OurWorldItemIcons.Get(OurWorldIconId.MetroTrain), 62f, 14f,
                    isHere ? OurWorldUiKit.AccentTeal : new Color(0.88f, 0.22f, 0.24f, 0.65f));

                string title = en ? st.NameEn : st.NameTr;
                string sub = en ? st.SubtitleEn : st.SubtitleTr;
                string status = isHere ? (en ? "CURRENT STATION" : "BURADASIN") : (en ? $"BOARD · {MetroFareTl} ₺" : $"BİN · {MetroFareTl} ₺");
                Text txt = OurWorldUiKit.CreateStretchText("Label", row.transform,
                    $"<b>{title}</b>\n<size=15><color=#B8CBD9>{sub}</color></size>\n<size=15><color=#{(isHere ? "24C7B3" : "F7BF3D")}><b>{status}</b></color></size>",
                    19, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, 90f, 8f);
                txt.supportRichText = true;

                Button btn = row.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.interactable = !isHere;
                btn.onClick.AddListener(() => BoardMetroTo(targetIdx));
            }

            _metroModal.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
        }

        public void CloseMetroModal()
        {
            if (_metroModal != null) _metroModal.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
        }

        private void BoardMetroTo(int stationIdx)
        {
            bool en = LocalizationService.IsEnglish;
            SaveManager sm = SaveManager.Instance;
            if (sm != null && !sm.TrySpend(MetroFareTl))
            {
                PlayerModeController.Instance?.RaiseStatusMessage(en ? $"Ada Raylı Hattı ticket costs {MetroFareTl} ₺!" : $"Ada Raylı Hattı bileti {MetroFareTl} ₺!");
                return;
            }
            CloseMetroModal();
            StartCoroutine(MetroRideRoutine(MetroStations[stationIdx]));
        }

        private IEnumerator MetroRideRoutine(MetroStationDef dest)
        {
            bool en = LocalizationService.IsEnglish;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) yield break;

            mode.SetModalLock(this, true);
            _metroRideOverlay.SetActive(true);
            GameFeelAudio.PlayUiClick();

            string destName = en ? dest.NameEn : dest.NameTr;
            const float dur = 2.4f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur);
                if (_metroRideBar != null) _metroRideBar.fillAmount = u;
                if (_metroRideText != null)
                {
                    _metroRideText.text = u < 0.45f
                        ? (en ? $"🚇 M5 Metro departing...\nNext Stop: {destName}" : $"🚇 M5 Metrosu hareket ediyor...\nSonraki İstasyon: {destName}")
                        : (en ? $"🚇 Arriving at {destName}...\nDoors opening on the right." : $"🚇 {destName} istasyonuna varılıyor...\nKapılar sağdan açılacaktır.");
                }
                yield return null;
            }

            if (mode.IsDriving && mode.CurrentVehicle != null) mode.TryExitVehicle();
            mode.FootController?.TeleportTo(dest.ArrivalPos, Quaternion.Euler(0f, 180f, 0f));

            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.metroRidesCount++;
                SaveManager.Instance.Save();
            }

            _metroRideOverlay.SetActive(false);
            mode.SetModalLock(this, false);
            GameFeelAudio.PlayCoinChime();
            mode.RaiseStatusMessage(en ? $"🚇 Arrived at {destName} (-{MetroFareTl} ₺)" : $"🚇 {destName} istasyonuna ulaştın (-{MetroFareTl} ₺)");
        }

        // =====================================================================
        // 2. ISTANBUL DOLMUŞ MINIBUS SHIFT (PASSENGERS + PARA ÜSTÜ VER!)
        // =====================================================================
        public void StartDolmusShift()
        {
            if (IsDolmusShiftActive) return;
            bool en = LocalizationService.IsEnglish;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            // Ensure player is driving a car (summon/board personal car cleanly with blue Istanbul Dolmuş roof hat!)
            SedanVehicleController car = mode.IsDriving ? mode.CurrentVehicle : mode.PlayerSedan;
            if (car == null) car = FindAnyObjectByType<SedanVehicleController>();
            if (car == null)
            {
                mode.RaiseStatusMessage(en ? "No vehicle available for Dolmuş shift." : "Dolmuş vardiyası için araç bulunamadı.");
                return;
            }

            if (!mode.IsDriving)
            {
                car.TeleportAndReset(SedanVehicleController.FindClearSpot(car, new Vector3(14f, 0.25f, 122f), Quaternion.Euler(0f, 180f, 0f)), Quaternion.Euler(0f, 180f, 0f));
                mode.TryEnterVehicle(car, snapCamera: true);
            }

            _dolmusVehicle = car;
            if (!mode.IsDriving || mode.CurrentVehicle != car) return;
            AttachDolmusRoofSign(car.transform);
            IsDolmusShiftActive = true;
            _stopIdx = 0; // Load at the terminal first.
            _stopsCompleted = 0;
            _onboardCount = 0;
            _shiftEarned = 0;
            _terminalFare = 0;
            _fillUntil = 0f;
            DolmusShift.Begin(car.transform.position, car);
            _waitingForChange = false;

            SpawnStopBeacon(DolmusStops[_stopIdx].Pos);
            PhonePanelController.Instance?.SetCustomWaypoint(DolmusStops[_stopIdx].Pos);
            _dolmusHud.SetActive(true);
            RefreshDolmusHud();

            GameFeelAudio.PlayCoinChime();
            mode.RaiseStatusMessage(en
                ? "🚐 Kuzeyyaka Island Dolmuş Shift started! Drive to the glowing blue stops, pick up riders & give exact change!"
                : "🚐 Kuzeyyaka Adası Dolmuş Vardiyası başladı! Mavi duraklara yanaş, yolcu al ve tam para üstü ver!");
        }

        public void StopDolmusShift(bool completed)
        {
            if (!IsDolmusShiftActive) return;
            IsDolmusShiftActive = false;
            _waitingForChange = false;
            if (_stopBeaconGo != null) Destroy(_stopBeaconGo);
            if (_dolmusHatGo != null) Destroy(_dolmusHatGo);
            if (_dolmusHud != null) _dolmusHud.SetActive(false);
            if (_changeModal != null) _changeModal.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);

            bool en = LocalizationService.IsEnglish;
            if (completed)
            {
                int bonus = 140;
                DolmusShift.RecordGross(CareerSystem.Pay(CareerSystem.Dolmus, bonus));
                if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
                {
                    SaveManager.Instance.Data.dolmusTripsDone++;
                    SaveManager.Instance.Save();
                }
                NeighborhoodReputation.AddReputation(40);
                GameFeelAudio.PlayMilestoneFanfare();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"🚐 FULL DOLMUŞ LOOP COMPLETE! Shift earnings: {_shiftEarned} ₺ + {bonus} ₺ Route Bonus!"
                    : $"🚐 DOLMUŞ HATTI TAMAMLANDI! Toplam: {_shiftEarned} ₺ + {bonus} ₺ Hat Bonusu!");
            }
            PlayerModeController.Instance?.RaiseStatusMessage(DolmusShift.Finish(CareerSystem.Dolmus, 12f));
        }

        private void AttachDolmusRoofSign(Transform carRoot)
        {
            if (_dolmusHatGo != null) Destroy(_dolmusHatGo);
            _dolmusHatGo = new GameObject("Istanbul_Dolmus_RoofSign");
            _dolmusHatGo.transform.SetParent(carRoot, false);
            _dolmusHatGo.transform.localPosition = new Vector3(0f, 1.62f, 0.12f);

            Material blueMat = MakeMat(new Color(0.10f, 0.56f, 0.96f), new Color(0.12f, 0.52f, 0.96f) * 1.1f);
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(_dolmusHatGo.transform, false);
            box.transform.localScale = new Vector3(1.15f, 0.24f, 0.36f);
            Destroy(box.GetComponent<Collider>());
            box.GetComponent<Renderer>().sharedMaterial = blueMat;
        }

        private void SpawnStopBeacon(Vector3 pos)
        {
            if (_stopBeaconGo != null) Destroy(_stopBeaconGo);
            Material blueMat = MakeMat(new Color(0.12f, 0.62f, 0.98f), new Color(0.12f, 0.60f, 0.98f) * 1.1f);
            _stopBeaconGo = new GameObject("DolmusStopBeacon");
            _stopBeaconGo.transform.SetParent(transform, false);
            _stopBeaconGo.transform.position = pos;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(_stopBeaconGo.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            ring.transform.localScale = new Vector3(4.5f, 0.05f, 4.5f);
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().sharedMaterial = blueMat;

            // Waiting passenger visual figure beside the stop
            GameObject rider = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            rider.transform.SetParent(_stopBeaconGo.transform, false);
            rider.transform.localPosition = new Vector3(2.4f, 0.92f, 0f);
            rider.transform.localScale = new Vector3(0.55f, 0.90f, 0.55f);
            Destroy(rider.GetComponent<Collider>());
            rider.GetComponent<Renderer>().sharedMaterial = MakeMat(new Color(0.95f, 0.72f, 0.24f));
        }

        private void Update()
        {
            if (!IsDolmusShiftActive || _waitingForChange) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.IsModalLocked) return;
            if (_dolmusVehicle != null && mode.CurrentVehicle == _dolmusVehicle && mode.IsDriving)
                DolmusShift.Sample(_dolmusVehicle.transform.position, _dolmusVehicle.SpeedKmh, Time.deltaTime);

            if (_stopBeaconGo != null)
            {
                float s = 1f + Mathf.Sin(Time.time * 4f) * 0.1f;
                _stopBeaconGo.transform.localScale = new Vector3(s, 1f, s);
            }

            Vector3 target = DolmusStops[_stopIdx].Pos;
            Vector3 diff = mode.ActiveWorldPosition - target;
            diff.y = 0f;
            if (diff.sqrMagnitude <= 42f && mode.IsDriving && _dolmusVehicle != null && mode.CurrentVehicle == _dolmusVehicle && mode.CurrentVehicle.SpeedKmh < 5f)
            {
                if (_stopsCompleted == 0)
                {
                    if (_fillUntil == 0f)
                    {
                        _fillUntil = Time.time + 12f;
                        mode.RaiseStatusMessage(LocalizationService.IsEnglish
                            ? "Wait at the terminal until the minibus fills (12s)." : "Dolmuş dolana kadar durakta bekle (12 sn).");
                        return;
                    }
                    if (Time.time < _fillUntil) return;
                }
                ArriveAtDolmusStop();
            }
            else if (_stopsCompleted == 0) _fillUntil = 0f;
        }

        private void ArriveAtDolmusStop()
        {
            bool en = LocalizationService.IsEnglish;
            int alighting = _onboardCount > 0 ? UnityEngine.Random.Range(1, _onboardCount + 1) : 0;
            _onboardCount = Mathf.Max(0, _onboardCount - alighting);

            _pendingBoarders = _stopsCompleted == 0 ? DolmusCapacity : Mathf.Min(DolmusCapacity - _onboardCount, UnityEngine.Random.Range(1, 4));
            int totalFare = _pendingBoarders * DolmusFareTl;
            int paidBill = totalFare <= 20 ? 20 : (totalFare <= 50 ? 50 : totalFare <= 100 ? 100 : 200);
            if (paidBill == totalFare && paidBill < 100) paidBill = 50;
            _expectedChange = Mathf.Max(0, paidBill - totalFare);

            // Show quick 1-tap Istanbul "Para Üstü Ver" mini-prompt!
            _waitingForChange = true;
            PlayerModeController.Instance?.SetModalLock(this, true);
            string stopName = en ? DolmusStops[_stopIdx].NameEn : DolmusStops[_stopIdx].NameTr;
            _changePromptText.text = en
                ? $"<b>{stopName}</b>\n{alighting} requested a stop and got off · <b>{_pendingBoarders} passengers</b> boarded!\nPassenger handed <b>{paidBill} ₺</b> (Fare: {totalFare} ₺)\nGive exact change:"
                : $"<b>{stopName}</b>\n“İnecek var!” · {alighting} yolcu indi · <b>{_pendingBoarders} yolcu</b> bindi!\nYolcu uzattı: <b>{paidBill} ₺</b> (Ücret: {totalFare} ₺)\nDoğru para üstünü uzat:";

            int wrong1 = Mathf.Max(5, _expectedChange + 5);
            int wrong2 = _expectedChange >= 10 ? _expectedChange - 5 : _expectedChange + 10;
            int[] choices = { _expectedChange, wrong1, wrong2 };
            int correctSlot = UnityEngine.Random.Range(0, 3);
            int tmp = choices[0]; choices[0] = choices[correctSlot]; choices[correctSlot] = tmp;

            for (int i = 0; i < 3; i++)
            {
                int val = choices[i];
                _changeBtnLabels[i].text = en ? $"Give {val} ₺" : $"{val} ₺ Ver";
                _changeBtns[i].onClick.RemoveAllListeners();
                _changeBtns[i].onClick.AddListener(() => HandleChangeChosen(val));
            }
            _changeModal.SetActive(true);
            GameFeelAudio.PlayUiClick();
        }

        public void HandleChangeChosen(int givenChange)
        {
            if (!IsDolmusShiftActive || !_waitingForChange) return;
            bool en = LocalizationService.IsEnglish;
            _changeModal.SetActive(false);
            _waitingForChange = false;
            PlayerModeController.Instance?.SetModalLock(this, false);

            bool exact = givenChange == _expectedChange;
            int earn = Mathf.Max(0, _pendingBoarders * DolmusFareTl + (exact ? 8 : -Mathf.Abs(givenChange - _expectedChange)));
            DolmusShift.AdjustRating(exact ? 0.1f : -0.4f);
            if (_stopsCompleted == 0)
            {
                _terminalFare = earn;
                earn = 0;
            }
            else
            {
                int before = DolmusShift.Net;
                DolmusShift.SettleLeg(CareerSystem.Dolmus, earn + _terminalFare, 12f);
                _terminalFare = 0;
                earn = DolmusShift.Net - before;
            }
            _shiftEarned += earn;
            _onboardCount = Mathf.Min(DolmusCapacity, _onboardCount + _pendingBoarders);
            _stopsCompleted++;

            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.dolmusPassengersCarried += _pendingBoarders;
                SaveManager.Instance.Save();
            }

            if (_stopsCompleted == 1)
            {
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? "Minibus full. Terminal fares are earned after reaching the next stop."
                    : "Dolmuş doldu. Terminal ücretleri sonraki durağa varınca kazanılır.");
            }
            else if (exact)
            {
                GameFeelAudio.PlayCoinChime();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"✓ Exact change! Passengers tipped +8 ₺ (Total +{earn} ₺)"
                    : $"✓ Tam para üstü! Yolcular memnun kaldı (+8 ₺ bahşiş · Toplam +{earn} ₺)");
            }
            else
            {
                GameFeelAudio.PlayUiClick();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"Oops, exact change was {_expectedChange} ₺ — earned +{earn} ₺ (no tip)."
                    : $"Doğru para üstü {_expectedChange} ₺ idi — +{earn} ₺ alındı.");
            }

            if (_stopsCompleted >= DolmusStops.Length)
            {
                StopDolmusShift(completed: true);
                return;
            }

            _stopIdx = (_stopIdx + 1) % DolmusStops.Length;
            SpawnStopBeacon(DolmusStops[_stopIdx].Pos);
            PhonePanelController.Instance?.SetCustomWaypoint(DolmusStops[_stopIdx].Pos);
            if (_onboardCount > 0 && _dolmusVehicle != null)
                NpcSpeechBubbleManager.Say(_dolmusVehicle.transform, en ? "Passenger" : "Yolcu",
                    en ? "Next stop, please!" : "İnecek var!", 2.8f, NpcBubbleMood.Friendly, 1.85f);
            RefreshDolmusHud();
        }

        private void RefreshDolmusHud()
        {
            if (_dolmusHudText == null) return;
            bool en = LocalizationService.IsEnglish;
            string nextStop = en ? DolmusStops[_stopIdx].NameEn : DolmusStops[_stopIdx].NameTr;
            _dolmusHudText.text = en
                ? $"<b>DOLMUŞ SHIFT</b> ({_stopsCompleted}/{DolmusStops.Length}) · Riders: {_onboardCount} · Earned: {_shiftEarned} ₺\nNext Stop: <color=#F7BF3D>{nextStop}</color>"
                : $"<b>DOLMUŞ HATTI</b> ({_stopsCompleted}/{DolmusStops.Length}) · Yolcu: {_onboardCount} · Kazanç: {_shiftEarned} ₺\nSıradaki Durak: <color=#F7BF3D>{nextStop}</color>";
        }

        // =====================================================================
        // ILLUSTRATED UI BUILDER
        // =====================================================================
        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_TransitAndDolmus", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 165;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            // --- M5 Metro Station Picker Modal ---
            _metroModal = new GameObject("MetroModalScrim", typeof(RectTransform), typeof(Image));
            _metroModal.transform.SetParent(cGo.transform, false);
            RectTransform mrt = (RectTransform)_metroModal.transform;
            mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one; mrt.offsetMin = Vector2.zero; mrt.offsetMax = Vector2.zero;
            _metroModal.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject mCard = new GameObject("MetroCard", typeof(RectTransform), typeof(Image));
            mCard.transform.SetParent(_metroModal.transform, false);
            RectTransform mcrt = (RectTransform)mCard.transform;
            mcrt.anchorMin = mcrt.anchorMax = mcrt.pivot = new Vector2(0.5f, 0.5f);
            mcrt.sizeDelta = new Vector2(780f, 590f);
            OurWorldUiKit.ApplyRounded(mCard.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddHairlineBorder(mCard.transform, OurWorldUiKit.CardOutlineSprite, new Color(0.88f, 0.22f, 0.24f, 0.55f));

            Text mTitle = OurWorldUiKit.CreateText("Title", mCard.transform, "M5 KUZEYYAKA METRO HATTI", 26, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            RectTransform mtrt = mTitle.rectTransform;
            mtrt.anchorMin = new Vector2(0f, 1f); mtrt.anchorMax = new Vector2(1f, 1f); mtrt.pivot = new Vector2(0f, 1f);
            mtrt.anchoredPosition = new Vector2(28f, -22f); mtrt.sizeDelta = new Vector2(-120f, 40f);

            Button mClose = OurWorldUiKit.CreateCircularIconButton("BtnClose", mCard.transform, OurWorldUiKit.IconClose, 44f, 18f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, CloseMetroModal);
            RectTransform mcl = (RectTransform)mClose.transform;
            mcl.anchorMin = mcl.anchorMax = mcl.pivot = new Vector2(1f, 1f);
            mcl.anchoredPosition = new Vector2(-22f, -20f);

            GameObject listGo = new GameObject("StationList", typeof(RectTransform));
            listGo.transform.SetParent(mCard.transform, false);
            _metroList = (RectTransform)listGo.transform;
            _metroList.anchorMin = Vector2.zero; _metroList.anchorMax = Vector2.one;
            _metroList.offsetMin = new Vector2(26f, 24f); _metroList.offsetMax = new Vector2(-26f, -84f);
            VerticalLayoutGroup vlg = listGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f; vlg.childControlWidth = true; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            _metroModal.SetActive(false);

            // --- Animated Metro Ride Overlay ---
            _metroRideOverlay = new GameObject("MetroRideOverlay", typeof(RectTransform), typeof(Image));
            _metroRideOverlay.transform.SetParent(cGo.transform, false);
            RectTransform ort = (RectTransform)_metroRideOverlay.transform;
            ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one; ort.offsetMin = Vector2.zero; ort.offsetMax = Vector2.zero;
            _metroRideOverlay.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.10f, 0.96f);

            OurWorldItemIcons.AttachTopIcon(_metroRideOverlay.transform, OurWorldItemIcons.Get(OurWorldIconId.MetroTrain), new Vector2(110f, 110f), 260f);
            _metroRideText = OurWorldUiKit.CreateText("RideTxt", _metroRideOverlay.transform, "", 30, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            RectTransform rtrt = _metroRideText.rectTransform;
            rtrt.anchorMin = rtrt.anchorMax = new Vector2(0.5f, 0.5f); rtrt.sizeDelta = new Vector2(1100f, 120f);

            GameObject barBg = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(_metroRideOverlay.transform, false);
            RectTransform bbrt = (RectTransform)barBg.transform;
            bbrt.anchorMin = bbrt.anchorMax = new Vector2(0.5f, 0.36f); bbrt.sizeDelta = new Vector2(560f, 18f);
            OurWorldUiKit.ApplyRounded(barBg.GetComponent<Image>(), OurWorldUiKit.PillSprite, OurWorldUiKit.SurfaceBg);

            GameObject barFill = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
            barFill.transform.SetParent(barBg.transform, false);
            RectTransform bfrt = (RectTransform)barFill.transform;
            bfrt.anchorMin = Vector2.zero; bfrt.anchorMax = Vector2.one; bfrt.offsetMin = Vector2.zero; bfrt.offsetMax = Vector2.zero;
            _metroRideBar = barFill.GetComponent<Image>();
            _metroRideBar.sprite = OurWorldUiKit.PillSprite;
            _metroRideBar.type = Image.Type.Filled;
            _metroRideBar.fillMethod = Image.FillMethod.Horizontal;
            _metroRideBar.color = new Color(0.88f, 0.20f, 0.24f);
            _metroRideOverlay.SetActive(false);

            // --- Dolmuş Top Banner HUD ---
            _dolmusHud = new GameObject("DolmusHudBanner", typeof(RectTransform), typeof(Image));
            _dolmusHud.transform.SetParent(cGo.transform, false);
            RectTransform drt = (RectTransform)_dolmusHud.transform;
            drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(0.5f, 1f);
            drt.anchoredPosition = new Vector2(0f, -96f); drt.sizeDelta = new Vector2(760f, 76f);
            OurWorldUiKit.ApplyRounded(_dolmusHud.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.05f, 0.10f, 0.18f, 0.92f));
            OurWorldUiKit.AddHairlineBorder(_dolmusHud.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(0.16f, 0.64f, 0.98f, 0.65f));
            OurWorldItemIcons.AttachLeftIconBadge(_dolmusHud.transform, OurWorldItemIcons.Get(OurWorldIconId.MinibusDolmus), 54f, 12f, new Color(0.16f, 0.64f, 0.98f, 0.55f));
            _dolmusHudText = OurWorldUiKit.CreateStretchText("DolmusTxt", _dolmusHud.transform, "", 18, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, 78f, 6f);
            _dolmusHudText.supportRichText = true;
            _dolmusHudText.rectTransform.offsetMax = new Vector2(-128f, -6f);

            Button endDolmus = OurWorldUiKit.CreatePillButton("BtnEndDolmus", _dolmusHud.transform, "Bitir", 16,
                new Color(0.56f, 0.18f, 0.18f), Color.white, Color.clear, out _, () => StopDolmusShift(false));
            RectTransform edrt = (RectTransform)endDolmus.transform;
            edrt.anchorMin = edrt.anchorMax = edrt.pivot = new Vector2(1f, 0.5f);
            edrt.anchoredPosition = new Vector2(-12f, 0f); edrt.sizeDelta = new Vector2(104f, 44f);
            _dolmusHud.SetActive(false);

            // --- Dolmuş Para Üstü Ver Mini-Prompt ---
            _changeModal = new GameObject("DolmusChangeScrim", typeof(RectTransform), typeof(Image));
            _changeModal.transform.SetParent(cGo.transform, false);
            RectTransform cmrt = (RectTransform)_changeModal.transform;
            cmrt.anchorMin = Vector2.zero; cmrt.anchorMax = Vector2.one; cmrt.offsetMin = Vector2.zero; cmrt.offsetMax = Vector2.zero;
            _changeModal.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject cCard = new GameObject("ChangeCard", typeof(RectTransform), typeof(Image));
            cCard.transform.SetParent(_changeModal.transform, false);
            RectTransform ccrt = (RectTransform)cCard.transform;
            ccrt.anchorMin = ccrt.anchorMax = ccrt.pivot = new Vector2(0.5f, 0.5f);
            ccrt.sizeDelta = new Vector2(680f, 340f);
            OurWorldUiKit.ApplyRounded(cCard.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddHairlineBorder(cCard.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.AccentGold);
            OurWorldItemIcons.AttachTopIcon(cCard.transform, OurWorldItemIcons.Get(OurWorldIconId.MinibusDolmus), new Vector2(64f, 64f), 14f);

            _changePromptText = OurWorldUiKit.CreateText("Prompt", cCard.transform, "", 22, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _changePromptText.supportRichText = true;
            RectTransform cprt = _changePromptText.rectTransform;
            cprt.anchorMin = new Vector2(0f, 0.34f); cprt.anchorMax = new Vector2(1f, 0.78f);
            cprt.offsetMin = new Vector2(24f, 0f); cprt.offsetMax = new Vector2(-24f, 0f);

            GameObject btnRow = new GameObject("Choices", typeof(RectTransform));
            btnRow.transform.SetParent(cCard.transform, false);
            RectTransform brrt = (RectTransform)btnRow.transform;
            brrt.anchorMin = new Vector2(0f, 0f); brrt.anchorMax = new Vector2(1f, 0f); brrt.pivot = new Vector2(0.5f, 0f);
            brrt.anchoredPosition = new Vector2(0f, 24f); brrt.sizeDelta = new Vector2(-48f, 66f);
            HorizontalLayoutGroup hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f; hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            for (int i = 0; i < 3; i++)
            {
                _changeBtns[i] = OurWorldUiKit.CreatePillButton($"Ch_{i}", btnRow.transform, "5 ₺", 22,
                    OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _changeBtnLabels[i], () => { });
            }
            _changeModal.SetActive(false);
        }
    }
}
