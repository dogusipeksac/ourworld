using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using OurWorld.Core;
using OurWorld.Input;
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
    /// Autonomous general game-playing bot &amp; live logic/sanity auditor for Our World (GRIDROAM).
    /// - Toggle live free-play bot anytime in Editor/Debug with F9 (or GeneralGameplayBot.ToggleLiveBot()).
    /// - Run full 10-phase automated gameplay + logical consistency audit via StartFullAuditTour().
    /// Exercises real virtual touch controls, walking/sprinting/swimming, wildlife orientation, clock/rent
    /// economy, island district naming, driving, refuel &amp; all 3 advertised car-repair services, farming,
    /// lake fishing, valet shift, police pursuit &amp; line-of-sight evasion, 3v3 football/tennis, and 4v4 CS2 arena.
    /// </summary>
    [DefaultExecutionOrder(980)]
    public sealed class GeneralGameplayBot : MonoBehaviour
    {
        public static GeneralGameplayBot Instance { get; private set; }

        public bool IsLiveRoamActive { get; private set; }
        public bool IsAuditRunning { get; private set; }
        public string CurrentPhaseLabel { get; private set; } = "Hazır";
        public int LogicViolationCount => _logicIssues.Count;
        public int RuntimeErrorCount => _runtimeErrors.Count;

        private readonly List<string> _notes = new List<string>(128);
        private readonly List<string> _logicIssues = new List<string>(32);
        private readonly List<string> _runtimeErrors = new List<string>(32);
        private readonly HashSet<string> _dedupKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _recentToasts = new List<string>(64);

        private Coroutine _activeRoutine;
        private GameObject _hudCanvasGo;
        private GameObject _hudPillGo;
        private Text _hudText;

        private float _watchdogNextTime;
        private float _modalStuckSeconds;
        private float _timeScaleOffSeconds;
        private bool _subscribedLogs;
        private bool _subscribedStatus;

        private static readonly string[] ForbiddenRealCityWords =
        {
            "İstanbul", "Istanbul", "Sultanbeyli", "Hamidiye", "Kadıköy", "Kadikoy",
            "Beyoğlu", "Beyoglu", "Üsküdar", "Uskudar", "Beşiktaş", "Besiktas",
            "Sultanahmet", "Kapalıçarşı", "Abdurrahmangazi", "15 Temmuz", "Dolmabahçe", "Haliç"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapInEditor()
        {
#if UNITY_EDITOR
            if (FindAnyObjectByType<PlayerModeController>() != null)
            {
                EnsureInstance();
            }
#endif
        }

        public static GeneralGameplayBot EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_GeneralGameplayBot");
            DontDestroyOnLoad(go);
            return go.AddComponent<GeneralGameplayBot>();
        }

        public static void ToggleLiveBot()
        {
            GeneralGameplayBot bot = EnsureInstance();
            if (bot.IsAuditRunning) return;
            if (bot.IsLiveRoamActive) bot.StopBot();
            else bot.StartLiveAutonomousPlay();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildOverlayHud();
            SetHudVisible(false);
        }

        private void OnDestroy()
        {
            UnsubscribeHooks();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame && !IsAuditRunning)
            {
                ToggleLiveBot();
            }
#endif
            if (!IsLiveRoamActive && !IsAuditRunning) return;

            RunFrameWatchdog(Time.unscaledDeltaTime);
            RefreshOverlayHud();
        }

        public void StartLiveAutonomousPlay()
        {
            StopBot();
            IsLiveRoamActive = true;
            CurrentPhaseLabel = "Canlı Otonom Oynanış";
            SubscribeHooks();
            SetHudVisible(true);
            _activeRoutine = StartCoroutine(LiveAutonomousLoop());
        }

        public void StartFullAuditTour(Action<string> onFinished)
        {
            StopBot();
            _notes.Clear();
            _logicIssues.Clear();
            _runtimeErrors.Clear();
            _dedupKeys.Clear();
            _recentToasts.Clear();
            _modalStuckSeconds = 0f;
            _timeScaleOffSeconds = 0f;

            IsAuditRunning = true;
            CurrentPhaseLabel = "Genel Denetim Başlıyor";
            SubscribeHooks();
            SetHudVisible(true);
            _activeRoutine = StartCoroutine(FullAuditTourRoutine(onFinished));
        }

        public void StopBot()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            ClearAllTouchInputs();
            IsLiveRoamActive = false;
            IsAuditRunning = false;
            UnsubscribeHooks();
            SetHudVisible(false);
        }

        private void SubscribeHooks()
        {
            if (!_subscribedLogs)
            {
                Application.logMessageReceived += HandleUnityLog;
                _subscribedLogs = true;
            }
            if (!_subscribedStatus && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnStatusMessage += HandleStatusToast;
                _subscribedStatus = true;
            }
        }

        private void UnsubscribeHooks()
        {
            if (_subscribedLogs)
            {
                Application.logMessageReceived -= HandleUnityLog;
                _subscribedLogs = false;
            }
            if (_subscribedStatus && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnStatusMessage -= HandleStatusToast;
                _subscribedStatus = false;
            }
        }

        private void HandleUnityLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            if (!string.IsNullOrEmpty(condition) && condition.StartsWith("[GeneralBot]", StringComparison.Ordinal)) return;

            string firstLine = (condition ?? string.Empty).Split('\n')[0];
            string key = $"ERR|{type}|{firstLine}";
            if (_dedupKeys.Add(key))
            {
                string frame = string.Empty;
                if (!string.IsNullOrEmpty(stackTrace))
                {
                    string[] lines = stackTrace.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (lines[i].Contains("Assets/")) { frame = lines[i].Trim(); break; }
                    }
                }
                string entry = $"[{CurrentPhaseLabel}] {type}: {firstLine}" + (string.IsNullOrEmpty(frame) ? string.Empty : $" @ {frame}");
                _runtimeErrors.Add(entry);
                Debug.LogWarning("[GeneralBot] RUNTIME ISSUE: " + entry);
            }
        }

        private void HandleStatusToast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (_recentToasts.Count >= 80) _recentToasts.RemoveAt(0);
            _recentToasts.Add($"[{CurrentPhaseLabel}] {message}");

            // Check every status banner against forbidden real-world city/district names
            for (int i = 0; i < ForbiddenRealCityWords.Length; i++)
            {
                string word = ForbiddenRealCityWords[i];
                if (message.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    RecordLogicIssue($"world_toast_{word}",
                        $"Ada evrenine aykırı gerçek şehir/ilçe adı ekranda gösterildi ('{word}'): \"{message}\"");
                    break;
                }
            }
        }

        private void RecordNote(string msg)
        {
            string line = $"[{CurrentPhaseLabel}] {msg}";
            _notes.Add(line);
            Debug.Log("[GeneralBot] " + line);
        }

        private void RecordLogicIssue(string dedupId, string msg)
        {
            if (!_dedupKeys.Add("LOGIC|" + dedupId)) return;
            string line = $"[{CurrentPhaseLabel}] MANTIK HATASI: {msg}";
            _logicIssues.Add(line);
            Debug.LogWarning("[GeneralBot] " + line);
        }

        // =====================================================================
        // PER-FRAME SANITY WATCHDOG
        // =====================================================================
        private void RunFrameWatchdog(float unscaledDt)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (!_subscribedStatus)
            {
                mode.OnStatusMessage += HandleStatusToast;
                _subscribedStatus = true;
            }

            if (!MainMenuController.IsMenuActive && Mathf.Abs(Time.timeScale - 1f) > 0.02f)
            {
                _timeScaleOffSeconds += unscaledDt;
                if (_timeScaleOffSeconds > 6.5f)
                {
                    RecordLogicIssue("timescale_stuck", $"Menü kapalıyken Time.timeScale {Time.timeScale:F2} değerinde takılı kaldı!");
                }
            }
            else
            {
                _timeScaleOffSeconds = 0f;
            }

            if (mode.IsModalLocked)
            {
                _modalStuckSeconds += unscaledDt;
                if (_modalStuckSeconds > 35f)
                {
                    RecordLogicIssue("modal_stuck", $"Oyuncu kontrol kilidi (IsModalLocked) 35+ saniye takılı kaldı!");
                }
            }
            else
            {
                _modalStuckSeconds = 0f;
            }

            if (Time.unscaledTime < _watchdogNextTime) return;
            _watchdogNextTime = Time.unscaledTime + 0.5f;

            Vector3 p = mode.ActiveWorldPosition;
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z))
            {
                RecordLogicIssue("pos_nan", "Oyuncu koordinatı NaN oldu!");
            }
            else if (p.y < -12f)
            {
                RecordLogicIssue("fell_under_world", $"Oyuncu haritanın altına düştü: {p:F1}!");
            }

            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data != null)
            {
                if (data.money < 0)
                {
                    RecordLogicIssue("negative_money", $"Oyuncu bakiyesi eksiye düştü: {data.money} ₺!");
                }
                if (float.IsNaN(data.health) || float.IsNaN(data.hunger) || float.IsNaN(data.energy))
                {
                    RecordLogicIssue("needs_nan", "Oyuncu can/açlık/enerji değerleri NaN oldu!");
                }
            }

            AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
            int enabledListeners = 0;
            for (int i = 0; i < listeners.Length; i++) if (listeners[i] != null && listeners[i].enabled) enabledListeners++;
            if (enabledListeners != 1)
            {
                RecordLogicIssue($"audiolistener_{enabledListeners}", $"Aktif AudioListener sayısı {enabledListeners} (1 olmalı)!");
            }

            EventSystem[] eventSystems = FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude);
            if (eventSystems.Length != 1)
            {
                RecordLogicIssue($"eventsystem_{eventSystems.Length}", $"Aktif EventSystem sayısı {eventSystems.Length} (1 olmalı)!");
            }
        }

        // =====================================================================
        // LIVE CONTINUOUS AUTONOMOUS GAMEPLAY LOOP (F9 TOGGLE)
        // =====================================================================
        private IEnumerator LiveAutonomousLoop()
        {
            yield return EnsureEnteredOpenWorld();
            int cycle = 0;

            while (IsLiveRoamActive)
            {
                cycle++;
                CurrentPhaseLabel = $"Canlı Tur #{cycle} · Sokak Yürüyüşü";
                yield return WalkAutonomouslyForSeconds(8f);

                // Greet or interact with nearest safe street interactable
                PlayerModeController mode = PlayerModeController.Instance;
                if (mode != null && mode.CurrentMode == ControlMode.OnFoot && !mode.IsModalLocked)
                {
                    mode.RefreshInteractablesCache();
                    yield return new WaitForSeconds(0.25f);
                    if (mode.NearestInteractable != null)
                    {
                        CurrentPhaseLabel = $"Canlı Tur #{cycle} · Etkileşim ({mode.NearestInteractable.Kind})";
                        InputHub.Instance?.TriggerTouchInteract();
                        yield return new WaitForSeconds(1.8f);
                        yield return RecoverCleanOnFootState();
                    }
                }

                // Drive player car down the avenue for 8s every odd cycle
                if (cycle % 2 == 1 && mode != null && mode.PlayerSedan != null)
                {
                    CurrentPhaseLabel = $"Canlı Tur #{cycle} · Araç Sürüşü";
                    Vector3 carSpot = mode.PlayerSedan.transform.position + mode.PlayerSedan.transform.right * 2.2f + Vector3.up * 0.25f;
                    mode.FootController?.TeleportTo(SnapToGround(carSpot), Quaternion.identity);
                    yield return new WaitForSeconds(0.35f);
                    mode.TryEnterVehicle(mode.PlayerSedan, true);
                    yield return new WaitForSeconds(1.4f);
                    if (mode.IsDriving)
                    {
                        yield return DriveAutonomouslyForSeconds(7.5f);
                        mode.TryExitVehicle();
                        yield return new WaitForSeconds(1.3f);
                    }
                    yield return RecoverCleanOnFootState();
                }
            }
        }

        // =====================================================================
        // FULL 10-PHASE AUTOMATED GAMEPLAY & LOGIC AUDIT TOUR
        // =====================================================================
        private IEnumerator FullAuditTourRoutine(Action<string> onFinished)
        {
            CurrentPhaseLabel = "0. Dünya Başlatma";
            yield return EnsureEnteredOpenWorld();
            yield return RecoverCleanOnFootState();

            PlayerModeController mode = PlayerModeController.Instance;
            InputHub hub = InputHub.Instance;
            if (mode == null || hub == null || mode.FootController == null)
            {
                RecordLogicIssue("missing_core", "PlayerModeController veya InputHub sahnede bulunamadı!");
                FinishAudit(onFinished);
                yield break;
            }

            RecordNote($"Dünyaya giriş başarılı: konum={mode.ActiveWorldPosition:F1}, mod={mode.CurrentMode}");

            // -----------------------------------------------------------------
            // FAZ 1: YAYA HAREKETİ, ZIPLAMA, TAKLA & GÖLET YÜZME FİZİĞİ
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "1. Yaya & Yüzme Fiziği";
            mode.FootController.TeleportTo(SnapToGround(new Vector3(0f, 0.5f, 0f)), Quaternion.identity);
            yield return new WaitForSeconds(0.35f);
            Vector3 walkStart = mode.ActiveWorldPosition;
            yield return WalkAutonomouslyForSeconds(3.5f);
            float walkedMeters = Vector3.Distance(Flat(walkStart), Flat(mode.ActiveWorldPosition));
            RecordNote($"Sokakta otonom yürüyüş/koşu mesafesi: {walkedMeters:F1} m");
            if (walkedMeters < 2.5f)
            {
                RecordLogicIssue("walk_stuck", $"Oyuncu açık sokakta 3.5 sn yürümesine rağmen sadece {walkedMeters:F1} m ilerleyebildi!");
            }

            // Test swimming in Zümrüt Lake (-196, 0, 0) and climbing back onto shore
            mode.FootController.TeleportTo(new Vector3(-196f, 0.35f, 2f), Quaternion.Euler(0f, 90f, 0f));
            hub.SetTouchMove(new Vector2(0f, 1f));
            yield return new WaitForSeconds(1.2f);
            hub.SetTouchMove(Vector2.zero);
            bool swamInLake = mode.FootController.IsSwimming;
            float lakeY = mode.ActiveWorldPosition.y;
            RecordNote($"Gölet suya giriş testi: IsSwimming={swamInLake}, y={lakeY:F2} m");
            if (!swamInLake)
            {
                RecordLogicIssue("lake_not_swimmable", $"Oyuncu Zümrüt Göleti'nin ortasında (-196, 2) yüzme moduna girmedi (su üstünde yürüyor veya collider hatalı)!");
            }
            mode.FootController.TeleportTo(SnapToGround(new Vector3(-164f, 1.5f, 2f)), Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
            if (mode.FootController.IsSwimming)
            {
                RecordLogicIssue("stuck_swimming_on_land", "Oyuncu karaya çıkmasına rağmen hala yüzme modunda kaldı!");
            }

            // -----------------------------------------------------------------
            // FAZ 2: KEÇİLER & KEDİLER İLERİ YÖN (TERS YÜRÜME) DENETİMİ
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "2. Hayvan Yön Denetimi";
            yield return AuditAnimalsForwardOrientation(mode);

            // -----------------------------------------------------------------
            // FAZ 3: SAAT DEĞİŞİMİ & GÜNLÜK KİRA / "GÜNAYDIN" MANTIĞI
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "3. Saat & Kira Mantığı";
            yield return AuditClockAndDailyRentLogic();

            // -----------------------------------------------------------------
            // FAZ 4: ADA EVRENİ İSİM TUTARLILIĞI (İSTANBUL/HAMİDİYE KALINTISI)
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "4. Ada İsim Tutarlılığı";
            yield return AuditIslandDistrictNaming(mode);

            // -----------------------------------------------------------------
            // FAZ 5: ARAÇ SÜRÜŞÜ, YAKIT & 3 TAMİR SERVİSİ (NO:73, ATM, YIKAMA)
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "5. Araç & Tamir Servisleri";
            yield return AuditDrivingFuelAndAllRepairServices(mode, hub);

            // -----------------------------------------------------------------
            // FAZ 6: TARIM SİMÜLASYONU, CANLI AKSİYON & EKONOMİ MANTIĞI
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "6. Tarım Simülasyonu";
            yield return AuditFarmSimulationLogic(mode);

            // -----------------------------------------------------------------
            // FAZ 7: BALIKÇILIK & VALE SİMÜLASYONLARI GİRİŞ/ÇIKIŞ MANTIĞI
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "7. Balıkçılık & Vale";
            yield return AuditFishingAndValetLogic(mode, hub);

            // -----------------------------------------------------------------
            // FAZ 8: POLİS TAKİBİ & SAKLANARAK KURTULMA MANTIĞI
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "8. Polis Takibi & Kurtulma";
            yield return AuditPolicePursuitAndEvasionLogic(mode);

            // -----------------------------------------------------------------
            // FAZ 9: SPOR SİMÜLASYONLARI (3v3 HALI SAHA & TENİS)
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "9. Spor Simülasyonları";
            yield return AuditSportsArenasLogic(mode, hub);

            // -----------------------------------------------------------------
            // FAZ 10: 4v4 CS2 TAKTİK ARENA (BIÇAK/SİLAH SLOTLARI & TEMİZ ÇIKIŞ)
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "10. 4v4 CS2 Taktik Arena";
            yield return AuditTacticalArenaCs2Logic(mode, hub);

            // -----------------------------------------------------------------
            // FAZ 11: GÖREV MERKEZİ, 3D HEDEF IŞIĞI, DİYALOG GEÇME & MADALYA
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "11. Görev Merkezi & 3D Hedef";
            yield return AuditMissionFunAndHubLogic(mode);

            // -----------------------------------------------------------------
            // FAZ 12: NPC KALDIRIM GÜVENLİĞİ & ARABA / MOTOGP YARIŞ PİSTLERİ
            // -----------------------------------------------------------------
            CurrentPhaseLabel = "12. NPC Kaldırım & Yarış Pistleri";
            yield return AuditNpcSidewalksAndMotorsportCircuits(mode);

            yield return RecoverCleanOnFootState();
            FinishAudit(onFinished);
        }

        // =====================================================================
        // INDIVIDUAL AUDIT PHASES
        // =====================================================================
        private IEnumerator AuditAnimalsForwardOrientation(PlayerModeController mode)
        {
            // 1. Teleport near Aydos/Çamtepe Farm Goats & Livestock (165, 0, -14) and Lake Swans (-190, 0, 0)
            Vector3[] wildlifeProbes =
            {
                new Vector3(161.5f, 1f, -14f), // Goats, Cows, Sheep, Chickens, Shepherd Dog
                new Vector3(-184f,  1f,   2f), // Lake Swans, Ducks, Rigged Cats & Dogs
                new Vector3(   4f,  1f, 134f)  // Pigeon flocks & Rigged Street Cats
            };

            int checkedGoats = 0;
            int checkedRiggedCats = 0;
            int checkedOtherRigged = 0;
            HashSet<int> visitedIds = new HashSet<int>();

            for (int pIdx = 0; pIdx < wildlifeProbes.Length; pIdx++)
            {
                mode.FootController.TeleportTo(SnapToGround(wildlifeProbes[pIdx]), Quaternion.Euler(0f, 90f, 0f));
                yield return new WaitForSeconds(0.6f);

                SkeletalClipPlayer[] skels = FindObjectsByType<SkeletalClipPlayer>(FindObjectsInactive.Exclude);
                for (int i = 0; i < skels.Length; i++)
                {
                    SkeletalClipPlayer sp = skels[i];
                    if (sp == null || !sp.gameObject.activeInHierarchy) continue;
                    if (!visitedIds.Add(sp.GetInstanceID())) continue;

                    string n = sp.gameObject.name;
                    bool isGoat = n.IndexOf("OW_FarmGoat", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isCat = n.IndexOf("OW_StreetCat", StringComparison.OrdinalIgnoreCase) >= 0;

                    Transform head = sp.FindBone("Head", "NeckUpper", "Neck3", "Neck");
                    Transform tail = sp.FindBone("Tail", "TailBase", "Tail1", "Pelvis", "Hips", "Body", "Spine");
                    if (head != null && tail != null && head != tail)
                    {
                        Vector3 headFromTail = Vector3.ProjectOnPlane(head.position - tail.position, sp.transform.up);
                        float dot = headFromTail.sqrMagnitude > 0.0001f
                            ? Vector3.Dot(headFromTail.normalized, sp.transform.forward)
                            : 1f;
                        if (isGoat) checkedGoats++;
                        else if (isCat) checkedRiggedCats++;
                        else checkedOtherRigged++;

                        if (dot < 0f)
                        {
                            RecordLogicIssue($"animal_backwards_{n}",
                                $"{n} modeli ters yöne bakıyor (kafa-gövde/kuyruk vektörü transform.forward ile ters: dot={dot:F2})!");
                        }
                    }
                }
            }

            // 2. Wake near both original Selman street cats and cloned West Shore street cats
            Vector3[] catSpots = { new Vector3(-60f, 1f, 5f), new Vector3(-525f, 1f, 206f) };
            int checkedStreetCats = 0;
            for (int s = 0; s < catSpots.Length; s++)
            {
                mode.FootController.TeleportTo(SnapToGround(catSpots[s]), Quaternion.identity);
                yield return new WaitForSeconds(0.55f);

                StreetCatController[] streetCats = FindObjectsByType<StreetCatController>(FindObjectsInactive.Exclude);
                for (int i = 0; i < streetCats.Length; i++)
                {
                    StreetCatController sc = streetCats[i];
                    if (sc == null || !sc.gameObject.activeInHierarchy) continue;
                    if ((sc.transform.position - mode.ActiveWorldPosition).sqrMagnitude > 35f * 35f) continue;

                    Transform headPivot = null;
                    Transform bodyMesh = null;
                    Transform[] all = sc.GetComponentsInChildren<Transform>(true);
                    for (int k = 0; k < all.Length; k++)
                    {
                        if (all[k].name == "Cat_Head") headPivot = all[k];
                        else if (all[k].name == "Cat_Body") bodyMesh = all[k];
                    }
                    if (headPivot != null && bodyMesh != null)
                    {
                        Renderer hr = headPivot.GetComponent<Renderer>();
                        Renderer br = bodyMesh.GetComponent<Renderer>();
                        if (hr != null && br != null)
                        {
                            Vector3 fwd = Vector3.ProjectOnPlane(hr.bounds.center - br.bounds.center, sc.transform.up);
                            float dot = fwd.sqrMagnitude > 0.00001f ? Vector3.Dot(fwd.normalized, sc.transform.forward) : 1f;
                            checkedStreetCats++;
                            if (dot < 0f)
                            {
                                RecordLogicIssue($"streetcat_backwards_{sc.name}",
                                    $"Sokak kedisi '{sc.name}' ters (kuyruk önde) duruyor/yürüyor (dot={dot:F2})!");
                            }
                        }
                    }
                }
            }
            RecordNote($"Hayvan yön kontrolü tamamlandı: keçi={checkedGoats}, iskeletliKedi={checkedRiggedCats}, diğerİskeletli={checkedOtherRigged}, mahalleKedisi={checkedStreetCats}");
        }

        private IEnumerator AuditClockAndDailyRentLogic()
        {
            DayNightCycle clock = DayNightCycle.Instance;
            SaveManager sm = SaveManager.Instance;
            if (clock == null || sm == null || sm.Data == null) yield break;

            float origPlayTime = sm.Data.totalPlayTimeSeconds;
            int origDay = sm.Data.gameDayCount;
            int origLastBillDay = sm.Data.lastLivingCostDay;
            int startMoney = Mathf.Max(sm.Data.money, 600);
            sm.Data.money = startMoney;
            // Ensure past 20-min grace period so any accidental rent trigger is exposed immediately!
            sm.Data.totalPlayTimeSeconds = Mathf.Max(origPlayTime, 25f * 60f);

            int toastStartIdx = _recentToasts.Count;
            float[] testHours = { 13.0f, 18.5f, 8.5f, 22.5f, 12.0f };
            for (int i = 0; i < testHours.Length; i++)
            {
                clock.SetTimeOfDay(testHours[i]);
                yield return null;
                yield return null;

                for (int t = toastStartIdx; t < _recentToasts.Count; t++)
                {
                    string toast = _recentToasts[t];
                    if ((testHours[i] >= 16f || testHours[i] < 5f) &&
                        (toast.IndexOf("Günaydın", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         toast.IndexOf("Good morning", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        RecordLogicIssue("evening_good_morning",
                            $"Saat {testHours[i]:F1} (akşam/gece) seçildiğinde 'Günaydın / kira ödendi' mesajı çıktı: {toast}");
                    }
                }
                toastStartIdx = _recentToasts.Count;
            }

            if (sm.Data.money < startMoney)
            {
                RecordLogicIssue("manual_clock_charged_rent",
                    $"Menüden saat dilimi değiştirildiğinde oyuncudan haksız yere {startMoney - sm.Data.money} ₺ kira/fatura kesildi!");
            }
            if (sm.Data.gameDayCount != origDay)
            {
                RecordLogicIssue("manual_clock_incremented_day",
                    $"Menüden saat dilimi geri alındığında oyun günü hatalı şekilde arttı ({origDay} -> {sm.Data.gameDayCount})!");
            }

            sm.Data.totalPlayTimeSeconds = origPlayTime;
            sm.Data.gameDayCount = origDay;
            sm.Data.lastLivingCostDay = origLastBillDay;
            sm.Data.money = startMoney;
            RecordNote("Saat değişimi & günlük kira tutarlılığı test edildi.");
        }

        private IEnumerator AuditIslandDistrictNaming(PlayerModeController mode)
        {
            Vector3[] districtProbes =
            {
                new Vector3(   0f, 1f,    0f), // Merkez
                new Vector3( 180f, 1f,  195f), // Kent Meydanı
                new Vector3(  -6f, 1f,  285f), // Kuzey Raylı
                new Vector3(-384f, 1f,  384f), // Drift Pisti
                new Vector3(-660f, 12f,   0f), // Göksu Köprüsü
                new Vector3(-550f, 1f, -170f), // Fener Adacığı
                new Vector3(-530f, 1f,  210f), // Yelkenli Meydanı
                new Vector3(-855f, 1f,  195f), // Gözcü Kulesi
                new Vector3(-855f, 1f, -195f), // Eski Meydan
                new Vector3(-805f, 1f,  100f), // Martı Limanı
                new Vector3(-938f, 1f, -195f)  // Kemerli Çarşı
            };

            for (int i = 0; i < districtProbes.Length; i++)
            {
                mode.FootController.TeleportTo(SnapToGround(districtProbes[i]), Quaternion.identity);
                // Let KuzeyyakaDistrictsBuilder & WestShoreIslandExpansion tick their 1.2s zone checks
                yield return new WaitForSeconds(1.35f);
            }

            mode.FootController.TeleportTo(SnapToGround(new Vector3(0f, 1f, 0f)), Quaternion.identity);
            yield return new WaitForSeconds(0.25f);
            RecordNote($"Ada bölge isim taraması tamamlandı ({districtProbes.Length} bölge gezildi).");
        }

        private IEnumerator AuditDrivingFuelAndAllRepairServices(PlayerModeController mode, InputHub hub)
        {
            SedanVehicleController car = mode.PlayerSedan;
            if (car == null)
            {
                RecordLogicIssue("missing_player_sedan", "Oyuncunun ana aracı (PlayerSedan) bulunamadı!");
                yield break;
            }

            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data != null) data.money = Mathf.Max(data.money, 1200);

            // Enter vehicle on wide open Ada Boulevard (z = 135) with full tank & repaired engine
            car.SetFuel(1f);
            VehicleDamageSystem preDmg = car.GetComponent<VehicleDamageSystem>();
            preDmg?.RepairFull();
            if (data != null)
            {
                data.vehicleCareBodyDamage = 0f;
                data.vehicleCareEngineDamage = 0f;
                data.vehicleCareBatteryWear = 0f;
            }
            Quaternion driveRot = Quaternion.Euler(0f, 90f, 0f);
            Vector3 startRoad = SedanVehicleController.FindClearSpot(car, SnapToGround(new Vector3(-38f, 1f, 135.5f)) + Vector3.up * 0.28f, driveRot);
            car.TeleportAndReset(startRoad, driveRot);
            mode.FootController.TeleportTo(startRoad + new Vector3(0f, 0.2f, 2.2f), Quaternion.identity);
            yield return new WaitForSeconds(0.35f);
            mode.TryEnterVehicle(car, true);
            yield return new WaitForSeconds(1.2f);

            if (!mode.IsDriving)
            {
                RecordLogicIssue("cannot_enter_car", "Oyuncu kendi aracına binemedi!");
                yield break;
            }

            // Drive forward briefly
            Vector3 d0 = car.transform.position;
            hub.SetTouchGas(true);
            yield return new WaitForSeconds(2.2f);
            hub.SetTouchGas(false);
            hub.SetTouchBrake(true);
            yield return new WaitForSeconds(0.8f);
            hub.ClearDrivingTouchInputs();
            float droveM = Vector3.Distance(Flat(d0), Flat(car.transform.position));
            RecordNote($"Araç sürüş testi: {droveM:F1} m ilerledi.");
            if (droveM < 3.0f)
            {
                RecordLogicIssue("car_did_not_move", $"Oyuncu gaza basmasına rağmen araç açık caddede ilerlemedi ({droveM:F1} m)!");
            }

            VehicleDamageSystem dmg = car.GetComponent<VehicleDamageSystem>();
            FieldInfo hpField = typeof(VehicleDamageSystem).GetField("_health", BindingFlags.Instance | BindingFlags.NonPublic);
            if (dmg == null || hpField == null) yield break;

            // 1) Test No:73 Oto Tamir (RepairServiceLocator.GaragePosition)
            hpField.SetValue(dmg, 25f);
            if (data != null) { data.vehicleCareBodyDamage = 0.65f; data.money = 1000; }
            Vector3 garageSpot = SedanVehicleController.FindClearSpot(car, SnapToGround(RepairServiceLocator.GaragePosition) + Vector3.up * 0.28f, Quaternion.identity);
            car.TeleportAndReset(garageSpot, Quaternion.identity);
            yield return new WaitForSeconds(1.4f);
            mode.RefreshInteractablesCache();
            yield return new WaitForSeconds(0.4f);
            if (dmg.HealthNormalized < 0.9f && mode.NearestInteractable != null)
            {
                hub.TriggerTouchInteract();
                yield return new WaitForSeconds(0.8f);
            }
            yield return RecoverCleanOnFootState();
            if (!mode.IsDriving)
            {
                mode.TryEnterVehicle(car, true);
                yield return new WaitForSeconds(1.1f);
            }
            if (dmg.HealthNormalized < 0.9f)
            {
                RecordLogicIssue("repair_no73_failed",
                    $"Haritada ana tamir noktası olarak gösterilen No:73 Oto Tamir ({RepairServiceLocator.GaragePosition:F0}) hasarlı aracı onarmadı (HP={dmg.HealthNormalized:F2})!");
            }
            else
            {
                RecordNote($"[OK] No:73 Oto Tamir aracı onardı (HP={dmg.HealthNormalized:F2}).");
            }

            // 2) Test ATM (Tamir+Yakıt · 45 ₺)
            AtmTerminalInteractable atm = FindAnyObjectByType<AtmTerminalInteractable>();
            if (atm != null)
            {
                if (!mode.IsDriving) { mode.TryEnterVehicle(car, true); yield return new WaitForSeconds(1.1f); }
                hpField.SetValue(dmg, 25f);
                car.SetFuel(0.18f);
                if (data != null) data.money = 1000;
                int moneyBeforeAtm = data != null ? data.money : 1000;

                Vector3 atmCarPos = SedanVehicleController.FindClearSpot(car, SnapToGround(atm.transform.position) + Vector3.up * 0.28f, Quaternion.identity);
                car.TeleportAndReset(atmCarPos, Quaternion.identity);
                yield return new WaitForSeconds(0.8f);
                mode.RefreshInteractablesCache();
                yield return new WaitForSeconds(0.4f);

                if (mode.NearestInteractable != null && mode.NearestInteractable.Kind == InteractableKind.AtmTerminal)
                {
                    hub.TriggerTouchInteract();
                    yield return new WaitForSeconds(0.8f);
                }
                else
                {
                    // Fallback: step out on foot & use 2-step ATM confirm
                    mode.TryExitVehicle();
                    yield return new WaitForSeconds(1.1f);
                    mode.FootController.TeleportTo(SnapToGround(atm.transform.position - atm.transform.forward * 1.1f), Quaternion.LookRotation(atm.transform.forward));
                    mode.RefreshInteractablesCache();
                    yield return new WaitForSeconds(0.5f);
                    hub.TriggerTouchInteract();
                    yield return new WaitForSeconds(0.6f);
                    hub.TriggerTouchInteract();
                    yield return new WaitForSeconds(0.6f);
                }

                if (dmg.HealthNormalized < 0.9f || car.Fuel < 0.9f)
                {
                    RecordLogicIssue("repair_atm_failed",
                        $"Haritada 'ATM (Tamir+Yakıt · 45 ₺)' olarak gösterilen ATM hasarlı aracı onarmadı (HP={dmg.HealthNormalized:F2}, Fuel={car.Fuel:F2})!");
                }
                else
                {
                    RecordNote($"[OK] ATM (Tamir+Yakıt) aracı onardı ve depoyu doldurdu (HP={dmg.HealthNormalized:F2}, Bakiye {moneyBeforeAtm}->{data?.money}).");
                }
                yield return RecoverCleanOnFootState();
            }

            // 3) Test Çamtepe Oto Yıkama (StationWorldPos = 124, 0, -14.5) from realistic bay apron (~8m out)
            if (CarWashStationController.Instance != null)
            {
                if (!mode.IsDriving) { mode.TryEnterVehicle(car, true); yield return new WaitForSeconds(1.1f); }
                hpField.SetValue(dmg, 25f);
                if (data != null) { data.vehicleCareBodyDamage = 0.5f; data.money = 1000; }

                Vector3 washApron = SedanVehicleController.FindClearSpot(car, SnapToGround(CarWashStationController.StationWorldPos) + Vector3.up * 0.28f, Quaternion.identity);
                car.TeleportAndReset(washApron, Quaternion.identity);
                yield return new WaitForSeconds(0.7f);
                CarWashStationController.Instance.StartWash(mode);
                yield return new WaitForSeconds(4.6f);

                if (dmg.HealthNormalized < 0.9f)
                {
                    RecordLogicIssue("repair_carwash_failed",
                        $"Haritada tamir/bakım noktası olarak gösterilen Çamtepe Oto Yıkama oyuncunun kendi aracının kaporta hasarını gidermedi (HP={dmg.HealthNormalized:F2}, parkMesafesi={Vector3.Distance(Flat(car.transform.position), Flat(CarWashStationController.StationWorldPos)):F1}m)!");
                }
                else
                {
                    RecordNote($"[OK] Çamtepe Oto Yıkama oyuncunun aracını yıkadı ve kaportayı yeniledi (HP={dmg.HealthNormalized:F2}).");
                }
            }

            if (mode.IsDriving)
            {
                mode.TryExitVehicle();
                yield return new WaitForSeconds(1.3f);
            }
            yield return RecoverCleanOnFootState();
        }

        private IEnumerator AuditFarmSimulationLogic(PlayerModeController mode)
        {
            // Verify economic sanity of every crop (harvest revenue must exceed seed cost!)
            var crops = FarmEconomyManager.Crops;
            if (crops != null)
            {
                for (int i = 0; i < crops.Length; i++)
                {
                    var c = crops[i];
                    int grossSale = c.SellPrice;
                    if (grossSale <= c.SeedCost)
                    {
                        RecordLogicIssue($"farm_crop_unprofitable_{c.Type}",
                            $"Tarım ürünü '{c.NameTr}' zarar ettiriyor: tohum={c.SeedCost} ₺ ama satış={grossSale} ₺!");
                    }
                }
            }

            mode.FootController.TeleportTo(SnapToGround(new Vector3(152f, 1f, 6f)), Quaternion.identity);
            yield return new WaitForSeconds(0.6f);

            if (FarmPlotInteractable.AllPlots.Count > 0)
            {
                FarmPlotInteractable plot = FarmPlotInteractable.AllPlots[0];
                if (plot != null)
                {
                    SaveData d = FarmEconomyManager.Data;
                    if (d != null) d.money = Mathf.Max(d.money, 500);
                    FarmPanelController fp = FarmPanelController.EnsureInstance();
                    fp.Open();
                    yield return new WaitForSeconds(0.35f);
                    fp.Close();
                    yield return new WaitForSeconds(0.25f);
                    RecordNote($"[OK] Çiftlik tarlaları aktif ({FarmPlotInteractable.AllPlots.Count} parsel, {FarmAnimalController.AllAnimals.Count} çiftlik hayvanı).");
                }
            }
            yield return RecoverCleanOnFootState();
        }

        private IEnumerator AuditFishingAndValetLogic(PlayerModeController mode, InputHub hub)
        {
            // 1. Lake Fishing start & clean stop
            if (OurWorld.Fishing.FishingSession.Instance != null)
            {
                OurWorld.Fishing.FishingSession.Instance.BeginFishing(mode);
                yield return new WaitForSeconds(1.1f);
                OurWorld.Fishing.FishingSession.Instance.StopFishing();
                yield return new WaitForSeconds(0.35f);
                if (mode.IsModalLocked)
                {
                    RecordLogicIssue("fishing_left_modal_locked", "Balık tutmadan çıkıldığında oyuncu kontrol kilidi (IsModalLocked) açık kaldı!");
                }
                else
                {
                    RecordNote("[OK] Balıkçılık simülasyonu temiz başladı ve serbest dolaşıma temiz döndü.");
                }
            }

            // 2. Valet Parking Kiosk check
            if (ValetParkingJob.Instance != null)
            {
                mode.FootController.TeleportTo(SnapToGround(ValetParkingJob.StandPosition + new Vector3(0f, 0.5f, -1.2f)), Quaternion.identity);
                mode.RefreshInteractablesCache();
                yield return new WaitForSeconds(0.5f);
                if (mode.NearestInteractable != null)
                {
                    hub.TriggerTouchInteract();
                    yield return new WaitForSeconds(0.8f);
                    if (ValetParkingJob.Instance.IsShiftActive)
                    {
                        // Double tap at kiosk to end shift cleanly
                        hub.TriggerTouchInteract();
                        yield return new WaitForSeconds(0.35f);
                        hub.TriggerTouchInteract();
                        yield return new WaitForSeconds(0.5f);
                    }
                    RecordNote($"[OK] Vale simülasyonu kiosku aktif, vardiya sonrası durum: IsShiftActive={ValetParkingJob.Instance.IsShiftActive}.");
                }
            }
            yield return RecoverCleanOnFootState();
        }

        private IEnumerator AuditMissionFunAndHubLogic(PlayerModeController mode)
        {
            OurWorld.Missions.MissionManager mm = OurWorld.Missions.MissionManager.Instance;
            if (mm == null || mm.Catalog == null || mm.Catalog.missions == null || mm.Catalog.missions.Count == 0)
            {
                RecordLogicIssue("mission_catalog_empty", "MissionCatalog boş veya bulunamadı!");
                yield break;
            }

            // 1. Test 1-Tap Mission Hub across all 4 tabs and verify clean modal release
            MissionHubPanel hubPanel = MissionHubPanel.EnsureInstance();
            for (int t = 0; t < 4; t++)
            {
                hubPanel.Show(t);
                yield return new WaitForSeconds(0.12f);
            }
            hubPanel.Close();
            yield return new WaitForSeconds(0.12f);
            if (mode.IsModalLocked)
            {
                RecordLogicIssue("mission_hub_modal_leak", "Görev Merkezi (MissionHubPanel) kapatıldığında IsModalLocked açık kaldı!");
            }

            // 2. Test Quick-Approach launch & 3D ObjectiveBeacon world visibility
            OurWorld.Missions.MissionData sample = mm.Catalog.missions[0];
            bool started = mm.StartMissionWithQuickApproach(sample);
            yield return new WaitForSeconds(0.35f);

            if (!started || mm.ActiveMission != sample)
            {
                RecordLogicIssue("mission_quick_start_failed", "StartMissionWithQuickApproach görevi başlatamadı!");
            }
            else if (mm.Beacon != null && mm.CurrentTargetAnchor != null && !mm.Beacon.IsVisibleInWorld)
            {
                RecordLogicIssue("mission_3d_beacon_hidden", "Aktif görev hedefi varken 3D ObjectiveBeacon dünyada görünmüyor!");
            }
            else
            {
                RecordNote($"[OK] Görev Merkezi ({mm.Catalog.missions.Count} görev), Hızlı Başlangıç ve 3D Hedef Sütunu aktif.");
            }

            // 3. Test 1-Tap Dialogue Skip
            mm.ShowQuickNpcDialogue("Test Esnaf", "Görev diyalog geçme testi satırı.");
            yield return new WaitForSeconds(0.12f);
            if (mm.IsDialoguePlaying)
            {
                mm.SkipDialogue();
                yield return new WaitForSeconds(0.12f);
                if (mm.IsDialoguePlaying)
                {
                    RecordLogicIssue("dialogue_skip_failed", "SkipDialogue() çağrıldığı halde diyalog kapanmadı!");
                }
                else
                {
                    RecordNote("[OK] Tek dokunuşla diyalog geçme (SkipDialogue) sorunsuz çalıştı.");
                }
            }

            mm.CancelActiveMission(notifyToast: false);
            yield return RecoverCleanOnFootState();
        }

        private IEnumerator AuditNpcSidewalksAndMotorsportCircuits(PlayerModeController mode)
        {
            // 1. Verify spatial roadway detector & sidewalk snap push road centerlines onto sidewalks
            Vector3 roadProbe = new Vector3(12f, 0.1f, 136f); // Center of main boulevard
            if (!NpcSmartNavigation.IsOnVehicleRoadway(roadProbe, out _, out _))
            {
                RecordLogicIssue("npc_road_detector_miss", "Ana cadde merkezi (12, 0, 136) araç yolu olarak algılanmadı!");
            }
            else
            {
                Vector3 snapped = NpcSmartNavigation.SnapPointOffRoadwayToSidewalk(roadProbe);
                if (NpcSmartNavigation.IsOnVehicleRoadway(snapped, out _, out _, -0.15f))
                {
                    RecordLogicIssue("npc_sidewalk_snap_failed", $"SnapPointOffRoadwayToSidewalk noktayı asfalt dışına taşıyamadı ({snapped})!");
                }
                else
                {
                    RecordNote($"[OK] NPC yol koruma sistemi aktif (asfalt noktası {roadProbe} -> kaldırım {snapped}).");
                }
            }

            // 2. Verify GT Car Circuit & MotoGP Motorcycle Circuit + AI Bot Races
            KuzeyyakaMotorsportCircuitsBuilder circuits = KuzeyyakaMotorsportCircuitsBuilder.Instance;
            MotorsportCircuitRaceManager raceMgr = MotorsportCircuitRaceManager.EnsureInstance();
            if (circuits == null || circuits.CarSpline == null || circuits.MotoSpline == null)
            {
                RecordLogicIssue("motorsport_circuits_missing", "KuzeyyakaMotorsportCircuitsBuilder pistleri oluşturulmadı!");
                yield break;
            }

            // Test GT Car Bot Race launch & clean abort
            if (raceMgr.StartRace(MotorsportDiscipline.CarGtCircuit, 0))
            {
                yield return new WaitForSeconds(0.45f);
                if (!raceMgr.IsRaceActive || !mode.IsDriving)
                {
                    RecordLogicIssue("gt_car_race_start_failed", "GT Araba Pisti yarışı başladığında oyuncu araç içinde grid'e yerleşmedi!");
                }
                else
                {
                    RecordNote($"[OK] GT Araba Yarış Pisti aktif ({circuits.CarSpline.TotalLength:0}m tur uzunluğu, botlarla yarış başladı).");
                }
                raceMgr.AbortRaceAndReturnToPaddock(showToast: false);
                yield return new WaitForSeconds(0.25f);
            }

            // Test MotoGP Superbike Bot Race launch & clean dismount
            if (raceMgr.StartRace(MotorsportDiscipline.MotoGpCircuit, 0))
            {
                yield return new WaitForSeconds(0.45f);
                if (!raceMgr.IsRaceActive || mode.CurrentMode != ControlMode.Cycling || mode.CurrentBicycle == null || !mode.CurrentBicycle.IsTrackSuperbike)
                {
                    RecordLogicIssue("motogp_race_start_failed", "MotoGP Motor Pisti yarışı başladığında oyuncu 1000cc yarış motoruna yerleşmedi!");
                }
                else
                {
                    RecordNote($"[OK] MotoGP Motor Yarış Pisti aktif ({circuits.MotoSpline.TotalLength:0}m tur, 1000cc Superbike & 37° yatan botlar).");
                }
                raceMgr.AbortRaceAndReturnToPaddock(showToast: false);
                yield return new WaitForSeconds(0.25f);
            }

            if (mode.CurrentMode == ControlMode.Cycling)
            {
                mode.ForceDismountBicycleImmediate(KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn, Quaternion.identity);
                yield return new WaitForSeconds(0.2f);
            }
            yield return RecoverCleanOnFootState();
        }

        private IEnumerator AuditPolicePursuitAndEvasionLogic(PlayerModeController mode)
        {
            PoliceWantedSystem police = PoliceWantedSystem.EnsureInstance();
            if (police == null || !PoliceWantedSystem.PoliceSystemEnabled) yield break;

            police.ClearWantedQuietly();
            mode.FootController.TeleportTo(SnapToGround(new Vector3(0f, 1f, 0f)), Quaternion.identity);
            yield return new WaitForSeconds(0.4f);

            police.SetWantedLevel(1, announce: false);
            yield return new WaitForSeconds(0.8f);
            int initialCruisers = police.ActiveCruiserCount;

            // Flee / hide 210m away out of line-of-sight!
            Vector3 secretHideSpot = SnapToGround(new Vector3(110f, 1f, 248f));
            mode.FootController.TeleportTo(secretHideSpot, Quaternion.identity);

            float waited = 0f;
            while (police.IsWanted && waited < 21f)
            {
                yield return new WaitForSeconds(0.5f);
                waited += 0.5f;
            }

            if (police.IsWanted)
            {
                RecordLogicIssue("police_evade_broken",
                    $"Oyuncu suç mahallinden 240 m uzağa saklanmasına rağmen 1★ polis aranması {waited:F0} saniyede bile düşmedi (nearestCruiser={police.NearestCruiserDistance:F1}m)!");
                police.ClearWantedQuietly();
            }
            else
            {
                RecordNote($"[OK] Polis takibinden saklanarak kurtulma {waited:F1} sn içinde gerçekleşti (ilk ekip={initialCruisers}).");
            }
        }

        private IEnumerator AuditSportsArenasLogic(PlayerModeController mode, InputHub hub)
        {
            GameHUDController hud = FindAnyObjectByType<GameHUDController>();
            FieldInfo onFootField = hud != null
                ? typeof(GameHUDController).GetField("onFootControlsRoot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                : null;

            LiveFootballMatch football = FindAnyObjectByType<LiveFootballMatch>();
            if (football != null)
            {
                mode.StartArenaSport(football);
                yield return new WaitForSeconds(0.5f);
                GameObject joyRoot = hud != null && onFootField != null ? onFootField.GetValue(hud) as GameObject : null;
                if (joyRoot != null && !joyRoot.activeInHierarchy)
                {
                    RecordLogicIssue("football_joystick_hidden", "3v3 Halı Saha maçındayken mobil hareket joystick'i gizlendi!");
                }
                hub.SetTouchMove(new Vector2(0.4f, 0.9f));
                hub.SetTouchSprint(true);
                yield return new WaitForSeconds(0.5f);
                football.TriggerPrimaryAction();
                yield return new WaitForSeconds(0.15f);
                football.TriggerPrimaryRelease(0.35f);
                ClearAllTouchInputs();

                InvokePrivateMethod(mode, "ExitArenaSport");
                yield return new WaitForSeconds(0.4f);
                if (mode.CurrentMode != ControlMode.OnFoot)
                {
                    RecordLogicIssue("football_exit_mode", $"Halı sahadan çıkınca OnFoot moduna dönülmedi (mod={mode.CurrentMode})!");
                }
                else
                {
                    RecordNote("[OK] 3v3 Halı Saha maçına giriş, şut ve serbest dolaşıma çıkış temiz.");
                }
            }

            TennisCourt tennis = FindAnyObjectByType<TennisCourt>();
            if (tennis != null)
            {
                mode.StartTennisMatch(tennis);
                yield return new WaitForSeconds(0.45f);
                hub.SetTouchMove(new Vector2(0.7f, 0.2f));
                yield return new WaitForSeconds(0.35f);
                ClearAllTouchInputs();
                InvokePrivateMethod(mode, "ExitTennis");
                yield return new WaitForSeconds(0.4f);
                if (mode.CurrentMode != ControlMode.OnFoot)
                {
                    RecordLogicIssue("tennis_exit_mode", $"Tenis kortundan çıkınca OnFoot moduna dönülmedi (mod={mode.CurrentMode})!");
                }
            }
            yield return RecoverCleanOnFootState();
        }

        private IEnumerator AuditTacticalArenaCs2Logic(PlayerModeController mode, InputHub hub)
        {
            TacticalArenaMatch arena = FindAnyObjectByType<TacticalArenaMatch>();
            if (arena == null) yield break;

            Material skyBefore = RenderSettings.skybox;
            mode.StartArenaSport(arena);
            yield return new WaitForSeconds(0.6f);

            // Test CS2 3-slot switching: Karambit Knife -> Pistol -> Primary
            arena.EquipKnifeSlot();
            yield return new WaitForSeconds(0.25f);
            if (!arena.IsKnifeEquipped)
            {
                RecordLogicIssue("cs2_knife_slot_failed", "4v4 Taktik Arena'da Bıçak (Slot 3) kuşanma çalışmadı!");
            }
            arena.TriggerPrimaryAction();
            yield return new WaitForSeconds(0.2f);
            arena.TriggerPrimaryRelease(0.1f);

            arena.EquipPistolSlot();
            yield return new WaitForSeconds(0.25f);
            if (arena.IsKnifeEquipped)
            {
                RecordLogicIssue("cs2_pistol_slot_failed", "4v4 Taktik Arena'da Bıçaktan Tabancaya (Slot 2) geçiş çalışmadı!");
            }

            hub.SetTouchMove(new Vector2(0.25f, 0.85f));
            yield return new WaitForSeconds(0.45f);
            ClearAllTouchInputs();

            InvokePrivateMethod(mode, "ExitArenaSport");
            yield return new WaitForSeconds(0.5f);

            Camera cam = Camera.main;
            if (mode.CurrentMode != ControlMode.OnFoot || mode.IsModalLocked)
            {
                RecordLogicIssue("cs2_exit_locked", $"4v4 Taktik Arena çıkışında oyuncu kilitli kaldı (mod={mode.CurrentMode}, modal={mode.IsModalLocked})!");
            }
            if (cam == null || Vector3.Distance(cam.transform.position, mode.ActiveWorldPosition) > 25f)
            {
                RecordLogicIssue("cs2_exit_camera", "4v4 Taktik Arena çıkışında ana kamera oyuncuya geri dönmedi!");
            }
            if (skyBefore != null && RenderSettings.skybox == null)
            {
                RecordLogicIssue("cs2_exit_black_sky", "4v4 Taktik Arena çıkışında gökyüzü (skybox) null/siyah kaldı!");
            }
            RecordNote($"[OK] 4v4 CS2 Taktik Arena silah/bıçak geçişi ve serbest dolaşıma çıkış doğrulandı (konum={mode.ActiveWorldPosition:F1}).");
        }

        // =====================================================================
        // NAVIGATION & RECOVERY HELPERS
        // =====================================================================
        private IEnumerator EnsureEnteredOpenWorld()
        {
            float waited = 0f;
            while (PlayerModeController.Instance == null && waited < 18f)
            {
                yield return new WaitForSeconds(0.5f);
                waited += 0.5f;
            }
            yield return new WaitForSeconds(1.2f);
            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
            {
                MainMenuController.Instance.ResumeOrEnterWorld();
                yield return new WaitForSeconds(2.0f);
            }
        }

        private IEnumerator WalkAutonomouslyForSeconds(float duration)
        {
            InputHub hub = InputHub.Instance;
            PlayerModeController mode = PlayerModeController.Instance;
            if (hub == null || mode == null) yield break;

            float elapsed = 0f;
            float steerAngle = 0f;
            int step = 0;
            while (elapsed < duration)
            {
                step++;
                Transform ft = mode.FootController != null ? mode.FootController.transform : mode.transform;
                Vector3 origin = ft.position + Vector3.up * 0.9f;
                if (Physics.SphereCast(origin, 0.32f, ft.forward, out RaycastHit hit, 2.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(ft) && hit.normal.y < 0.55f)
                {
                    steerAngle += 75f;
                }

                float rad = steerAngle * Mathf.Deg2Rad;
                Vector2 move = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)).normalized;
                hub.SetTouchMove(move);
                hub.SetTouchSprint(step % 3 != 0);
                if (step % 7 == 0) hub.TriggerTouchJump();
                hub.AddTouchLookDelta(new Vector2(Mathf.Sin(Time.time * 1.3f) * 14f, 0f));

                yield return new WaitForSeconds(0.35f);
                elapsed += 0.35f;
            }
            ClearAllTouchInputs();
        }

        private IEnumerator DriveAutonomouslyForSeconds(float duration)
        {
            InputHub hub = InputHub.Instance;
            PlayerModeController mode = PlayerModeController.Instance;
            if (hub == null || mode == null) yield break;

            float elapsed = 0f;
            while (elapsed < duration && mode.IsDriving && mode.CurrentVehicle != null)
            {
                Transform ct = mode.CurrentVehicle.transform;
                bool obstacleLeft = Physics.Raycast(ct.position + Vector3.up * 0.8f, (ct.forward - ct.right * 0.35f).normalized, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool obstacleRight = Physics.Raycast(ct.position + Vector3.up * 0.8f, (ct.forward + ct.right * 0.35f).normalized, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blockedCenter = Physics.Raycast(ct.position + Vector3.up * 0.8f, ct.forward, 4.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                if (blockedCenter)
                {
                    hub.SetTouchGas(false);
                    hub.SetTouchBrake(true);
                    hub.SetTouchSteerRight(true);
                    yield return new WaitForSeconds(0.6f);
                    hub.ClearDrivingTouchInputs();
                    elapsed += 0.6f;
                    continue;
                }

                hub.SetTouchBrake(false);
                hub.SetTouchGas(true);
                hub.SetTouchSteerRight(obstacleLeft && !obstacleRight);
                hub.SetTouchSteerLeft(obstacleRight && !obstacleLeft);
                yield return new WaitForSeconds(0.3f);
                elapsed += 0.3f;
            }
            ClearAllTouchInputs();
        }

        private IEnumerator RecoverCleanOnFootState()
        {
            ClearAllTouchInputs();
            if (WhatsNewOverlay.IsShowing) WhatsNewOverlay.Hide();
            if (AppUpdateOverlay.IsShowing) AppUpdateOverlay.Hide();
            CarryableProp.DropHeldPropIfAny();

            if (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing)
            {
                OurWorld.Fishing.FishingSession.Instance.StopFishing();
            }

            PlayerModeController mode = PlayerModeController.Instance;
            InputHub hub = InputHub.Instance;

            for (int i = 0; i < 6; i++)
            {
                bool anyModal = MainMenuController.IsMenuActive ||
                                (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen) ||
                                (mode != null && mode.IsModalLocked);
                if (!anyModal) break;

                if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
                    MainMenuController.Instance.ResumeOrEnterWorld();
                else if (MainMenuController.Instance != null)
                    InvokePrivateMethod(MainMenuController.Instance, "HandleEscapePressed");

                hub?.TriggerTouchContinueDialogue();
                yield return new WaitForSeconds(0.25f);
            }

            if (mode != null && mode.CurrentMode != ControlMode.OnFoot)
            {
                if (mode.IsDriving) mode.TryExitVehicle();
                else mode.SetOnFootMode(true);
                yield return new WaitForSeconds(0.45f);
                if (mode.CurrentMode != ControlMode.OnFoot) mode.SetOnFootMode(true);
            }

            if (mode != null && mode.IsModalLocked)
            {
                List<object> locks = new List<object>();
                foreach (object o in mode.ActiveModalLocks) locks.Add(o);
                for (int i = 0; i < locks.Count; i++) mode.SetModalLock(locks[i], false);
                mode.SetDialogueActive(false);
            }

            mode?.FootController?.SetMovementEnabled(true);
        }

        private static void ClearAllTouchInputs()
        {
            InputHub hub = InputHub.Instance;
            if (hub == null) return;
            hub.SetTouchMove(Vector2.zero);
            hub.SetTouchSprint(false);
            hub.ClearDrivingTouchInputs();
        }

        private static Vector3 SnapToGround(Vector3 worldPos)
        {
            if (Physics.Raycast(new Vector3(worldPos.x, worldPos.y + 12f, worldPos.z), Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.normal.y > 0.65f)
            {
                return hit.point + Vector3.up * 0.12f;
            }
            return new Vector3(worldPos.x, Mathf.Max(0.15f, worldPos.y), worldPos.z);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static void InvokePrivateMethod(object target, string methodName)
        {
            if (target == null) return;
            MethodInfo m = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            m?.Invoke(target, null);
        }

        private void FinishAudit(Action<string> onFinished)
        {
            string report = BuildAuditReportText();
            IsAuditRunning = false;
            ClearAllTouchInputs();
            UnsubscribeHooks();
            SetHudVisible(false);
            onFinished?.Invoke(report);
        }

        public string BuildAuditReportText()
        {
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine("==== OUR WORLD / GRIDROAM — GENERAL GAMEPLAY BOT & LOGIC AUDIT REPORT ====");
            sb.AppendLine($"Tarih: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Mantık Hatası Sayısı (Logic Violations): {_logicIssues.Count}");
            sb.AppendLine($"Çalışma Zamanı Hatası (Exceptions/Errors): {_runtimeErrors.Count}");
            sb.AppendLine();

            sb.AppendLine("---- TESPİT EDİLEN MANTIK HATALARI ----");
            if (_logicIssues.Count == 0) sb.AppendLine("(Yok — Tüm mantık kontrolleri temiz geçti!)");
            else for (int i = 0; i < _logicIssues.Count; i++) sb.AppendLine($"  {i + 1}. {_logicIssues[i]}");
            sb.AppendLine();

            sb.AppendLine("---- ÇALIŞMA ZAMANI HATALARI (EXCEPTIONS / ERRORS) ----");
            if (_runtimeErrors.Count == 0) sb.AppendLine("(Yok — Sıfır Exception / Error!)");
            else for (int i = 0; i < _runtimeErrors.Count; i++) sb.AppendLine($"  {i + 1}. {_runtimeErrors[i]}");
            sb.AppendLine();

            sb.AppendLine("---- OYNANIŞ GÜNLÜĞÜ (NOTES) ----");
            for (int i = 0; i < _notes.Count; i++) sb.AppendLine($"  • {_notes[i]}");

            return sb.ToString();
        }

        // =====================================================================
        // COMPACT DARK-GLASS OVERLAY PILL
        // =====================================================================
        private void BuildOverlayHud()
        {
            OurWorldUiKit.EnsureInitialized();
            _hudCanvasGo = new GameObject("GeneralGameplayBotCanvas", typeof(Canvas), typeof(CanvasScaler));
            _hudCanvasGo.transform.SetParent(transform, false);
            Canvas c = _hudCanvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 95;
            OurWorldUiKit.ApplyResponsiveScaler(_hudCanvasGo.GetComponent<CanvasScaler>());

            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(_hudCanvasGo.transform);
            _hudPillGo = new GameObject("BotStatusPill", typeof(RectTransform), typeof(Image));
            _hudPillGo.transform.SetParent(safe, false);
            RectTransform rt = _hudPillGo.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(680f, 42f);
            rt.anchoredPosition = new Vector2(0f, -12f);

            Image bg = _hudPillGo.GetComponent<Image>();
            bg.color = new Color(0.05f, 0.08f, 0.13f, 0.88f);
            bg.raycastTarget = false;

            _hudText = OurWorldUiKit.CreateStretchText("Label", _hudPillGo.transform, "", 16, FontStyle.Bold,
                new Color(0.20f, 0.82f, 0.75f, 1f), TextAnchor.MiddleCenter);
            _hudText.raycastTarget = false;
        }

        private void SetHudVisible(bool visible)
        {
            if (_hudCanvasGo != null && _hudCanvasGo.activeSelf != visible)
                _hudCanvasGo.SetActive(visible);
        }

        private void RefreshOverlayHud()
        {
            if (_hudText == null || _hudCanvasGo == null || !_hudCanvasGo.activeSelf) return;
            string modeTag = IsAuditRunning ? "DENETİM TURU" : "CANLI BOT [F9]";
            _hudText.text = $"🤖 {modeTag}  ·  {CurrentPhaseLabel}  ·  Mantık:{_logicIssues.Count}  Hata:{_runtimeErrors.Count}";
        }
    }
}
