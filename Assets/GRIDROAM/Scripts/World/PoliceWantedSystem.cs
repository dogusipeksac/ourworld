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
    /// GTA 6-grade 1-to-5 Star Wanted Level & Live Turkish Police / Zabıta Pursuit System:
    /// - Escalating 1..5 Star Wanted HUD (top-right flashing Red/Blue stars + Evading progress bar).
    /// - Real pursuing Turkish Police Interceptor Cruisers (155 POLİS white-and-blue livery, animated
    ///   flashing Red/Blue roof strobe lightbars, procedural Doppler-scaled two-tone European sirens,
    ///   obstacle-aware road chase AI, stuck-reverse recovery & PIT intercept maneuvers).
    /// - Active Foot Police Officers deploying from cruisers to chase, fight, or BUST ("YAKALANDIN!")
    ///   on-foot suspects (who can also be dodged or knocked out in fair combat!).
    /// - Stealth & Line-of-Sight Evasion (crouching/hiding behind buildings breaks sight -> Evading timer -> Escaped!).
    /// - Pay'n'Spray instant star clearing when repainting your vehicle at No:73 Oto Tamir & Modifiye!
    /// </summary>
    public sealed class PoliceWantedSystem : MonoBehaviour
    {
        /// <summary>
        /// Master switch for the compact Sultanbeyli mobile Soft Wanted & Traffic Patrol system
        /// (1..3 Stars, road-aligned cruisers & officers, alley evasion, No:73 Pay'n'Spray, and Pay Fine).
        /// </summary>
        public static readonly bool PoliceSystemEnabled = true;
        public const int MaxWantedStars = 3;

        public static PoliceWantedSystem Instance { get; private set; }

        private sealed class PoliceCruiser
        {
            public GameObject Root;
            public Rigidbody Rb;
            public Transform[] Wheels;
            public Renderer RedStrobe;
            public Renderer BlueStrobe;
            public Light StrobeLight;
            public AudioSource SirenSource;
            public float Speed;
            public float StuckTimer;
            public float TotalStuckSeconds;
            public float ReverseTimer;
            public float RamCooldown;
            public Vector3 LastPos;
            public bool OfficerDeployed;
        }

        private sealed class PoliceOfficer
        {
            public GameObject Root;
            public Rigidbody Rb;
            public ProceduralHumanoid Humanoid;
            public float Health;
            public float HitCooldown;
            public float KnockdownTimer;
            public float PunchCooldown;
            public float PendingPunchTimer;
            public Vector3 StumbleVel;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private readonly List<PoliceCruiser> _cruisers = new List<PoliceCruiser>(4);
        private readonly List<PoliceOfficer> _officers = new List<PoliceOfficer>(4);
        private readonly List<Vector3> _radarBlips = new List<Vector3>(8);
        private readonly List<Material> _ownedMats = new List<Material>(16);

        private Material _bodyWhiteMat;
        private Material _stripeBlueMat;
        private Material _glassDarkMat;
        private Material _wheelDarkMat;
        private Material _redLitMat;
        private Material _redDimMat;
        private Material _blueLitMat;
        private Material _blueDimMat;
        private Material _officerUniformMat;
        private Material _goldBadgeMat;
        private AudioClip _sirenClip;

        // Wanted State
        private int _wantedLevel;
        private float _heatAccum;
        private float _evadeTimer;
        // Where police last saw the player. While the player is out of sight, units search there instead of
        // homing in on the player's true position — otherwise hiding could never work.
        private Vector3 _lastSeenPos;
        private Vector3 _chasePos;
        private float _evadeDuration = 15f;
        private bool _inPoliceSight;
        private bool _hadUnitThisChase;
        private float _bustProgress;
        private bool _isBustingRoutine;
        private float _spawnCheckTimer;
        private float _strobeClock;
        private float _sightCheckTimer;

        // Top-Right GTA 6 Wanted HUD
        private GameObject _hudRoot;
        private Text[] _starTexts = new Text[5];
        private Text _statusBadgeText;
        private Image _evadeBarFill;
        private GameObject _evadeBarBg;
        private GameObject _bustBarBg;
        private Image _bustBarFill;
        private Text _bustLabel;
        private GameObject _bustedBanner;
        private Text _bustedBannerTitle;
        private Text _bustedBannerSub;
        private CanvasGroup _bustedBannerGroup;
        private Button _payFineBtn;
        private Text _payFineLabel;
        private float _speedRadarCooldown;

        public int CurrentFineAmount => Mathf.Max(0, _wantedLevel * 75);

        public int WantedLevel => _wantedLevel;
        public bool IsWanted => _wantedLevel > 0;
        public bool IsEvading => _wantedLevel > 0 && !_inPoliceSight;
        public bool IsInPoliceSight => _wantedLevel > 0 && _inPoliceSight;
        public int ActiveCruiserCount => _cruisers.Count;
        public int ActiveOfficerCount => _officers.Count;
        public float NearestCruiserDistance
        {
            get
            {
                PlayerModeController m = PlayerModeController.Instance;
                if (m == null || _cruisers.Count == 0) return float.MaxValue;
                Vector3 p = m.ActiveWorldPosition;
                float best = float.MaxValue;
                for (int i = 0; i < _cruisers.Count; i++)
                {
                    if (_cruisers[i]?.Root == null) continue;
                    float d = Vector3.Distance(_cruisers[i].Root.transform.position, p);
                    if (d < best) best = d;
                }
                return best;
            }
        }
        public bool IsBusting => _isBustingRoutine;
        public bool WasLastClearByBusted { get; private set; }
        public IReadOnlyList<Vector3> ActivePolicePositions => _radarBlips;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!PoliceSystemEnabled) return;
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_PoliceWantedSystem");
            go.AddComponent<PoliceWantedSystem>();
        }

        public static PoliceWantedSystem EnsureInstance()
        {
            if (!PoliceSystemEnabled) return null;
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_PoliceWantedSystem");
            return go.AddComponent<PoliceWantedSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildMaterialsAndAudio();
        }

        private IEnumerator Start()
        {
            yield return null;
            OurWorldUiKit.EnsureInitialized();
            BuildWantedHud();
        }

        private void OnDestroy()
        {
            DespawnAllUnits();
            if (_sirenClip != null) Destroy(_sirenClip);
            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            _ownedMats.Clear();
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // PUBLIC API (OFFENSE HEAT, PAY'N'SPRAY CLEAR, OFFICER COMBAT, BUST)
        // =====================================================================
        public void AddCrimeHeat(float heatDelta, Vector3 crimePos, string reasonLabel = null)
        {
            if (!PoliceSystemEnabled || _isBustingRoutine || PrisonSystem.IsPlayerInPrison) return;
            _heatAccum = Mathf.Clamp(_heatAccum + Mathf.Max(0.2f, heatDelta), 0f, 8f);

            int targetStars = _heatAccum >= 4.6f ? 3
                : _heatAccum >= 2.4f ? 2
                : (_heatAccum >= 1.0f ? 1 : 0);

            if (targetStars > _wantedLevel)
            {
                SetWantedLevel(targetStars, announce: true);
            }
            else if (_wantedLevel > 0)
            {
                // Committing another crime while wanted immediately refreshes police lock!
                _inPoliceSight = true;
                _evadeTimer = 0f;
            }
        }

        public void SetWantedLevel(int stars, bool announce = true)
        {
            if (!PoliceSystemEnabled || PrisonSystem.IsPlayerInPrison) stars = 0;
            stars = Mathf.Clamp(stars, 0, MaxWantedStars);
            int prev = _wantedLevel;
            _wantedLevel = stars;

            if (stars <= 0)
            {
                _heatAccum = 0f;
                _evadeTimer = 0f;
                _bustProgress = 0f;
                _inPoliceSight = false;
                _hadUnitThisChase = false;
                DespawnAllUnits();
                RefreshHudVisibility();
                return;
            }

            _evadeDuration = 10f + stars * 2.5f;
            _evadeTimer = 0f;
            _inPoliceSight = true;
            if (PlayerModeController.Instance != null)
            {
                _lastSeenPos = PlayerModeController.Instance.ActiveWorldPosition;
                _chasePos = _lastSeenPos;
            }
            if (prev <= 0)
            {
                _spawnCheckTimer = 0.10f;
                _hadUnitThisChase = false;
            }
            WasLastClearByBusted = false;

            // Immediately dispatch a real 155 POLİS cruiser so police visibly arrive right away!
            if (_cruisers.Count == 0 && PlayerModeController.Instance != null)
            {
                TrySpawnPoliceCruiser(_lastSeenPos);
            }

            if (announce && stars > prev)
            {
                bool en = LocalizationService.IsEnglish;
                string starStr = new string('★', stars);
                NeighborhoodConsequenceSystem.EnsureInstance().PlayZabitaWhistle(0.68f);
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"🚨 WANTED LEVEL {starStr} — Police patrol units are pursuing! Hide or respray your car!"
                    : $"🚨 ARANMA SEVİYESİ {starStr} — Polis devriyesi peşinde! Saklan veya garajda arabanı boyat!");
            }

            RefreshHudVisibility();
        }

        public void ClearWantedFromRespray()
        {
            if (_wantedLevel <= 0) return;
            int oldStars = _wantedLevel;
            SetWantedLevel(0, announce: false);
            NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
            GameFeelAudio.PlayMilestoneFanfare();
            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"✨ Pay'n'Spray! Fresh coat of paint cleared your {oldStars}-Star Wanted Level!"
                : $"✨ Araç boyandı! {oldStars} yıldızlı polis araması tamamen silindi!");
        }

        public void ClearWantedQuietly()
        {
            SetWantedLevel(0, announce: false);
        }

        /// <summary>Soft Wanted peaceful option: pay the municipal/traffic fine to clear stars immediately.</summary>
        public bool TryPayFineToClear()
        {
            if (_wantedLevel <= 0 || _isBustingRoutine) return false;
            bool en = LocalizationService.IsEnglish;
            int fine = CurrentFineAmount;
            SaveManager sm = SaveManager.Instance;
            if (sm != null && !sm.TrySpend(fine))
            {
                GameFeelAudio.PlayUiClick();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"Need {fine} ₺ to pay the patrol fine — hide in alleys to evade instead!"
                    : $"Devriye cezasını ödemek için {fine} ₺ gerekli — bunun yerine ara sokaklara saklan!");
                return false;
            }
            int cleared = _wantedLevel;
            SetWantedLevel(0, announce: false);
            NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
            GameFeelAudio.PlayCoinChime();
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"✓ Paid {fine} ₺ traffic/patrol fine — {cleared}-Star Wanted Level cleared!"
                : $"✓ {fine} ₺ devriye cezası ödendi — {cleared} yıldızlı arama silindi!");
            return true;
        }

        public bool TriggerBustedIfWanted()
        {
            if (_wantedLevel <= 0 || _isBustingRoutine) return false;
            StartCoroutine(BustedSequenceRoutine(fromKnockout: false));
            return true;
        }

        public bool TriggerArrestFromKnockout()
        {
            if (_wantedLevel <= 0 || _isBustingRoutine) return false;
            StartCoroutine(BustedSequenceRoutine(fromKnockout: true));
            return true;
        }

        public bool TryReceivePlayerPunch(Vector3 strikeCenter, float radius, Vector3 attackerPos, Vector3 punchDir, int comboStep)
        {
            if (_officers.Count == 0) return false;
            PoliceOfficer best = null;
            float maxR = radius + 0.58f;
            float bestSq = maxR * maxR;

            for (int i = 0; i < _officers.Count; i++)
            {
                PoliceOfficer o = _officers[i];
                if (o == null || o.Root == null || o.HitCooldown > 0f || o.KnockdownTimer > 0f) continue;
                Vector3 d = (o.Root.transform.position + Vector3.up * 1.0f) - strikeCenter;
                if (Mathf.Abs(d.y) > 1.8f) continue;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = o;
                }
            }

            if (best == null) return false;

            Vector3 knockDir = punchDir;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.01f) knockDir = best.Root.transform.position - attackerPos;
            knockDir.y = 0f;
            knockDir = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized : Vector3.forward;

            float dmg = comboStep >= 2 ? 50f : (comboStep == 1 ? 35f : 30f);
            best.Health = Mathf.Max(0f, best.Health - dmg);
            bool en = LocalizationService.IsEnglish;

            // Fighting back resets bust progress & adds heat!
            _bustProgress = Mathf.Max(0f, _bustProgress - 0.55f);
            AddCrimeHeat(1.4f, best.Root.transform.position, "Officer");

            if (best.Health <= 0f)
            {
                best.KnockdownTimer = 18.0f;
                best.HitCooldown = 1.2f;
                best.PendingPunchTimer = 0f;
                best.StumbleVel = knockDir * 7.6f;
                best.Root.transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);
                best.Humanoid?.PlayKnockdown(18.0f);

                VisualEffectsManager.SpawnFloatingText(
                    best.Root.transform.position + Vector3.up * 1.65f,
                    en ? "💫 OFFICER DOWN!" : "💫 POLİS BAYILDI!",
                    new Color(1.0f, 0.86f, 0.22f), scale: 1.18f, duration: 1.4f);
                GameFeelAudio.SpawnBurst(best.Root.transform.position + Vector3.up * 1.25f, new Color(1.0f, 0.88f, 0.26f), count: 14, spread: 0.65f);
                GameFeelAudio.TriggerHitstop(0.068f, slowScale: 0.18f);
                NpcSpeechBubbleManager.Say(best.Root.transform, en ? "Police Officer" : "Polis Memuru",
                    en ? "😵 Officer down... send backup!" : "😵 Merkez... destek ekip gönderin...", 3.2f, NpcBubbleMood.Alert, 2.08f);
            }
            else
            {
                best.HitCooldown = 0.24f;
                best.StumbleVel = knockDir * 4.2f;
                best.Humanoid?.PlayHitReact();
                VisualEffectsManager.SpawnFloatingText(
                    best.Root.transform.position + Vector3.up * 1.55f,
                    $"-{Mathf.RoundToInt(dmg)}",
                    new Color(1.0f, 0.65f, 0.24f), scale: 0.90f, duration: 0.65f);
                NpcSpeechBubbleManager.Say(best.Root.transform, en ? "Police Officer" : "Polis Memuru",
                    en ? "Resisting arrest! Back down!" : "Polise mukavemet! Teslim ol!", 2.5f, NpcBubbleMood.Alert, 2.08f);
            }

            return true;
        }

        // =====================================================================
        // UPDATE LOOP — PURSUIT AI, SIRENS, EVASION, BUSTING & STAR HUD
        // =====================================================================
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Downtown Speed Radar / Traffic Patrol enforcement (respects active Night Races & modals!)
            if (_speedRadarCooldown > 0f) _speedRadarCooldown -= dt;
            if (_wantedLevel == 0 && !_isBustingRoutine && _speedRadarCooldown <= 0f)
            {
                PlayerModeController pm = PlayerModeController.Instance;
                bool inRace = NightRacingAndDriftManager.Instance != null && NightRacingAndDriftManager.Instance.IsRaceActive;
                if (pm != null && pm.IsDriving && pm.CurrentVehicle != null && !pm.IsModalLocked && !MainMenuController.IsMenuActive && !inRace)
                {
                    Vector3 vp = pm.CurrentVehicle.transform.position;
                    bool inTownZone = Mathf.Abs(vp.x) < 145f && Mathf.Abs(vp.z) < 165f;
                    if (inTownZone && pm.CurrentVehicle.SpeedKmh >= 88f)
                    {
                        _speedRadarCooldown = 48f;
                        bool en = LocalizationService.IsEnglish;
                        pm.RaiseStatusMessage(en
                            ? "📸 SPEED RADAR FLASH! Exceeded 85 km/h in downtown Sultanbeyli — Traffic Patrol alerted!"
                            : "📸 HIZ RADARI ÇAKTI! Şehir içinde 85 km/s aşıldı — Trafik devriyesi peşinde!");
                        AddCrimeHeat(1.15f, vp, en ? "Speed Radar" : "Hız Radarı");
                    }
                }
            }

            if (_wantedLevel <= 0 || _isBustingRoutine)
            {
                if (_radarBlips.Count > 0) _radarBlips.Clear();
                return;
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.IsModalLocked || MainMenuController.IsMenuActive)
            {
                // Mute active cruiser sirens cleanly during dialogue, phone, or menu pause!
                for (int i = 0; i < _cruisers.Count; i++)
                {
                    if (_cruisers[i]?.SirenSource != null) _cruisers[i].SirenSource.volume = 0f;
                }
                return;
            }

            Vector3 playerPos = mode.ActiveWorldPosition;
            bool playerDriving = mode.IsDriving;
            bool playerCrouching = !playerDriving && mode.FootController != null && mode.FootController.IsCrouching;

            _strobeClock += dt * 7.5f;
            bool redPhase = Mathf.FloorToInt(_strobeClock) % 2 == 0;

            if (_cruisers.Count > 0 || _officers.Count > 0) _hadUnitThisChase = true;

            // Evaluate Line-of-Sight BEFORE updating _lastSeenPos or recycling distant cruisers so a player
            // who flees out of sight never psychically leaks their secret hiding coordinates to distant units!
            _sightCheckTimer -= dt;
            if (_sightCheckTimer <= 0f)
            {
                _sightCheckTimer = 0.35f;
                if (_cruisers.Count == 0 && _officers.Count == 0)
                {
                    // Unlock passive evasion if no unit exists (or after initial spawn attempt) so off-road hiding never softlocks
                    _inPoliceSight = false;
                }
                else
                {
                    float detectDist = playerCrouching ? 20f : (playerDriving ? 48f : 40f);
                    _inPoliceSight = CheckAnyPoliceSeesPlayer(playerPos, detectDist);
                }
            }

            if (_inPoliceSight) _lastSeenPos = playerPos;
            _chasePos = _inPoliceSight ? playerPos : _lastSeenPos;

            // 1. Maintain strictly bounded mobile cruiser count (max 1 on Low / 1★, max 2 on Med 2-3★)
            _spawnCheckTimer -= dt;
            if (_spawnCheckTimer <= 0f)
            {
                _spawnCheckTimer = 2.0f;
                bool lowTier = GraphicsProfileManager.Instance != null &&
                               GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
                int desiredCruisers = lowTier ? 1 : (_wantedLevel >= 2 ? 2 : 1);
                if (_cruisers.Count < desiredCruisers && (_inPoliceSight || !_hadUnitThisChase))
                {
                    TrySpawnPoliceCruiser(_chasePos);
                }
                // If player is on foot AND currently spotted in a tight alley where cruisers can't pull right up,
                // dispatch a foot officer. Never magically spawn an officer next to a player who already broke sight!
                int maxOfficers = lowTier ? 1 : 2;
                if (!playerDriving && _inPoliceSight && _officers.Count < maxOfficers && _cruisers.Count > 0)
                {
                    bool anyNearCruiser = false;
                    for (int ci = 0; ci < _cruisers.Count; ci++)
                    {
                        if (_cruisers[ci]?.Root != null && Vector3.Distance(_cruisers[ci].Root.transform.position, playerPos) < 22f)
                        {
                            anyNearCruiser = true;
                            break;
                        }
                    }
                    if (!anyNearCruiser && _officers.Count == 0)
                    {
                        TrySpawnFootOfficerNearby(_chasePos);
                    }
                }
            }

            // 2. Update cruisers & officers + rebuild radar blips
            _radarBlips.Clear();
            UpdateCruisers(dt, playerPos, playerDriving, redPhase);
            UpdateOfficers(dt, playerPos, playerDriving);

            if (_cruisers.Count > 0 || _officers.Count > 0) _hadUnitThisChase = true;

            if (_inPoliceSight)
            {
                _evadeTimer = Mathf.Max(0f, _evadeTimer - dt * 2.2f);
            }
            else
            {
                _evadeTimer += dt;
                if (_evadeTimer >= _evadeDuration)
                {
                    CompleteEscape();
                    return;
                }
            }

            // 4. Update HUD Star Flash & Evasion / Bust Bars
            UpdateHudAnimations(redPhase);
        }

        private void CompleteEscape()
        {
            int escapedStars = _wantedLevel;
            SetWantedLevel(0, announce: false);
            NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.pursuitsEscapedCount++;
                SaveManager.Instance.Save();
            }
            int bonusRep = 20 + escapedStars * 15;
            NeighborhoodReputation.AddReputation(bonusRep);
            GameFeelAudio.PlayMilestoneFanfare();

            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"🕶️ ESCAPED {escapedStars}-Star Police Pursuit! (+{bonusRep} Street Rep)"
                : $"🕶️ {escapedStars} Yıldızlı Polis Takibinden Kurtuldun! (+{bonusRep} Sokak Saygınlığı)");
        }

        private bool CheckAnyPoliceSeesPlayer(Vector3 playerPos, float maxDist)
        {
            Vector3 playerEye = playerPos + Vector3.up * 1.3f;
            float maxDistSq = maxDist * maxDist;

            for (int i = 0; i < _cruisers.Count; i++)
            {
                PoliceCruiser c = _cruisers[i];
                if (c == null || c.Root == null) continue;
                Vector3 cPos = c.Root.transform.position;
                Vector3 d = playerPos - cPos;
                d.y = 0f;
                if (d.sqrMagnitude > maxDistSq) continue;
                if (!Physics.Linecast(cPos + Vector3.up * 1.4f, playerEye, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    hit.transform.IsChildOf(c.Root.transform) ||
                    (PlayerModeController.Instance?.FootController != null && hit.transform.IsChildOf(PlayerModeController.Instance.FootController.transform)) ||
                    (PlayerModeController.Instance?.CurrentVehicle != null && hit.transform.IsChildOf(PlayerModeController.Instance.CurrentVehicle.transform)))
                {
                    return true;
                }
            }

            for (int i = 0; i < _officers.Count; i++)
            {
                PoliceOfficer o = _officers[i];
                if (o == null || o.Root == null || o.KnockdownTimer > 0f) continue;
                Vector3 oPos = o.Root.transform.position;
                Vector3 d = playerPos - oPos;
                d.y = 0f;
                if (d.sqrMagnitude > maxDistSq) continue;
                if (!Physics.Linecast(oPos + Vector3.up * 1.45f, playerEye, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    hit.transform.IsChildOf(o.Root.transform) ||
                    (PlayerModeController.Instance?.FootController != null && hit.transform.IsChildOf(PlayerModeController.Instance.FootController.transform)))
                {
                    return true;
                }
            }

            return false;
        }

        // =====================================================================
        // PURSUING POLICE CRUISERS (TURKISH 155 POLİS INTERCEPTORS)
        // =====================================================================
        private void UpdateCruisers(float dt, Vector3 playerPos, bool playerDriving, bool redPhase)
        {
            float playerSpeedMs = 0f;
            if (playerDriving && PlayerModeController.Instance?.CurrentVehicle != null)
            {
                playerSpeedMs = PlayerModeController.Instance.CurrentVehicle.SpeedKmh / 3.6f;
            }
            float maxSpeed = playerDriving
                ? Mathf.Clamp(Mathf.Max(18.0f + _wantedLevel * 3.0f, playerSpeedMs + 4.5f), 16.0f, 32.0f)
                : (15.5f + _wantedLevel * 2.5f);

            for (int i = _cruisers.Count - 1; i >= 0; i--)
            {
                PoliceCruiser c = _cruisers[i];
                if (c == null || c.Root == null)
                {
                    _cruisers.RemoveAt(i);
                    continue;
                }

                Transform tr = c.Root.transform;
                Vector3 pos = tr.position;
                _radarBlips.Add(pos);

                // Animate flashing Red/Blue strobe roof bar (skip PointLight on Low tier for mobile GPU budget)
                bool lowTier = GraphicsProfileManager.Instance != null &&
                               GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
                if (c.RedStrobe != null) c.RedStrobe.sharedMaterial = redPhase ? _redLitMat : _redDimMat;
                if (c.BlueStrobe != null) c.BlueStrobe.sharedMaterial = redPhase ? _blueDimMat : _blueLitMat;
                if (c.StrobeLight != null)
                {
                    bool near = !lowTier && (pos - playerPos).sqrMagnitude < 64f * 64f;
                    c.StrobeLight.enabled = near;
                    if (near) c.StrobeLight.color = redPhase ? new Color(1.0f, 0.14f, 0.14f) : new Color(0.14f, 0.45f, 1.0f);
                }

                // Distance-scaled European police siren volume
                float dist = Vector3.Distance(pos, playerPos);
                if (c.SirenSource != null)
                {
                    float sirenVol = Mathf.Clamp01(1f - (dist / 95f)) * 0.24f;
                    c.SirenSource.volume = sirenVol;
                    c.SirenSource.pitch = 0.96f + (i * 0.04f) + Mathf.Clamp(c.Speed * 0.004f, 0f, 0.08f);
                }

                // Recycle cruiser if player outran it by >155m
                if (dist > 155f)
                {
                    Destroy(c.Root);
                    _cruisers.RemoveAt(i);
                    if (_inPoliceSight) _spawnCheckTimer = 0.15f;
                    continue;
                }

                if (c.RamCooldown > 0f) c.RamCooldown -= dt;

                // Stop close to on-foot player & deploy chasing officer (strictly max 1 on Low, max 2 on Med)!
                float desiredStopDist = playerDriving ? 5.8f : 10.5f;
                Vector3 toTarget = _chasePos - pos;
                toTarget.y = 0f;
                float chaseDist = toTarget.magnitude;

                int maxOfficers = lowTier ? 2 : 4;
                bool playerSlowOrOnFoot = !playerDriving ||
                    (PlayerModeController.Instance?.CurrentVehicle != null && PlayerModeController.Instance.CurrentVehicle.SpeedKmh < 8f);
                if ((chaseDist <= desiredStopDist + 8.5f || (c.TotalStuckSeconds >= 1.5f && chaseDist <= 28f)) && playerSlowOrOnFoot && !c.OfficerDeployed)
                {
                    c.OfficerDeployed = true;
                    // If officer cap is full with distant officers, recycle the farthest one so THIS cruiser ALWAYS deploys officers!
                    int deployCount = lowTier ? 1 : 2;
                    for (int d = 0; d < deployCount; d++)
                    {
                        if (_officers.Count >= maxOfficers)
                        {
                            int farIdx = -1;
                            float farDist = 20f;
                            for (int oi = 0; oi < _officers.Count; oi++)
                            {
                                if (_officers[oi]?.Root == null) continue;
                                float od = Vector3.Distance(_officers[oi].Root.transform.position, playerPos);
                                if (od > farDist) { farDist = od; farIdx = oi; }
                            }
                            if (farIdx >= 0)
                            {
                                Destroy(_officers[farIdx].Root);
                                _officers.RemoveAt(farIdx);
                            }
                            else break;
                        }

                        Vector3[] doorOffsets =
                        {
                            tr.right * (d == 0 ? 2.45f : -2.45f) + tr.forward * 0.2f,
                            tr.right * (d == 0 ? -2.45f : 2.45f) - tr.forward * 0.3f,
                            -tr.forward * 3.4f + tr.right * (d == 0 ? 0.8f : -0.8f),
                            tr.forward * 3.4f + tr.right * (d == 0 ? -0.8f : 0.8f)
                        };
                        Vector3 exitPos = Vector3.zero;
                        bool foundClearDoor = false;
                        for (int oi = 0; oi < doorOffsets.Length; oi++)
                        {
                            Vector3 candDoor = pos + doorOffsets[oi];
                            if (!TrySampleRoadGroundY(candDoor, out float gy) || gy > 0.55f) continue;
                            candDoor.y = gy + 0.02f;
                            if (Physics.CheckCapsule(candDoor + Vector3.up * 0.45f, candDoor + Vector3.up * 1.65f, 0.34f,
                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            {
                                continue;
                            }
                            exitPos = candDoor;
                            foundClearDoor = true;
                            break;
                        }
                        if (foundClearDoor)
                        {
                            SpawnFootOfficer(exitPos);
                        }
                    }
                    NeighborhoodConsequenceSystem.EnsureInstance().PlayZabitaWhistle(0.55f);
                }

                // Stuck reverse escape
                if (c.ReverseTimer > 0f)
                {
                    c.ReverseTimer -= dt;
                    c.Speed = Mathf.Lerp(c.Speed, -6.0f, 1f - Mathf.Exp(-5f * dt));
                    tr.Rotate(0f, (i % 2 == 0 ? 60f : -60f) * dt, 0f);
                }
                else if (chaseDist <= desiredStopDist)
                {
                    c.Speed = Mathf.Lerp(c.Speed, 0f, 1f - Mathf.Exp(-6.5f * dt));
                }
                else
                {
                    // Smart obstacle-avoiding pursuit steering (ground-safe multi-ray fan!)
                    Vector3 desiredDir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : tr.forward;
                    Vector3 steerDir = ComputeCruiserSteering(tr, desiredDir);
                    Quaternion targetRot = Quaternion.LookRotation(steerDir, Vector3.up);
                    float turnRate = Mathf.Lerp(3.8f, 6.2f, Mathf.Clamp01(c.Speed / 12f));
                    tr.rotation = Quaternion.Slerp(tr.rotation, targetRot, 1f - Mathf.Exp(-turnRate * dt));

                    float targetSpd = chaseDist < 15f ? Mathf.Min(maxSpeed, 11.5f) : maxSpeed;
                    c.Speed = Mathf.Lerp(c.Speed, targetSpd, 1f - Mathf.Exp(-3.0f * dt));
                }

                Vector3 move = tr.forward * (c.Speed * dt);
                // Check solid building/wall collision in BOTH forward AND reverse motion so cruisers NEVER clip through buildings!
                RaycastHit hit = default;
                Vector3 travelDir = c.Speed >= 0f ? tr.forward : -tr.forward;
                float absSpd = Mathf.Abs(c.Speed);
                bool blockedAhead = absSpd > 0.25f &&
                    Physics.BoxCast(pos + Vector3.up * 1.15f, new Vector3(0.86f, 0.42f, 0.78f), travelDir, out hit,
                        tr.rotation, absSpd * dt + 1.75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(tr) &&
                    hit.normal.y < 0.55f &&
                    hit.collider.GetComponentInParent<PlayerFootController>() == null &&
                    hit.collider.GetComponentInParent<TownPedestrian>() == null;

                if (blockedAhead)
                {
                    // If it hit the player's car -> realistic PIT bump!
                    SedanVehicleController pCar = hit.collider.GetComponentInParent<SedanVehicleController>();
                    if (pCar != null && pCar.IsPlayerDriving && c.RamCooldown <= 0f)
                    {
                        c.RamCooldown = 1.6f;
                        Rigidbody pRb = pCar.GetComponent<Rigidbody>();
                        if (pRb != null)
                        {
                            pRb.AddForce((tr.forward + tr.right * 0.35f) * 3200f, ForceMode.Impulse);
                        }
                        NeighborhoodConsequenceSystem.EnsureInstance().PlayMetalClang(0.55f);
                        GameFeelAudio.SpawnBurst(hit.point, new Color(1.0f, 0.78f, 0.24f), count: 8, spread: 0.4f);
                    }
                    c.Speed = 0f;
                    c.StuckTimer += dt * 2.2f;
                }
                else
                {
                    Vector3 nextPos = pos + move;
                    nextPos.x = Mathf.Clamp(nextPos.x, -1005f, 510f);
                    nextPos.z = Mathf.Clamp(nextPos.z, -750f, 750f);
                    if (TrySampleRoadGroundY(nextPos, out float groundY))
                    {
                        nextPos.y = Mathf.Lerp(nextPos.y, groundY + 0.04f, 1f - Mathf.Exp(-14f * dt));
                    }
                    // Final solid-wall overlap guard (0-GC NonAlloc, ignoring self, player & pedestrians)
                    bool overlapsSolid = false;
                    int ovCount = Physics.OverlapBoxNonAlloc(nextPos + Vector3.up * 1.15f, new Vector3(0.80f, 0.38f, 1.78f),
                        SharedOverlapCols, tr.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int oi = 0; oi < ovCount; oi++)
                    {
                        Collider oc = SharedOverlapCols[oi];
                        if (oc == null || oc.transform.IsChildOf(tr)) continue;
                        if (oc.GetComponentInParent<PlayerFootController>() != null) continue;
                        if (oc.GetComponentInParent<TownPedestrian>() != null) continue;
                        overlapsSolid = true;
                        break;
                    }
                    if (!overlapsSolid)
                    {
                        tr.position = nextPos;
                    }
                    else
                    {
                        c.Speed = 0f;
                        c.StuckTimer += dt * 2.2f;
                    }
                }

                // Spin cruiser wheels realistically
                if (c.Wheels != null)
                {
                    float spinDeg = (c.Speed * dt / 0.34f) * Mathf.Rad2Deg;
                    for (int w = 0; w < c.Wheels.Length; w++)
                    {
                        if (c.Wheels[w] != null) c.Wheels[w].Rotate(spinDeg, 0f, 0f, Space.Self);
                    }
                }

                // Stuck check -> short reverse & steer out; if trapped behind blocks > 5.5s, recycle cleanly so pursuit always reaches player!
                c.StuckTimer += dt;
                if (c.StuckTimer >= 2.0f)
                {
                    if ((tr.position - c.LastPos).sqrMagnitude < 1.5f && dist > desiredStopDist + 2f)
                    {
                        c.ReverseTimer = 1.15f;
                        c.TotalStuckSeconds += 2.0f;
                        if (c.TotalStuckSeconds >= 5.5f && dist > 18f)
                        {
                            Destroy(c.Root);
                            _cruisers.RemoveAt(i);
                            _spawnCheckTimer = 0.25f;
                            continue;
                        }
                    }
                    else
                    {
                        c.TotalStuckSeconds = 0f;
                    }
                    c.LastPos = tr.position;
                    c.StuckTimer = 0f;
                }
            }
        }

        private static readonly RaycastHit[] SharedGroundHits = new RaycastHit[12];
        private static readonly Collider[] SharedOverlapCols = new Collider[12];

        private static bool TrySampleRoadGroundY(Vector3 worldPos, out float groundY)
        {
            int hitCount = Physics.RaycastNonAlloc(new Vector3(worldPos.x, 12f, worldPos.z), Vector3.down, SharedGroundHits, 18f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestY = float.MinValue;
            bool found = false;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit h = SharedGroundHits[i];
                if (h.normal.y < 0.78f) continue;
                // Strictly accept street/sidewalk/plaza ground (0..0.60m), NEVER car roofs, awnings, or building tops!
                if (h.point.y < -0.35f || h.point.y > 0.60f) continue;
                if (h.point.y > bestY)
                {
                    bestY = h.point.y;
                    found = true;
                }
            }
            groundY = found ? bestY : 0f;
            return found;
        }

        private static bool IsSteeringHitBlocking(Transform selfRoot, RaycastHit hit)
        {
            if (hit.collider == null || hit.transform.IsChildOf(selfRoot)) return false;
            if (hit.normal.y > 0.55f) return false; // road/curb/ramp, not a wall
            if (hit.collider.GetComponentInParent<PlayerFootController>() != null) return false;
            if (hit.collider.GetComponentInParent<TownPedestrian>() != null) return false;
            return true;
        }

        private static Vector3 ComputeCruiserSteering(Transform tr, Vector3 desiredDir)
        {
            // Raised origin (y+1.15, radius 0.62 -> clears curbs & road seams >= 0.53m!)
            Vector3 origin = tr.position + Vector3.up * 1.15f;
            if (!Physics.SphereCast(origin, 0.62f, desiredDir, out RaycastHit hit, 8.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !IsSteeringHitBlocking(tr, hit))
            {
                return desiredDir;
            }

            float[] angles = { 30f, -30f, 60f, -60f, 95f, -95f, 135f, -135f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 cand = Quaternion.Euler(0f, angles[i], 0f) * desiredDir;
                if (!Physics.SphereCast(origin, 0.58f, cand, out RaycastHit h2, 7.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    !IsSteeringHitBlocking(tr, h2))
                {
                    return cand;
                }
            }
            return desiredDir;
        }

        private void TrySpawnPoliceCruiser(Vector3 playerPos)
        {
            // Align first candidates along the player's road corridor (ahead/behind/cross-streets) so 155 POLİS cars
            // ALWAYS spawn cleanly on the street instead of landing inside adjacent buildings!
            PlayerModeController mode = PlayerModeController.Instance;
            bool playerDriving = mode != null && mode.IsDriving;
            Vector3 baseFwd = Vector3.forward;
            if (mode != null)
            {
                Transform refT = playerDriving && mode.CurrentVehicle != null
                    ? mode.CurrentVehicle.transform
                    : (mode.FootController != null ? mode.FootController.transform : null);
                if (refT != null)
                {
                    Vector3 f = refT.forward;
                    f.y = 0f;
                    if (f.sqrMagnitude > 0.01f) baseFwd = f.normalized;
                }
            }
            float baseYaw = Mathf.Atan2(baseFwd.x, baseFwd.z) * Mathf.Rad2Deg;

            // Ordered angles relative to player's travel direction: ahead, behind, slight offsets, cross-streets, cardinal axes
            float[] relAngles = { 0f, 180f, 12f, -12f, 168f, -168f, 90f, -90f, 35f, -35f, 145f, -145f };
            float[] cardinalAngles = { 0f, 90f, 180f, 270f, 45f, 135f, 225f, 315f };

            for (int attempt = 0; attempt < 48; attempt++)
            {
                float yawDeg;
                float dist;
                if (attempt < relAngles.Length)
                {
                    yawDeg = baseYaw + relAngles[attempt];
                    dist = playerDriving ? UnityEngine.Random.Range(24f, 40f) : UnityEngine.Random.Range(16f, 28f);
                }
                else if (attempt < relAngles.Length + cardinalAngles.Length * 2)
                {
                    int ci = (attempt - relAngles.Length) % cardinalAngles.Length;
                    yawDeg = cardinalAngles[ci];
                    dist = attempt < relAngles.Length + cardinalAngles.Length
                        ? UnityEngine.Random.Range(16f, 30f)
                        : UnityEngine.Random.Range(30f, 46f);
                }
                else
                {
                    yawDeg = UnityEngine.Random.Range(0f, 360f);
                    dist = UnityEngine.Random.Range(14f, 44f);
                }

                float rad = yawDeg * Mathf.Deg2Rad;
                Vector3 cand = new Vector3(
                    Mathf.Clamp(playerPos.x + Mathf.Sin(rad) * dist, -1000f, 540f),
                    0.08f,
                    Mathf.Clamp(playerPos.z + Mathf.Cos(rad) * dist, -560f, 560f));

                // Avoid spawning inside Sultanbeyli Lake, Paşaköy Cove, or Bosphorus Strait water
                if (cand.x >= -228f && cand.x <= -168f && cand.z >= -24f && cand.z <= 24f) continue;
                if (cand.x >= -432f && cand.x <= -354f && cand.z >= -418f && cand.z <= -370f) continue;
                if (cand.x >= -748f && cand.x <= -572f && Mathf.Abs(cand.z) > 12f) continue;

                if (!TrySampleRoadGroundY(cand, out float gy)) continue;
                cand.y = gy + 0.04f;

                Vector3 facePlayer = playerPos - cand;
                facePlayer.y = 0f;
                Quaternion rot = facePlayer.sqrMagnitude > 0.1f ? Quaternion.LookRotation(facePlayer.normalized, Vector3.up) : Quaternion.identity;

                // Ground-safe clearance box (center y+1.25, halfY 0.50 -> bottom at y+0.75, ignores road/curbs!)
                Vector3 boxHalf = attempt < 24 ? new Vector3(0.95f, 0.50f, 2.05f) : new Vector3(0.78f, 0.45f, 1.65f);
                if (Physics.CheckBox(cand + Vector3.up * 1.25f, boxHalf, rot,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                // Prefer clear forward corridor on first 10 attempts
                if (attempt < 10 && Physics.SphereCast(cand + Vector3.up * 1.15f, 0.62f, facePlayer.normalized, out RaycastHit sHit, 6.0f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && sHit.normal.y < 0.55f)
                {
                    continue;
                }

                BuildPoliceCruiserObject(cand, rot, initialSpeed: playerDriving ? 14f : 8.5f);
                return;
            }

            // Ultimate indoor/tight-alley fallback: dispatch a foot officer right nearby so police ALWAYS confront the player!
            if (_officers.Count == 0)
            {
                TrySpawnFootOfficerNearby(playerPos);
            }
        }

        private void TrySpawnFootOfficerNearby(Vector3 playerPos)
        {
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float ang = (attempt * 22.5f + UnityEngine.Random.Range(-8f, 8f)) * Mathf.Deg2Rad;
                float dist = UnityEngine.Random.Range(12f, 18f);
                Vector3 cand = new Vector3(
                    Mathf.Clamp(playerPos.x + Mathf.Cos(ang) * dist, -1000f, 505f),
                    0.12f,
                    Mathf.Clamp(playerPos.z + Mathf.Sin(ang) * dist, -745f, 745f));
                if (!TrySampleRoadGroundY(cand, out float gy) || gy > 0.55f) continue;
                cand.y = gy + 0.02f;
                if (Physics.CheckCapsule(cand + Vector3.up * 0.45f, cand + Vector3.up * 1.65f, 0.38f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }
                SpawnFootOfficer(cand);
                return;
            }
        }

        private void BuildPoliceCruiserObject(Vector3 pos, Quaternion rot, float initialSpeed = 8.5f)
        {
            GameObject root = new GameObject($"PoliceCruiser_{_cruisers.Count + 1:00}");
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(pos, rot);

            // Solid Collider + Kinematic Rigidbody
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.78f, 0f);
            col.size = new Vector3(1.92f, 1.38f, 4.35f);
            Rigidbody rb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(root);

            // Turkish 155 POLİS Sedan — Real sculpted Blender Car FBX (OW_CustomerCar) with glossy clearcoat livery + fallback!
            GameObject fbxCar = OurWorldModelLibrary.InstantiateModel("OW_CustomerCar", root.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            Transform[] wheels = new Transform[4];
            if (fbxCar != null)
            {
                // Apply glossy Turkish Police White body + blue hood/side livery stripes over real Blender bodywork
                Renderer[] carRends = fbxCar.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < carRends.Length; r++)
                {
                    Material[] ms = carRends[r].sharedMaterials;
                    bool mod = false;
                    for (int m = 0; m < ms.Length; m++)
                    {
                        if (ms[m] == null) continue;
                        string mn = ms[m].name;
                        if (mn.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = _bodyWhiteMat;
                            mod = true;
                        }
                        else if (mn.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 mn.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ms[m] = _glassDarkMat;
                            mod = true;
                        }
                    }
                    if (mod) carRends[r].sharedMaterials = ms;
                }
                CreateCarPart("BlueStripeL", root.transform, new Vector3(-0.96f, 0.62f, 0f), new Vector3(0.03f, 0.22f, 3.65f), _stripeBlueMat);
                CreateCarPart("BlueStripeR", root.transform, new Vector3( 0.96f, 0.62f, 0f), new Vector3(0.03f, 0.22f, 3.65f), _stripeBlueMat);
                CreateCarPart("HoodStripe", root.transform, new Vector3(0f, 0.94f, 1.32f), new Vector3(1.32f, 0.03f, 1.05f), _stripeBlueMat);
            }
            else
            {
                // Clean geometric fallback if OW_CustomerCar resource is unavailable
                CreateCarPart("Chassis", root.transform, new Vector3(0f, 0.56f, 0f), new Vector3(1.88f, 0.62f, 4.28f), _bodyWhiteMat);
                CreateCarPart("BlueStripeL", root.transform, new Vector3(-0.955f, 0.58f, 0f), new Vector3(0.03f, 0.24f, 4.10f), _stripeBlueMat);
                CreateCarPart("BlueStripeR", root.transform, new Vector3( 0.955f, 0.58f, 0f), new Vector3(0.03f, 0.24f, 4.10f), _stripeBlueMat);
                CreateCarPart("HoodStripe", root.transform, new Vector3(0f, 0.88f, 1.35f), new Vector3(1.45f, 0.03f, 1.15f), _stripeBlueMat);
                CreateCarPart("Cabin", root.transform, new Vector3(0f, 1.16f, -0.22f), new Vector3(1.66f, 0.58f, 2.18f), _bodyWhiteMat);
                CreateCarPart("Windshield", root.transform, new Vector3(0f, 1.16f, 0.88f), new Vector3(1.52f, 0.46f, 0.08f), _glassDarkMat);
                CreateCarPart("RearGlass", root.transform, new Vector3(0f, 1.16f, -1.32f), new Vector3(1.52f, 0.46f, 0.08f), _glassDarkMat);

                Vector3[] wPos = { new(-0.88f, 0.34f, 1.32f), new(0.88f, 0.34f, 1.32f), new(-0.88f, 0.34f, -1.30f), new(0.88f, 0.34f, -1.30f) };
                for (int w = 0; w < 4; w++)
                {
                    GameObject wh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wh.name = $"Wheel_{w}";
                    wh.transform.SetParent(root.transform, false);
                    wh.transform.localPosition = wPos[w];
                    wh.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wh.transform.localScale = new Vector3(0.68f, 0.14f, 0.68f);
                    Destroy(wh.GetComponent<Collider>());
                    MeshRenderer mr = wh.GetComponent<MeshRenderer>();
                    if (mr != null) { mr.sharedMaterial = _wheelDarkMat; mr.shadowCastingMode = ShadowCastingMode.Off; }
                    wheels[w] = wh.transform;
                }
            }

            // Roof Flashing Red/Blue Lightbar + Crisp "POLİS 155" side lettering!
            CreateCarPart("LightbarBase", root.transform, new Vector3(0f, 1.54f, -0.15f), new Vector3(1.22f, 0.08f, 0.28f), _wheelDarkMat);
            Renderer redR = CreateCarPart("StrobeRed", root.transform, new Vector3(-0.34f, 1.62f, -0.15f), new Vector3(0.46f, 0.14f, 0.24f), _redLitMat);
            Renderer blueR = CreateCarPart("StrobeBlue", root.transform, new Vector3( 0.34f, 1.62f, -0.15f), new Vector3(0.46f, 0.14f, 0.24f), _blueLitMat);
            AddPoliceLabel(root.transform, "PolisLabel_L", new Vector3(-0.985f, 0.64f, 0.05f), Quaternion.Euler(0f, 90f, 0f));
            AddPoliceLabel(root.transform, "PolisLabel_R", new Vector3( 0.985f, 0.64f, 0.05f), Quaternion.Euler(0f, -90f, 0f));

            GameObject lightGo = new GameObject("StrobePointLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.08f, -0.15f);
            Light strobePt = lightGo.AddComponent<Light>();
            strobePt.type = LightType.Point;
            strobePt.range = 16f;
            strobePt.intensity = 22f;
            strobePt.shadows = LightShadows.None;

            // Dedicated child AudioSource for looping two-tone Police Siren
            GameObject sirenGo = new GameObject("PoliceSirenAudio");
            sirenGo.transform.SetParent(root.transform, false);
            AudioSource siren = sirenGo.AddComponent<AudioSource>();
            siren.clip = _sirenClip;
            siren.loop = true;
            siren.spatialBlend = 0.72f;
            siren.minDistance = 6f;
            siren.maxDistance = 85f;
            siren.volume = 0.18f;
            siren.Play();

            _cruisers.Add(new PoliceCruiser
            {
                Root = root,
                Rb = rb,
                Wheels = wheels,
                RedStrobe = redR,
                BlueStrobe = blueR,
                StrobeLight = strobePt,
                SirenSource = siren,
                Speed = initialSpeed,
                LastPos = pos
            });
        }

        private static void AddPoliceLabel(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = "POLİS 155";
            tm.fontSize = 36;
            tm.characterSize = 0.052f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;
            ApplyCullBackTextShader(tm);
        }

        private static Material _sharedPoliceTextMat;
        private static void ApplyCullBackTextShader(TextMesh tm)
        {
            if (tm == null) return;
            MeshRenderer mr = tm.GetComponent<MeshRenderer>();
            if (mr == null) return;
            Shader sh = Resources.Load<Shader>("StreetSignText");
            if (sh == null) return;
            if (_sharedPoliceTextMat == null)
            {
                _sharedPoliceTextMat = new Material(sh) { name = "MAT_PoliceText_CullBack" };
                Texture fontTex = tm.font != null && tm.font.material != null ? tm.font.material.mainTexture : mr.sharedMaterial?.mainTexture;
                if (fontTex != null) _sharedPoliceTextMat.mainTexture = fontTex;
                _sharedPoliceTextMat.SetColor("_Color", Color.white);
            }
            mr.sharedMaterial = _sharedPoliceTextMat;
        }

        private static Renderer CreateCarPart(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;
            p.transform.localScale = scale;
            Collider c = p.GetComponent<Collider>();
            if (c != null) Destroy(c);
            MeshRenderer mr = p.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = name == "Chassis" || name == "Cabin" ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return mr;
        }

        // =====================================================================
        // PURSUING FOOT POLICE OFFICERS + BUSTING MECHANIC
        // =====================================================================
        private void SpawnFootOfficer(Vector3 spawnPos)
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, transform);
            hum.gameObject.SetActive(true);
            hum.name = $"PoliceOfficer_{_officers.Count + 1:00}";
            hum.transform.position = spawnPos;
            hum.transform.localScale = Vector3.one * 1.03f;

            Collider[] oldCols = hum.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < oldCols.Length; c++) Destroy(oldCols[c]);

            CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.30f;
            cap.height = 1.76f;
            cap.center = new Vector3(0f, 0.88f, 0f);
            Rigidbody rb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);

            // Attach Mixamo 3D rig FIRST in crisp Turkish Emniyet Police Blue shirt + dark navy tactical trousers!
            MixamoNpcSkin skin = MixamoNpcSkin.TryAttach(hum, CharacterArchetype.Worker, new Color(0.10f, 0.36f, 0.76f), leatherCoat: false, tintStrength: 0.98f);
            if (skin != null)
            {
                // Paint trousers/pants dark police navy & shirt bright Emniyet police blue for unmistakable uniform silhouette!
                Renderer[] skinRends = skin.GetComponentsInChildren<Renderer>(true);
                MaterialPropertyBlock uMpb = new MaterialPropertyBlock();
                int baseColId = Shader.PropertyToID("_BaseColor");
                for (int r = 0; r < skinRends.Length; r++)
                {
                    Renderer sr = skinRends[r];
                    if (sr == null) continue;
                    string rn = sr.name;
                    if (rn.EndsWith("Hair") || rn.EndsWith("Beard") || rn.EndsWith("Body") || rn.EndsWith("Head") || rn.EndsWith("Skin")) continue;
                    bool isPants = rn.IndexOf("Pant", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   rn.IndexOf("Jean", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   rn.IndexOf("Bottom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   rn.IndexOf("Shoe", StringComparison.OrdinalIgnoreCase) >= 0;
                    Color uCol = isPants ? new Color(0.05f, 0.08f, 0.16f) : new Color(0.10f, 0.36f, 0.76f);
                    sr.GetPropertyBlock(uMpb);
                    uMpb.SetColor(baseColId, uCol);
                    sr.SetPropertyBlock(uMpb);
                }
            }

            // Attach unmistakable Istanbul Police 155 tactical gear directly onto the Mixamo bones,
            // compensating for Mixamo FBX centimeter bone scale (lossyScale ~0.01) so gear is ALWAYS real 1:1 world meters!
            Animator mixAnim = skin != null ? skin.GetComponentInChildren<Animator>(true) : null;
            Transform headBone = (mixAnim != null && mixAnim.isHuman) ? mixAnim.GetBoneTransform(HumanBodyBones.Head) : hum.HeadPivot;
            Transform chestBone = (mixAnim != null && mixAnim.isHuman)
                ? (mixAnim.GetBoneTransform(HumanBodyBones.UpperChest) ?? mixAnim.GetBoneTransform(HumanBodyBones.Chest))
                : hum.SpinePivot;
            Transform rHandBone = (mixAnim != null && mixAnim.isHuman) ? mixAnim.GetBoneTransform(HumanBodyBones.RightHand) : hum.RightElbowPivot;

            static float BoneMeterScale(Transform bone)
            {
                if (bone == null) return 1f;
                float s = Mathf.Abs(bone.lossyScale.y);
                return s > 0.0005f ? (1f / s) : 1f;
            }

            if (headBone != null)
            {
                float inv = BoneMeterScale(headBone);
                GameObject capRoot = new GameObject("PoliceGear_Cap");
                capRoot.transform.SetParent(headBone, false);
                capRoot.transform.localPosition = new Vector3(0f, 0.145f * inv, 0.015f * inv);
                capRoot.transform.localScale = Vector3.one * inv;
                // Peaked Navy Turkish Police Kep Cap + Shiny Black Visor + Bright Police Blue Band + Gold Emniyet Emblem
                CreateCarPart("PoliceGear_CapCrown", capRoot.transform, new Vector3(0f, 0.055f, -0.01f), new Vector3(0.24f, 0.095f, 0.25f), _officerUniformMat);
                CreateCarPart("PoliceGear_CapBand",  capRoot.transform, new Vector3(0f, 0.018f, -0.01f), new Vector3(0.248f, 0.028f, 0.258f), _blueLitMat);
                CreateCarPart("PoliceGear_CapVisor", capRoot.transform, new Vector3(0f, 0.002f,  0.140f), new Vector3(0.21f, 0.020f, 0.12f), _wheelDarkMat);
                CreateCarPart("PoliceGear_CapBadge", capRoot.transform, new Vector3(0f, 0.058f,  0.122f), new Vector3(0.056f, 0.056f, 0.018f), _goldBadgeMat);
            }

            if (chestBone != null)
            {
                float inv = BoneMeterScale(chestBone);
                GameObject vestRoot = new GameObject("PoliceGear_Vest");
                vestRoot.transform.SetParent(chestBone, false);
                vestRoot.transform.localPosition = new Vector3(0f, 0.02f * inv, 0f);
                vestRoot.transform.localScale = Vector3.one * inv;
                // Tactical Police Vest + Reflective High-Vis Stripes + Duty Belt + Gold Chest Star + Shoulder Beacon + Crisp "POLİS" Patch!
                CreateCarPart("PoliceGear_VestCore",  vestRoot.transform, Vector3.zero,                      new Vector3(0.39f, 0.38f, 0.27f), _officerUniformMat);
                CreateCarPart("PoliceGear_StripeF1",  vestRoot.transform, new Vector3(0f, -0.07f,  0.140f),  new Vector3(0.38f, 0.042f, 0.014f), _blueLitMat);
                CreateCarPart("PoliceGear_StripeF2",  vestRoot.transform, new Vector3(0f, -0.13f,  0.140f),  new Vector3(0.38f, 0.026f, 0.014f), _bodyWhiteMat);
                CreateCarPart("PoliceGear_StripeB1",  vestRoot.transform, new Vector3(0f, -0.07f, -0.140f),  new Vector3(0.38f, 0.042f, 0.014f), _blueLitMat);
                CreateCarPart("PoliceGear_StripeB2",  vestRoot.transform, new Vector3(0f, -0.13f, -0.140f),  new Vector3(0.38f, 0.026f, 0.014f), _bodyWhiteMat);
                CreateCarPart("PoliceGear_DutyBelt",  vestRoot.transform, new Vector3(0f, -0.23f,  0f),      new Vector3(0.38f, 0.065f, 0.26f), _wheelDarkMat);
                CreateCarPart("PoliceGear_BeltBuckle",vestRoot.transform, new Vector3(0f, -0.23f,  0.136f),  new Vector3(0.07f, 0.055f, 0.018f), _goldBadgeMat);
                CreateCarPart("PoliceGear_GoldStar",  vestRoot.transform, new Vector3(-0.10f, 0.08f, 0.142f),new Vector3(0.062f, 0.062f, 0.016f), _goldBadgeMat);
                CreateCarPart("PoliceGear_Beacon",    vestRoot.transform, new Vector3( 0.15f, 0.17f, 0.06f), new Vector3(0.052f, 0.052f, 0.052f), _redLitMat);
                AddPolicePatchText(vestRoot.transform, "PoliceGear_TxtBack",  "POLİS", new Vector3(0f,    0.07f, -0.146f), Quaternion.identity, 0.026f);
                AddPolicePatchText(vestRoot.transform, "PoliceGear_TxtFront", "POLİS", new Vector3(0.05f, 0.07f,  0.146f), Quaternion.Euler(0f, 180f, 0f), 0.018f);
            }

            if (rHandBone != null)
            {
                float inv = BoneMeterScale(rHandBone);
                GameObject batonRoot = new GameObject("PoliceGear_Baton");
                batonRoot.transform.SetParent(rHandBone, false);
                batonRoot.transform.localPosition = new Vector3(0f, 0.02f * inv, 0.18f * inv);
                batonRoot.transform.localScale = Vector3.one * inv;
                CreateCarPart("PoliceGear_BatonShaft", batonRoot.transform, Vector3.zero,              new Vector3(0.040f, 0.040f, 0.52f), _wheelDarkMat);
                CreateCarPart("PoliceGear_BatonRing",  batonRoot.transform, new Vector3(0f, 0f, -0.15f), new Vector3(0.048f, 0.048f, 0.045f), _blueLitMat);
            }

            bool en = LocalizationService.IsEnglish;
            NpcSpeechBubbleManager.Say(hum.transform, en ? "Police Officer" : "Polis Memuru",
                en ? "Freeze! Kuzeyyaka Island Police — hands up!" : "Dur! Polis! Teslim ol!", 3.0f, NpcBubbleMood.Alert, 2.08f);

            _officers.Add(new PoliceOfficer
            {
                Root = hum.gameObject,
                Rb = rb,
                Humanoid = hum,
                Health = 125f
            });
        }

        private static void AddPolicePatchText(Transform parent, string name, string text, Vector3 localPos, Quaternion localRot, float charSize)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            TextMesh tm = go.AddComponent<TextMesh>();
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null)
            {
                tm.font = f;
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = f.material;
            }
            tm.text = text;
            tm.fontSize = 48;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            ApplyCullBackTextShader(tm);
        }

        private void UpdateOfficers(float dt, Vector3 playerPos, bool playerDriving)
        {
            bool anyCloseBuster = false;

            for (int i = _officers.Count - 1; i >= 0; i--)
            {
                PoliceOfficer o = _officers[i];
                if (o == null || o.Root == null)
                {
                    _officers.RemoveAt(i);
                    continue;
                }
                if (!o.Root.activeSelf) o.Root.SetActive(true);

                Transform tr = o.Root.transform;
                Vector3 pos = tr.position;
                if (o.HitCooldown > 0f) o.HitCooldown -= dt;
                if (o.PunchCooldown > 0f) o.PunchCooldown -= dt;

                float dist = Vector3.Distance(pos, playerPos);
                if (dist > 58f)
                {
                    Destroy(o.Root);
                    _officers.RemoveAt(i);
                    continue;
                }

                if (o.KnockdownTimer > 0f)
                {
                    o.KnockdownTimer -= dt;
                    if (o.StumbleVel.sqrMagnitude > 0.02f)
                    {
                        Vector3 dRef = tr.forward;
                        NpcSmartNavigation.MoveActorSafely(tr, o.Rb, o.StumbleVel * dt, ref dRef, false, 0.30f);
                        o.StumbleVel = Vector3.MoveTowards(o.StumbleVel, Vector3.zero, 11f * dt);
                    }
                    o.Humanoid?.SetLocomotion(0f, true, 0f);
                    if (o.KnockdownTimer <= 0f) o.Health = 125f;
                    continue;
                }

                _radarBlips.Add(pos);

                if (o.StumbleVel.sqrMagnitude > 0.02f)
                {
                    Vector3 dRef = tr.forward;
                    NpcSmartNavigation.MoveActorSafely(tr, o.Rb, o.StumbleVel * dt, ref dRef, false, 0.30f);
                    o.StumbleVel = Vector3.MoveTowards(o.StumbleVel, Vector3.zero, 11f * dt);
                }

                Vector3 toP = _chasePos - pos;
                toP.y = 0f;
                float flatDist = toP.magnitude;
                Vector3 dir = flatDist > 0.05f ? toP / flatDist : tr.forward;
                Vector3 toRealPlayer = playerPos - pos;
                toRealPlayer.y = 0f;
                float realFlatDist = toRealPlayer.magnitude;
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-12f * dt));

                if (o.PendingPunchTimer > 0f)
                {
                    o.PendingPunchTimer -= dt;
                    o.Humanoid?.SetLocomotion(0f, true, 0f);
                    if (o.PendingPunchTimer <= 0f && realFlatDist <= 2.45f && !playerDriving)
                    {
                        bool en = LocalizationService.IsEnglish;
                        float batonDmg = 18f + _wantedLevel * 4f; // 1★=22, 2★=26, 3★=30 dmg
                        PlayerNeedsController.Instance?.TakeDamage(batonDmg, pos, en ? "Police Officer" : "Polis Memuru", heavyHit: true);
                        GameFeelAudio.SpawnBurst(playerPos + Vector3.up * 1.25f, new Color(0.24f, 0.62f, 1.0f), count: 8, spread: 0.42f);
                    }
                    continue;
                }

                if (flatDist > 1.65f)
                {
                    float chaseSpd = 5.55f + _wantedLevel * 0.35f;
                    Vector3 steer = NpcSmartNavigation.ComputeSmartSteering(tr, dir, 2.2f, 0.34f, avoidPlayer: false);
                    Vector3 pRef = steer;
                    NpcSmartNavigation.MoveActorSafely(tr, o.Rb, steer * (chaseSpd * dt), ref pRef, false, 0.34f);
                    // Keep officer firmly grounded on street/sidewalk (never floating or falling from sky!)
                    Vector3 curP = tr.position;
                    if (TrySampleRoadGroundY(curP, out float oGroundY))
                    {
                        curP.y = Mathf.Lerp(curP.y, oGroundY + 0.02f, 1f - Mathf.Exp(-18f * dt));
                        tr.position = curP;
                    }
                    o.Humanoid?.SetLocomotion(chaseSpd, true, 0f, steer);
                }
                else
                {
                    o.Humanoid?.SetLocomotion(0f, true, 0f);
                    if (!playerDriving && realFlatDist <= 2.40f)
                    {
                        // Officers actively strike with baton at ALL wanted levels (1★-3★) to knock out & arrest the suspect!
                        if (o.PunchCooldown <= 0f)
                        {
                            o.PunchCooldown = 0.88f;
                            o.PendingPunchTimer = 0.18f;
                            o.Humanoid?.PlayPunch();
                            if (UnityEngine.Random.value < 0.40f)
                            {
                                bool en = LocalizationService.IsEnglish;
                                NpcSpeechBubbleManager.Say(tr, en ? "Police Officer" : "Polis Memuru",
                                    en ? "Get down! You're under arrest!" : "Yere yat! Tutuklusun!", 2.2f, NpcBubbleMood.Alert, 2.08f);
                            }
                        }
                    }
                }
            }

            // If player is trapped inside a stopped vehicle surrounded closely by police, pull them out & arrest
            if (playerDriving)
            {
                SedanVehicleController car = PlayerModeController.Instance?.CurrentVehicle;
                bool stoppedCar = car != null && car.SpeedKmh < 4.5f;
                if (stoppedCar)
                {
                    for (int ci = 0; ci < _cruisers.Count; ci++)
                    {
                        if (_cruisers[ci]?.Root != null && Vector3.Distance(_cruisers[ci].Root.transform.position, playerPos) <= 7.0f)
                        {
                            anyCloseBuster = true;
                            break;
                        }
                    }
                }
            }

            if (anyCloseBuster && playerDriving)
            {
                _bustProgress = Mathf.Clamp01(_bustProgress + dt * 0.30f);
                if (_bustProgress >= 1f)
                {
                    StartCoroutine(BustedSequenceRoutine(fromKnockout: false));
                }
            }
            else
            {
                _bustProgress = Mathf.MoveTowards(_bustProgress, 0f, dt * 0.65f);
            }
        }

        private IEnumerator BustedSequenceRoutine(bool fromKnockout)
        {
            _isBustingRoutine = true;
            int stars = Mathf.Max(1, _wantedLevel);
            bool en = LocalizationService.IsEnglish;

            PlayerModeController mode = PlayerModeController.Instance;
            mode?.SetModalLock(this, true);
            GameFeelAudio.TriggerHitstop(0.35f, slowScale: 0.22f);
            NeighborhoodConsequenceSystem.EnsureInstance().PlayZabitaWhistle(0.85f);

            if (_bustedBanner != null)
            {
                _bustedBanner.SetActive(true);
                if (_bustedBannerTitle != null)
                {
                    _bustedBannerTitle.text = fromKnockout
                        ? (en ? "KNOCKED OUT · ARRESTED!" : "BAYILDIN · TUTUKLANDIN!")
                        : (en ? "ARRESTED!" : "YAKALANDIN!");
                }
                if (_bustedBannerSub != null)
                {
                    _bustedBannerSub.text = en
                        ? "Transferring to Kuzeyyaka Detention — Pay bail or complete community service to get out!"
                        : "Kuzeyyaka Nezarethanesi'ne sevk ediliyorsun — Kefalet öde veya toplum hizmeti yapmadan çıkış yok!";
                }
                if (_bustedBannerGroup != null) _bustedBannerGroup.alpha = 1f;
            }

            yield return new WaitForSecondsRealtime(2.3f);

            WasLastClearByBusted = true;
            SetWantedLevel(0, announce: false);
            NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
            TownPedestrian.CalmAllAngryCitizens();
            LivingNeighborhoodPopulator.CalmAllAngryNpcs();
            IslandCitizensPopulator.CalmAllHostileCitizens();
            OurWorld.Jobs.JobManager.Instance?.CancelActiveJob(silent: true);

            if (mode != null)
            {
                if (mode.CurrentMode != ControlMode.OnFoot) mode.SetOnFootMode(snapCamera: true);
                mode.SetModalLock(this, false);
            }

            // Lock player inside the physical Sultanbeyli Prison cell!
            PrisonSystem.EnsureInstance().ImprisonPlayer(stars, fromKnockout ? "knockout" : "busted");

            if (_bustedBanner != null) _bustedBanner.SetActive(false);
            _isBustingRoutine = false;

            // If an active story mission was running, fail it cleanly so mission state/beacons stay consistent!
            var mm = OurWorld.Missions.MissionManager.Instance;
            if (mm != null && mm.ActiveMission != null && !mm.IsInFreeRoam && !mm.IsFailed)
            {
                mm.FailActiveMissionFromExternal("ch78.fail.busted");
            }
        }

        private void DespawnAllUnits()
        {
            for (int i = 0; i < _cruisers.Count; i++)
            {
                if (_cruisers[i]?.Root != null) Destroy(_cruisers[i].Root);
            }
            _cruisers.Clear();

            for (int i = 0; i < _officers.Count; i++)
            {
                if (_officers[i]?.Root != null) Destroy(_officers[i].Root);
            }
            _officers.Clear();
            _radarBlips.Clear();
        }

        // =====================================================================
        // GTA 6 TOP-RIGHT WANTED STAR HUD & BUSTED OVERLAY
        // =====================================================================
        private void BuildWantedHud()
        {
            GameObject canvasGo = new GameObject("GTA6_WantedHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            Canvas c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 148;
            CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            RectTransform wantedSafe = OurWorldUiKit.EnsureSafeAreaContainer(canvasGo.transform);

            // Top-Right Wanted Stars Pill (occupies the dedicated Row-3 slot at y=-252 below CityHub/Photo; NextGoalCard yields cleanly!)
            _hudRoot = new GameObject("WantedStarsPanel", typeof(RectTransform), typeof(Image));
            _hudRoot.transform.SetParent(wantedSafe, false);
            RectTransform rt = (RectTransform)_hudRoot.transform;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-20f, -252f);
            rt.sizeDelta = new Vector2(336f, 146f);
            OurWorldUiKit.ApplyRounded(_hudRoot.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.05f, 0.08f, 0.14f, 0.92f));
            OurWorldUiKit.AddHairlineBorder(_hudRoot.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(0.28f, 0.64f, 1f, 0.45f));

            // Compact 3-Star Row (centered cleanly inside 336px WantedStarsPanel)
            for (int i = 0; i < 5; i++)
            {
                GameObject sGo = new GameObject($"Star_{i}", typeof(RectTransform), typeof(Text));
                sGo.transform.SetParent(_hudRoot.transform, false);
                RectTransform srt = (RectTransform)sGo.transform;
                srt.anchorMin = new Vector2(0f, 1f);
                srt.anchorMax = new Vector2(0f, 1f);
                srt.pivot = new Vector2(0f, 1f);
                srt.anchoredPosition = new Vector2(74f + i * 68f, -6f);
                srt.sizeDelta = new Vector2(52f, 46f);
                Text t = sGo.GetComponent<Text>();
                t.font = OurWorldUiKit.DefaultFont;
                t.text = "★";
                t.fontSize = 38;
                t.alignment = TextAnchor.MiddleCenter;
                t.color = new Color(1f, 1f, 1f, 0.22f);
                sGo.SetActive(i < MaxWantedStars);
                _starTexts[i] = t;
            }

            // Status Subtitle ("POLİS TAKİBİNDE" / "İZİ KAYBETTİRİLİYOR")
            GameObject stGo = new GameObject("WantedStatus", typeof(RectTransform), typeof(Text));
            stGo.transform.SetParent(_hudRoot.transform, false);
            RectTransform strt = (RectTransform)stGo.transform;
            strt.anchorMin = new Vector2(0f, 1f);
            strt.anchorMax = new Vector2(1f, 1f);
            strt.pivot = new Vector2(0.5f, 1f);
            strt.anchoredPosition = new Vector2(0f, -50f);
            strt.sizeDelta = new Vector2(-16f, 24f);
            _statusBadgeText = stGo.GetComponent<Text>();
            _statusBadgeText.font = OurWorldUiKit.DefaultFont;
            _statusBadgeText.fontSize = 15;
            _statusBadgeText.fontStyle = FontStyle.Bold;
            _statusBadgeText.alignment = TextAnchor.MiddleCenter;
            _statusBadgeText.color = Color.white;

            // Evasion Progress Bar
            _evadeBarBg = new GameObject("EvadeBarBg", typeof(RectTransform), typeof(Image));
            _evadeBarBg.transform.SetParent(_hudRoot.transform, false);
            RectTransform ebrt = (RectTransform)_evadeBarBg.transform;
            ebrt.anchorMin = new Vector2(0f, 1f);
            ebrt.anchorMax = new Vector2(1f, 1f);
            ebrt.pivot = new Vector2(0.5f, 1f);
            ebrt.anchoredPosition = new Vector2(0f, -76f);
            ebrt.sizeDelta = new Vector2(-24f, 8f);
            _evadeBarBg.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.16f);

            GameObject fillGo = new GameObject("EvadeBarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(_evadeBarBg.transform, false);
            RectTransform frt = (RectTransform)fillGo.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0f, 1f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            _evadeBarFill = fillGo.GetComponent<Image>();
            _evadeBarFill.color = new Color(0.24f, 0.88f, 0.96f, 1f);

            // Soft Wanted "Pay Fine" Button right inside the Wanted HUD — generous 48px mobile tap target!
            _payFineBtn = OurWorldUiKit.CreatePillButton("Btn_PayPatrolFine", _hudRoot.transform, "Cezayı Öde · 75 ₺", 17,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _payFineLabel, () => TryPayFineToClear());
            RectTransform pfrt = (RectTransform)_payFineBtn.transform;
            pfrt.anchorMin = new Vector2(0.5f, 0f);
            pfrt.anchorMax = new Vector2(0.5f, 0f);
            pfrt.pivot = new Vector2(0.5f, 0f);
            pfrt.anchoredPosition = new Vector2(0f, 10f);
            pfrt.sizeDelta = new Vector2(304f, 48f);
            OurWorldItemIcons.AttachLeftIconBadge(_payFineBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.PoliceBadge), 30f, 8f, new Color(0f, 0f, 0f, 0.25f));
            _payFineLabel.rectTransform.offsetMin = new Vector2(44f, 2f);

            // Center-Bottom Bust Warning Meter ("YAKALANIYORSUN!")
            _bustBarBg = new GameObject("BustWarningBar", typeof(RectTransform), typeof(Image));
            _bustBarBg.transform.SetParent(wantedSafe, false);
            RectTransform brt = (RectTransform)_bustBarBg.transform;
            brt.anchorMin = new Vector2(0.5f, 0.25f);
            brt.anchorMax = new Vector2(0.5f, 0.25f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(320f, 38f);
            _bustBarBg.GetComponent<Image>().color = new Color(0.10f, 0.04f, 0.06f, 0.88f);

            GameObject bFill = new GameObject("BustFill", typeof(RectTransform), typeof(Image));
            bFill.transform.SetParent(_bustBarBg.transform, false);
            RectTransform bfrt = (RectTransform)bFill.transform;
            bfrt.anchorMin = Vector2.zero;
            bfrt.anchorMax = new Vector2(0f, 1f);
            bfrt.offsetMin = Vector2.zero;
            bfrt.offsetMax = Vector2.zero;
            _bustBarFill = bFill.GetComponent<Image>();
            _bustBarFill.color = new Color(0.92f, 0.18f, 0.22f, 0.92f);

            GameObject bLbl = new GameObject("BustLbl", typeof(RectTransform), typeof(Text));
            bLbl.transform.SetParent(_bustBarBg.transform, false);
            RectTransform blrt = (RectTransform)bLbl.transform;
            blrt.anchorMin = Vector2.zero;
            blrt.anchorMax = Vector2.one;
            blrt.offsetMin = Vector2.zero;
            blrt.offsetMax = Vector2.zero;
            _bustLabel = bLbl.GetComponent<Text>();
            _bustLabel.font = OurWorldUiKit.DefaultFont;
            _bustLabel.fontSize = 18;
            _bustLabel.fontStyle = FontStyle.Bold;
            _bustLabel.alignment = TextAnchor.MiddleCenter;
            _bustLabel.color = Color.white;
            _bustBarBg.SetActive(false);

            // Iconic GTA "YAKALANDIN! / BUSTED!" Full-Width Banner
            _bustedBanner = new GameObject("BustedBanner", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _bustedBanner.transform.SetParent(canvasGo.transform, false);
            RectTransform banRt = (RectTransform)_bustedBanner.transform;
            banRt.anchorMin = new Vector2(0f, 0.36f);
            banRt.anchorMax = new Vector2(1f, 0.64f);
            banRt.offsetMin = Vector2.zero;
            banRt.offsetMax = Vector2.zero;
            _bustedBanner.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.11f, 0.88f);
            _bustedBannerGroup = _bustedBanner.GetComponent<CanvasGroup>();

            GameObject btGo = new GameObject("BustedTitle", typeof(RectTransform), typeof(Text));
            btGo.transform.SetParent(_bustedBanner.transform, false);
            RectTransform btrt = (RectTransform)btGo.transform;
            btrt.anchorMin = new Vector2(0f, 0.42f);
            btrt.anchorMax = new Vector2(1f, 0.92f);
            btrt.offsetMin = Vector2.zero;
            btrt.offsetMax = Vector2.zero;
            _bustedBannerTitle = btGo.GetComponent<Text>();
            _bustedBannerTitle.font = OurWorldUiKit.DefaultFont;
            _bustedBannerTitle.fontSize = 74;
            _bustedBannerTitle.fontStyle = FontStyle.Bold;
            _bustedBannerTitle.alignment = TextAnchor.MiddleCenter;
            _bustedBannerTitle.color = new Color(0.24f, 0.66f, 1.0f, 1f);

            GameObject bsGo = new GameObject("BustedSub", typeof(RectTransform), typeof(Text));
            bsGo.transform.SetParent(_bustedBanner.transform, false);
            RectTransform bsrt = (RectTransform)bsGo.transform;
            bsrt.anchorMin = new Vector2(0f, 0.10f);
            bsrt.anchorMax = new Vector2(1f, 0.44f);
            bsrt.offsetMin = Vector2.zero;
            bsrt.offsetMax = Vector2.zero;
            _bustedBannerSub = bsGo.GetComponent<Text>();
            _bustedBannerSub.font = OurWorldUiKit.DefaultFont;
            _bustedBannerSub.fontSize = 26;
            _bustedBannerSub.alignment = TextAnchor.MiddleCenter;
            _bustedBannerSub.color = new Color(0.95f, 0.96f, 0.98f, 0.92f);

            _bustedBanner.SetActive(false);
            RefreshHudVisibility();
        }

        private void RefreshHudVisibility()
        {
            if (_hudRoot != null) _hudRoot.SetActive(_wantedLevel > 0);
            if (_bustBarBg != null && _wantedLevel <= 0) _bustBarBg.SetActive(false);
        }

        private void UpdateHudAnimations(bool redPhase)
        {
            if (_hudRoot == null) return;
            bool photoHide = MobileDrivingAndPhotoHud.Instance != null && MobileDrivingAndPhotoHud.Instance.IsPhotoModeActive;
            bool show = _wantedLevel > 0 && !photoHide && !MainMenuController.IsMenuActive;
            if (_hudRoot.activeSelf != show) _hudRoot.SetActive(show);
            if (!show) return;

            Color activeCol;
            if (_inPoliceSight)
            {
                activeCol = redPhase ? new Color(1.0f, 0.22f, 0.24f, 1f) : new Color(0.26f, 0.64f, 1.0f, 1f);
            }
            else
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5.2f);
                activeCol = new Color(0.96f, 0.98f, 1f, pulse);
            }

            for (int i = 0; i < 5; i++)
            {
                if (_starTexts[i] == null) continue;
                _starTexts[i].color = i < _wantedLevel ? activeCol : new Color(1f, 1f, 1f, 0.16f);
            }

            bool en = LocalizationService.IsEnglish;
            if (_statusBadgeText != null)
            {
                _statusBadgeText.text = _inPoliceSight
                    ? (en ? "POLICE PURSUIT!" : "POLİS TAKİBİNDE!")
                    : (en ? "EVADING · STAY HIDDEN" : "İZİ KAYBETTİR · SAKLAN");
                _statusBadgeText.color = _inPoliceSight ? activeCol : new Color(0.32f, 0.92f, 0.96f, 1f);
            }
            if (_payFineLabel != null)
            {
                _payFineLabel.text = en ? $"Pay Fine · {CurrentFineAmount} ₺" : $"Cezayı Öde · {CurrentFineAmount} ₺";
            }

            if (_evadeBarBg != null && _evadeBarFill != null)
            {
                _evadeBarBg.SetActive(!_inPoliceSight);
                if (!_inPoliceSight)
                {
                    float frac = Mathf.Clamp01(_evadeTimer / Mathf.Max(1f, _evadeDuration));
                    _evadeBarFill.rectTransform.anchorMax = new Vector2(frac, 1f);
                }
            }

            if (_bustBarBg != null && _bustBarFill != null)
            {
                bool showBust = _bustProgress > 0.05f;
                if (_bustBarBg.activeSelf != showBust) _bustBarBg.SetActive(showBust);
                if (showBust)
                {
                    _bustBarFill.rectTransform.anchorMax = new Vector2(_bustProgress, 1f);
                    if (_bustLabel != null) _bustLabel.text = en ? "🚨 BEING BUSTED — DODGE!" : "🚨 YAKALANIYORSUN — KAÇ!";
                }
            }
        }

        // =====================================================================
        // MATERIALS & PROCEDURAL TWO-TONE EUROPEAN POLICE SIREN
        // =====================================================================
        private Material MakeMat(Shader sh, Color col, float smooth = 0.32f, Color? emission = null)
        {
            Material m = new Material(sh);
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, col);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, col);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smooth);
            if (emission.HasValue && m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, emission.Value);
            }
            _ownedMats.Add(m);
            return m;
        }

        private void BuildMaterialsAndAudio()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            if (lit != null)
            {
                _bodyWhiteMat = MakeMat(lit, new Color(0.95f, 0.96f, 0.98f), 0.72f);
                _stripeBlueMat = MakeMat(lit, new Color(0.08f, 0.28f, 0.74f), 0.65f);
                _glassDarkMat = MakeMat(lit, new Color(0.07f, 0.10f, 0.15f), 0.88f);
                _wheelDarkMat = MakeMat(lit, new Color(0.11f, 0.12f, 0.14f), 0.25f);
                _redLitMat = MakeMat(lit, new Color(1.0f, 0.12f, 0.14f), 0.85f, new Color(1.0f, 0.12f, 0.14f) * 3.5f);
                _redDimMat = MakeMat(lit, new Color(0.42f, 0.06f, 0.07f), 0.65f);
                _blueLitMat = MakeMat(lit, new Color(0.12f, 0.44f, 1.0f), 0.85f, new Color(0.12f, 0.44f, 1.0f) * 3.5f);
                _blueDimMat = MakeMat(lit, new Color(0.06f, 0.16f, 0.42f), 0.65f);
                _officerUniformMat = MakeMat(lit, new Color(0.07f, 0.15f, 0.30f), 0.24f);
                _goldBadgeMat = MakeMat(lit, new Color(0.96f, 0.78f, 0.22f), 0.75f);
            }
            _sirenClip = BuildTurkishPoliceSirenClip(22050);
        }

        private static AudioClip BuildTurkishPoliceSirenClip(int sr)
        {
            // Classic Istanbul Police Hi-Lo / Yelp two-tone alternating siren (clean 1.4s seamless loop)
            int count = Mathf.RoundToInt(sr * 1.40f);
            float[] data = new float[count];
            double phase = 0.0;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                bool hiTone = (t % 0.70f) < 0.35f;
                float freq = hiTone ? 880f : 660f;
                // Smooth frequency glide between tones
                float localU = (t % 0.35f) / 0.35f;
                if (localU < 0.08f)
                {
                    float fromF = hiTone ? 660f : 880f;
                    freq = Mathf.Lerp(fromF, freq, localU / 0.08f);
                }
                phase += (2.0 * Math.PI * freq) / sr;
                float s = (float)(Math.Sin(phase) * 0.65 + Math.Sin(phase * 2.0) * 0.18 + Math.Sin(phase * 3.0) * 0.08);
                data[i] = Mathf.Clamp(s * 0.60f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("TurkishPoliceSiren", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
