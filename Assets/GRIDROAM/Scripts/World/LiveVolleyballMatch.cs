using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Realistic 2v2 Volleyball arena:
    /// - Official rally scoring to 25 (win by 2), Best of 3 or 5 sets with deciding set to 15 (win by 2)
    /// - Clockwise rotation (1..6) and alternating serving order on every side-out
    /// - Float Serve (lateral knuckleball drift, lower risk) vs Jump Serve (high speed, ace potential, fault risk)
    /// - Strict Bump -> Set -> Spike sequence with max 3 touches (block touch exempt; 4th hit = fault)
    /// - Net tape faults, antenna faults, out-of-bounds faults, stuff blocks, soft-block deflections &amp; digs
    /// - Spike power &amp; placement vs block duel; libero-style back-row defence for AI at 8 Hz (zero per-frame allocs)
    /// - Career stats scale Jump, Power, Accuracy &amp; Stamina; full set/match stats &amp; single career payout/XP
    /// </summary>
    public sealed class LiveVolleyballMatch : MonoBehaviour, IPlayableSportArena
    {
        private const float HalfW = 4.2f;
        private const float HalfL = 7.6f;
        private const float PlayerHitWindow = 0.82f;
        private const float HudMinInterval = 0.25f; // Max 4 Hz HUD text refresh

        private ProceduralHumanoid[] _teal;
        private ProceduralHumanoid[] _burgundy;
        private Transform _ball;
        private Transform _ballShadow;
        private TrailRenderer _ballTrail;
        private Material _ballTrailMat;
        private TextMesh _scoreboard;
        private AudioSource _audio;
        private AudioClip _hitClip;

        // 8 Hz Tactical AI (zero per-frame allocations)
        private readonly VolleyballTacticalAI _ai = new VolleyballTacticalAI();

        // Match format, set scoring & rotation state
        private int _bestOfSets = 3;
        private int _currentSet = 1;
        private int _tealSetsWon;
        private int _burgundySetsWon;
        private int _tealScore;
        private int _burgundyScore;
        private int _servingTeam; // 0 = Teal, 1 = Burgundy
        private int _tealRotation = 1; // 1..6 clockwise
        private int _burgundyRotation = 1; // 1..6 clockwise
        private int _tealServerIdx = 1; // 1 = Player, 0 = Teammate
        private int _burgundyServerIdx = 1; // 1 = Back/Libero, 0 = Front
        private VolleyballMatchPhase _phase = VolleyballMatchPhase.Serving;

        // Ball flight & touch tracking
        private int _targetTeam = 1;
        private int _targetIdx = 1;
        private int _teamTouches; // 0..3 touches on current side (block touch does not increment)
        private int _rallyCount;
        private float _flightElapsed;
        private float _flightDuration = 1.15f;
        private Vector3 _flightStart;
        private Vector3 _flightEnd;
        private float _flightArc = 2.6f;
        private float _flightFloatAmp; // Lateral sinusoidal drift for Float Serves
        private float _flightFloatFreq;
        private float _flightFloatPhase;
        private float _flightSpeedKmh;
        private bool _flightIsServe;
        private bool _flightIsTip;
        private bool _flightByPlayer;
        private VolleyballPointReason _pendingFlightFault = VolleyballPointReason.UncoveredBall;
        private float _pendingFaultU = 2f;
        private float _pauseTimer;

        // Player match state
        private PlayerFootController _player;
        private ThirdPersonCameraRig _cameraRig;
        private Vector3 _beginPos;
        private Quaternion _beginRot;
        private Vector3 _playerLocalPos;
        private bool _awaitingPlayerServe;
        private bool _isChargingServe;
        private float _serveCharge;
        private VolleyballServeType _playerServeType = VolleyballServeType.Jump;
        private bool _playerHitQueued;
        private bool _playerEarlyBuffered;
        private bool _playerQueuedTip;
        private int _queuedTimingQuality; // 0 = Late/Weak, 1 = Good, 2 = Perfect Gold
        private bool _playerInHitWindow;
        private bool _playerAnimPending;
        private SportAnimKind _playerPendingAnim;
        private float _playerPendingAnimDur;
        private float _playerPendingAnimLead;
        private bool _npcSwingTriggered;
        private bool _playerServeTossing;
        private float _playerServeTossTimer;
        private float _playerServePendingCharge;
        private Vector3 _playerServeTossStart;
        private bool _matchOver;
        private bool _playerWonMatch;
        private bool _lastPointTeal;
        private bool _careerRecorded;

        // Defensive, offensive & career-scaled stats
        private VolleyballDifficultyProfile _difficulty;
        private VolleyballMatchStats _stats;
        private float _careerJumpMul = 1f;
        private float _careerPowerMul = 1f;
        private float _careerTechBonus;
        private float _careerSpeedMul = 1f;
        private float _careerStaminaRegenMul = 1f;
        private float _careerStaminaDrainMul = 1f;

        private float _stamina = 100f;
        private float _playerIdleTimer;
        private float _blockActiveTimer;
        private float _blockCooldown;
        private float _diveTimer;
        private Vector3 _diveDir;
        private Vector2 _aimTargetLocal = new Vector2(0f, 4.8f);
        private float _lastHitKmh;
        private float _calloutTimer;
        private string _calloutText;
        private Color _calloutColor = new Color(0.24f, 0.92f, 0.76f);

        private Transform _landingRing;
        private Renderer _landingRingRenderer;
        private Material _landingRingMat;
        private Transform _aimReticle;
        private Material _aimReticleMat;
        private Material _aimReticleCoreMat;
        private MaterialPropertyBlock _ringProps;
        private int _lastHudHash;
        private float _hudRefreshCooldown;
        private string _cachedHudText = string.Empty;
        private int _cachedHudRev = -1;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // --- Existing IPlayableSportArena public contract ---
        public bool IsPlayerActive => _player != null;
        public int HudRevision { get; private set; }
        public Vector3 ReturnPosition => _beginPos;
        public Quaternion ReturnRotation => _beginRot;
        public bool HasSecondaryAction => _player != null && !_matchOver && _pauseTimer <= 0f;
        public bool AcceptsPrimaryAction => _player != null && (_matchOver || _awaitingPlayerServe || _playerInHitWindow || (_targetTeam == 0 && _targetIdx == 1));

        // --- Public read-only inspection API for UI & bot verification ---
        public int BestOfSets => _bestOfSets;
        public int CurrentSetNumber => _currentSet;
        public int CurrentSetTargetPoints => VolleyballRules.GetSetTargetPoints(_currentSet, _bestOfSets);
        public int TealSetsWon => _tealSetsWon;
        public int BurgundySetsWon => _burgundySetsWon;
        public int TealScore => _tealScore;
        public int BurgundyScore => _burgundyScore;
        public int ServingTeam => _servingTeam;
        public int TealRotation => _tealRotation;
        public int BurgundyRotation => _burgundyRotation;
        public int TealServerIdx => _tealServerIdx;
        public int BurgundyServerIdx => _burgundyServerIdx;
        public int CurrentTouchCount => _teamTouches;
        public VolleyballServeType PlayerServeType => _playerServeType;
        public VolleyballMatchPhase Phase => _phase;
        public bool IsMatchOver => _matchOver;
        public bool PlayerWonMatch => _playerWonMatch;
        public float PlayerStamina => _stamina;
        public VolleyballDifficultyProfile CurrentDifficulty => _difficulty;
        public VolleyballMatchStats GetMatchStats() => _stats;

        /// <summary>Sets match format to Best of 3 or Best of 5 sets (effective immediately or on next match start).</summary>
        public void SetMatchFormat(int bestOfSets)
        {
            _bestOfSets = VolleyballRules.NormalizeBestOf(bestOfSets);
            _stats.BestOfSets = _bestOfSets;
            HudRevision++;
        }

        public bool IsPlayerAttackSet => _player != null && _targetTeam == 0 && _targetIdx == 1 && _teamTouches >= 2;
        private bool IsRivalAboutToSpike => _player != null && _targetTeam == 1 && _teamTouches >= 1 && _pauseTimer <= 0f && !_awaitingPlayerServe;
        private bool CanPlayerNetBlock => IsRivalAboutToSpike && _playerLocalPos.z >= -3.15f && _blockCooldown <= 0f;

        public void Configure(
            ProceduralHumanoid[] tealTeam,
            ProceduralHumanoid[] burgundyTeam,
            Transform ball,
            Transform shadow,
            TextMesh scoreboard,
            AudioSource audio,
            AudioClip hitClip)
        {
            _teal = tealTeam;
            _burgundy = burgundyTeam;
            ProceduralHumanoid.SetSportMatchRigs(_teal, sportLocomotion: true, fullRatePose: false);
            ProceduralHumanoid.SetSportMatchRigs(_burgundy, sportLocomotion: true, fullRatePose: false);
            _ball = ball;
            _ballShadow = shadow;
            _scoreboard = scoreboard;
            _audio = audio;
            _hitClip = hitClip;
            _difficulty = VolleyballDifficultyProfile.GetProfile(0);
            _ai.Reset();

            StartAiServe(0);
            UpdateScoreboard();
        }

        private void OnDestroy()
        {
            if (_landingRingMat != null) Destroy(_landingRingMat);
            if (_aimReticleMat != null) Destroy(_aimReticleMat);
            if (_aimReticleCoreMat != null) Destroy(_aimReticleCoreMat);
            if (_ballTrailMat != null) Destroy(_ballTrailMat);
        }

        private void RefreshCareerMultipliers()
        {
            _careerJumpMul = SportsCareerSimulation.GetVolleyballJumpMultiplier();
            _careerPowerMul = SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Volleyball);
            _careerTechBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Volleyball);
            _careerSpeedMul = SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Volleyball);
            _careerStaminaRegenMul = SportsCareerSimulation.GetStaminaRegenMultiplier();
            _careerStaminaDrainMul = SportsCareerSimulation.GetStaminaDrainMultiplier();
        }

        private void ResetMatchState(bool keepFormat)
        {
            int tier = SportsCareerSimulation.GetVolleyballDifficultyTier();
            _difficulty = VolleyballDifficultyProfile.GetProfile(tier);
            if (!keepFormat)
            {
                // Champions League & Semifinal Elite default to Best of 5; earlier tiers default to Best of 3
                _bestOfSets = tier >= 4 ? 5 : 3;
            }
            _currentSet = 1;
            _tealSetsWon = 0;
            _burgundySetsWon = 0;
            _tealScore = 0;
            _burgundyScore = 0;
            _servingTeam = 0;
            _tealRotation = 1;
            _burgundyRotation = 1;
            _tealServerIdx = 1; // Player serves first point of Set 1
            _burgundyServerIdx = 1;
            _matchOver = false;
            _playerWonMatch = false;
            _careerRecorded = false;
            _stamina = 100f;
            _blockActiveTimer = 0f;
            _blockCooldown = 0f;
            _diveTimer = 0f;
            _calloutTimer = 0f;
            _calloutText = null;
            _lastHitKmh = 0f;
            _pendingFlightFault = VolleyballPointReason.UncoveredBall;
            _pendingFaultU = 2f;
            _ai.Reset();

            _stats = new VolleyballMatchStats
            {
                BestOfSets = _bestOfSets,
                DifficultyTier = tier
            };
        }

        private void EnsureVisualHelpers()
        {
            if (_ball != null && _ballTrail == null)
            {
                _ballTrail = _ball.gameObject.GetComponent<TrailRenderer>();
                if (_ballTrail == null) _ballTrail = _ball.gameObject.AddComponent<TrailRenderer>();
                _ballTrail.time = 0.28f;
                _ballTrail.minVertexDistance = 0.08f;
                _ballTrail.startWidth = 0.24f;
                _ballTrail.endWidth = 0.02f;
                _ballTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ballTrail.receiveShadows = false;
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Lit");
                if (sh != null)
                {
                    _ballTrailMat = new Material(sh);
                    _ballTrail.sharedMaterial = _ballTrailMat;
                }
                SetTrailColor(new Color(1.0f, 0.86f, 0.24f, 0.86f));
                _ballTrail.emitting = false;
            }

            if (_landingRing == null)
            {
                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "Volleyball_LandingRing";
                Destroy(ring.GetComponent<Collider>());
                ring.transform.SetParent(transform, false);
                ring.transform.localScale = new Vector3(1.1f, 0.012f, 1.1f);
                _landingRing = ring.transform;
                _landingRingRenderer = ring.GetComponent<MeshRenderer>();
                if (_landingRingRenderer != null)
                {
                    _landingRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                    if (sh != null)
                    {
                        _landingRingMat = new Material(sh) { color = new Color(0.24f, 0.92f, 0.72f, 1f) };
                        _landingRingMat.EnableKeyword("_EMISSION");
                        _landingRingMat.SetColor("_EmissionColor", new Color(0.14f, 0.55f, 0.42f));
                        _landingRingRenderer.sharedMaterial = _landingRingMat;
                    }
                }
                _ringProps = new MaterialPropertyBlock();
                ring.SetActive(false);
            }

            if (_aimReticle == null)
            {
                GameObject aimRoot = new GameObject("Volleyball_RivalAimReticle");
                aimRoot.transform.SetParent(transform, false);

                GameObject outer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                outer.name = "OuterTarget";
                Destroy(outer.GetComponent<Collider>());
                outer.transform.SetParent(aimRoot.transform, false);
                outer.transform.localScale = new Vector3(1.55f, 0.024f, 1.55f);

                GameObject inner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                inner.name = "InnerBullseye";
                Destroy(inner.GetComponent<Collider>());
                inner.transform.SetParent(aimRoot.transform, false);
                inner.transform.localPosition = new Vector3(0f, 0.020f, 0f);
                inner.transform.localScale = new Vector3(0.68f, 0.024f, 0.68f);

                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (unlit != null)
                {
                    _aimReticleMat = new Material(unlit);
                    _aimReticleMat.color = new Color(0.96f, 0.20f, 0.12f, 1f);
                    if (_aimReticleMat.HasProperty("_BaseColor")) _aimReticleMat.SetColor("_BaseColor", new Color(0.96f, 0.20f, 0.12f, 1f));
                    MeshRenderer mrOut = outer.GetComponent<MeshRenderer>();
                    if (mrOut != null) { mrOut.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mrOut.sharedMaterial = _aimReticleMat; }

                    _aimReticleCoreMat = new Material(unlit);
                    _aimReticleCoreMat.color = new Color(1.0f, 0.88f, 0.20f, 1f);
                    if (_aimReticleCoreMat.HasProperty("_BaseColor")) _aimReticleCoreMat.SetColor("_BaseColor", new Color(1.0f, 0.88f, 0.20f, 1f));
                    MeshRenderer mrIn = inner.GetComponent<MeshRenderer>();
                    if (mrIn != null) { mrIn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mrIn.sharedMaterial = _aimReticleCoreMat; }
                }

                _aimReticle = aimRoot.transform;
                aimRoot.SetActive(false);
            }
        }

        private void SetTrailColor(Color c)
        {
            if (_ballTrail == null) return;
            _ballTrail.startColor = c;
            _ballTrail.endColor = new Color(c.r, c.g, c.b, 0f);
        }

        private string GetLeagueLabel()
        {
            return SportLoc.IsEn ? _difficulty.TierLabelEn : _difficulty.TierLabelTr;
        }

        public void BeginPlayerMatch(PlayerFootController player)
        {
            if (player == null) return;
            _player = player;
            _beginPos = player.transform.position;
            _beginRot = player.transform.rotation;

            RefreshCareerMultipliers();
            ResetMatchState(keepFormat: false);
            EnsureVisualHelpers();

            if (_teal != null && _teal.Length > 1 && _teal[1] != null)
            {
                _teal[1].gameObject.SetActive(false);
            }

            player.SetSeatedState(true);
            if (player.Humanoid != null) player.Humanoid.SportLocomotion = true;
            ProceduralHumanoid.SetSportMatchRigs(_teal, sportLocomotion: true, fullRatePose: true);
            ProceduralHumanoid.SetSportMatchRigs(_burgundy, sportLocomotion: true, fullRatePose: true);
            _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(true, distance: 8.6f, pitch: 26f, fov: 61f, lockYaw: transform.eulerAngles.y);
            }

            SetupPlayerServe();
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
            string club = SportLoc.IsEn ? _difficulty.ClubNameEn : _difficulty.ClubNameTr;
            SetCallout(SportLoc.L($"Set 1 ({CurrentSetTargetPoints} Sayı) · {club} · Servis Sende!", $"Set 1 (to {CurrentSetTargetPoints}) · vs {club} · Your Serve!"), new Color(0.24f, 0.94f, 0.80f), 1.8f);
            UpdateScoreboard();
            MarkHudDirty();
        }

        public void EndPlayerMatch()
        {
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(false);
                _cameraRig = null;
            }
            if (_landingRing != null) _landingRing.gameObject.SetActive(false);
            if (_aimReticle != null) _aimReticle.gameObject.SetActive(false);
            if (_ballTrail != null) _ballTrail.emitting = false;

            if (_player != null)
            {
                _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
                _player.Humanoid?.SetLookAtPoint(false, Vector3.zero);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
                if (_player.Humanoid != null) _player.Humanoid.SportLocomotion = false;
                _player.SetSeatedState(false);
            }
            _player = null;
            ProceduralHumanoid.SetSportMatchRigs(_teal, sportLocomotion: true, fullRatePose: false);
            ProceduralHumanoid.SetSportMatchRigs(_burgundy, sportLocomotion: true, fullRatePose: false);
            _matchOver = false;
            _awaitingPlayerServe = false;
            _isChargingServe = false;
            _playerAnimPending = false;
            _playerServeTossing = false;
            _npcSwingTriggered = false;
            _playerHitQueued = false;
            _playerEarlyBuffered = false;
            _playerInHitWindow = false;
            _blockActiveTimer = 0f;
            _blockCooldown = 0f;
            _diveTimer = 0f;
            _calloutText = string.Empty;
            _calloutTimer = 0f;

            if (_teal != null && _teal.Length > 1 && _teal[1] != null)
            {
                _teal[1].gameObject.SetActive(true);
            }

            _tealScore = 0;
            _burgundyScore = 0;
            _tealSetsWon = 0;
            _burgundySetsWon = 0;
            _currentSet = 1;
            StartAiServe(0);
            UpdateScoreboard();
        }

        public string ControlsHintKey() => "sports.volleyball.controls";

        public string PrimaryButtonLabel()
        {
            if (_matchOver) return LocalizationService.Tr("sports.btn.rematch", "Tekrar");
            if (_isChargingServe) return SportLoc.L("BIRAK!", "RELEASE!");
            if (_awaitingPlayerServe)
            {
                return _playerServeType == VolleyballServeType.Jump
                    ? SportLoc.L("Smaç Servis", "Jump Serve")
                    : SportLoc.L("Float Servis", "Float Serve");
            }
            if (_targetTeam == 0 && _targetIdx == 1)
            {
                if (_teamTouches >= 2) return LocalizationService.Tr("sports.btn.spike", "Smaç!");
                if (_teamTouches == 1) return SportLoc.L("Pas / Smaç", "Set / Spike");
                return LocalizationService.Tr("sports.btn.bump", "Manşet");
            }
            return SportLoc.L("Hazır", "Ready");
        }

        public string SecondaryButtonLabel()
        {
            if (_awaitingPlayerServe)
            {
                return _playerServeType == VolleyballServeType.Jump
                    ? SportLoc.L("Float", "Float")
                    : SportLoc.L("Smaç", "Jump");
            }
            if (IsPlayerAttackSet) return SportLoc.L("Plase!", "Drop Tip!");
            if (CanPlayerNetBlock) return SportLoc.L("Blok!", "Block!");
            if (_targetTeam == 0 && _targetIdx == 1 && _teamTouches == 0) return SportLoc.L("Uç!", "Dive!");
            return SportLoc.L("Blok!", "Block!");
        }

        public string HudText()
        {
            if (_cachedHudRev == HudRevision && !string.IsNullOrEmpty(_cachedHudText))
            {
                return _cachedHudText;
            }
            _cachedHudRev = HudRevision;

            string title = LocalizationService.Tr("sports.volleyball.title", "Voleybol");
            string you = LocalizationService.Tr("sports.volleyball.team_you", "Sen");
            string rival = LocalizationService.Tr("sports.volleyball.team_rival", "Bordo");
            int targetPts = CurrentSetTargetPoints;
            string touchInfo = _phase == VolleyballMatchPhase.InRally
                ? SportLoc.L($" · Dokunuş {_teamTouches}/3", $" · Touch {_teamTouches}/3")
                : string.Empty;
            string serveMark = _servingTeam == 0 ? "● " : ""; // the dot marks who serves
            string rivalServeMark = _servingTeam == 1 ? " ●" : "";

            string status;
            if (_matchOver)
            {
                status = _playerWonMatch
                    ? SportLoc.L($"ZAFER! ({_tealSetsWon}-{_burgundySetsWon} Set · {_stats.PlayerKills} Smaç · {_stats.PlayerAces} Ace · {_stats.PlayerBlocks} Blok) — Tekrar için Vur",
                                 $"VICTORY! ({_tealSetsWon}-{_burgundySetsWon} Sets · {_stats.PlayerKills} Kills · {_stats.PlayerAces} Aces · {_stats.PlayerBlocks} Blocks) — Tap for Rematch")
                    : SportLoc.L($"Maç Bitti ({_tealSetsWon}-{_burgundySetsWon} Set · {_stats.PlayerKills} Smaç · {_stats.PlayerBlocks} Blok) — Rövanş için Vur!",
                                 $"Match Over ({_tealSetsWon}-{_burgundySetsWon} Sets · {_stats.PlayerKills} Kills · {_stats.PlayerBlocks} Blocks) — Tap for Rematch!");
            }
            else if (_phase == VolleyballMatchPhase.SetBreak)
            {
                status = SportLoc.L($"SET {_currentSet} BAŞLIYOR ({targetPts} Sayı · 2 Fark) · Hazırlan!",
                                    $"SET {_currentSet} STARTING (to {targetPts} · Win by 2) · Get Ready!");
            }
            else if (_pauseTimer > 0f)
            {
                status = _lastPointTeal ? SportLoc.L("SAYI SENİN!", "YOUR POINT!") : SportLoc.L("Bordo Sayı Aldı · Hazırlan!", "Burgundy Scored · Get Ready!");
            }
            else if (_isChargingServe)
            {
                status = _playerServeType == VolleyballServeType.Jump
                    ? SportLoc.L("Sıçramalı Servis · Altın bölgede bırak → ACE! (>%92 file/aut riski)", "Jump Serve · Release in gold zone → ACE! (>92% fault risk)")
                    : SportLoc.L("Float Servis (Süzülen) · Geniş güvenli bölge · Yanal sapma!", "Float Serve · Wide safe zone · Mid-air lateral drift!");
            }
            else if (_awaitingPlayerServe)
            {
                string typeStr = _playerServeType == VolleyballServeType.Jump
                    ? SportLoc.L("Sıçramalı", "Jump")
                    : SportLoc.L("Float", "Float");
                status = SportLoc.L($"Servis: {typeStr} · basılı tut, altın bölgede bırak",
                                    $"Serve: {typeStr} · hold, release in the gold zone");
            }
            else if (IsPlayerAttackSet)
            {
                status = SportLoc.L("3. Dokunuş: Smaç! (Vur) veya Plase! (İkinci Tuş) · Joystick ile hedefle", "3rd Touch: Spike! (Primary) or Drop Tip! (Secondary) · Aim with joystick");
            }
            else if (CanPlayerNetBlock)
            {
                status = SportLoc.L("Rakip Hücumda! Filede Blok! (İkinci Tuş) zıpla!", "Rival Attacking! Jump for Net Block! (Secondary)");
            }
            else if (_targetTeam == 0 && _targetIdx == 1)
            {
                status = _playerInHitWindow
                    ? SportLoc.L("ŞİMDİ MANŞET! (Uzak topta Uç! ile dalış yap)", "DIG/BUMP NOW! (Tap Dive! for far balls)")
                    : SportLoc.L("Halkaya yaklaş · Altın zamanlamada Manşet vur!", "Move into ring · Time your Bump in the gold zone!");
            }
            else if (_targetTeam == 0)
            {
                status = SportLoc.L("Pasörün topu kaldırıyor · Fileye yaklaşıp smaca hazırlan!", "Setter lifting ball · Approach net for 3rd-touch Spike!");
            }
            else
            {
                status = SportLoc.L("Fileye koşup Blok kur veya arka sahayı koru!", "Rush net to Block or defend the back court!");
            }

            _cachedHudText = $"{title} · Set {_currentSet} ({_tealSetsWon}-{_burgundySetsWon})  |  {serveMark}{you} {_tealScore} - {_burgundyScore} {rival}{rivalServeMark}{touchInfo}\n{status}";
            return _cachedHudText;
        }

        public SportHudMeterState GetHudMeterState()
        {
            var state = new SportHudMeterState
            {
                ShowStaminaBar = _player != null && !_matchOver,
                StaminaFill01 = Mathf.Clamp01(_stamina / 100f),
                CalloutBadge = _calloutTimer > 0f ? _calloutText : null,
                CalloutColor = _calloutColor
            };

            if (_isChargingServe)
            {
                bool isFloat = _playerServeType == VolleyballServeType.Float;
                float sweetMin = isFloat ? 0.36f : Mathf.Max(0.42f, 0.50f - _careerTechBonus * 0.28f);
                float sweetMax = isFloat ? 0.88f : Mathf.Min(0.92f, 0.86f + _careerTechBonus * 0.22f);
                float faultStart = isFloat ? 0.96f : Mathf.Min(0.97f, 0.91f + _careerTechBonus * 0.20f);
                bool sweet = _serveCharge >= sweetMin && _serveCharge <= sweetMax;
                bool over = _serveCharge > faultStart;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = _serveCharge;
                state.PrimaryColor = over
                    ? new Color(0.96f, 0.30f, 0.24f)
                    : (sweet ? new Color(1.0f, 0.84f, 0.20f) : new Color(0.24f, 0.92f, 0.78f));
                state.PrimaryLabel = over
                    ? SportLoc.L("FİLE / AUT RİSKİ!", "FAULT RISK!")
                    : (sweet
                        ? (isFloat ? SportLoc.L("MÜKEMMEL FLOAT!", "PERFECT FLOAT!") : SportLoc.L("ALTIN ACE SERVİS!", "GOLDEN ACE SERVE!"))
                        : SportLoc.L("SERVİS GÜCÜ", "SERVE POWER"));
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = sweetMin;
                state.SweetSpotMax01 = sweetMax;
            }
            else if (_player != null && !_matchOver && _pauseTimer <= 0f && !_awaitingPlayerServe && _targetTeam == 0 && _targetIdx == 1)
            {
                float progress = Mathf.Clamp01(_flightElapsed / Mathf.Max(0.25f, _flightDuration));
                float goldMin = Mathf.Max(0.56f, 0.66f - _careerTechBonus * 0.35f);
                bool inGold = progress >= goldMin && progress <= 0.96f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = progress;
                state.PrimaryColor = _playerHitQueued
                    ? new Color(1.0f, 0.86f, 0.24f)
                    : (inGold ? new Color(1.0f, 0.84f, 0.20f) : new Color(0.24f, 0.92f, 0.70f));
                state.PrimaryLabel = _teamTouches >= 2 ? SportLoc.L("SMAÇ / PLASE ZAMANI", "SPIKE / TIP TIMING") : SportLoc.L("MANŞET ZAMANI", "BUMP TIMING");
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = goldMin;
                state.SweetSpotMax01 = 0.96f;
            }
            else if (CanPlayerNetBlock)
            {
                float progress = Mathf.Clamp01(_flightElapsed / Mathf.Max(0.25f, _flightDuration));
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = progress;
                state.PrimaryColor = new Color(0.32f, 0.82f, 1.0f);
                state.PrimaryLabel = SportLoc.L("FİLE BLOK ZAMANI!", "NET BLOCK TIMING!");
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = 0.65f;
                state.SweetSpotMax01 = 0.96f;
            }

            return state;
        }

        public void TriggerPrimaryAction()
        {
            if (_player == null) return;

            if (_matchOver)
            {
                if (_pauseTimer <= 0f)
                {
                    RefreshCareerMultipliers();
                    ResetMatchState(keepFormat: true);
                    SetupPlayerServe();
                    UpdateScoreboard();
                    GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                    MarkHudDirty();
                }
                return;
            }

            if (_pauseTimer > 0f) return;
            _playerIdleTimer = 0f;

            if (_awaitingPlayerServe)
            {
                _isChargingServe = true;
                _serveCharge = 0.08f;
                MarkHudDirty();
                return;
            }

            HandlePlayerContactTap(wantTip: false);
        }

        public void TriggerPrimaryRelease(float holdSeconds)
        {
            if (!_isChargingServe) return;
            float charge = Mathf.Clamp01(Mathf.Max(_serveCharge, holdSeconds / 0.82f));
            _isChargingServe = false;
            _serveCharge = 0f;
            if (_awaitingPlayerServe && !_matchOver && _pauseTimer <= 0f)
            {
                LaunchPlayerServe(charge);
            }
            MarkHudDirty();
        }

        public void TriggerSecondaryAction()
        {
            if (_player == null || _matchOver || _pauseTimer > 0f) return;
            _playerIdleTimer = 0f;

            // 0. While awaiting serve: toggle between Jump Serve and Float Serve!
            if (_awaitingPlayerServe && !_isChargingServe)
            {
                _playerServeType = _playerServeType == VolleyballServeType.Jump
                    ? VolleyballServeType.Float
                    : VolleyballServeType.Jump;
                GameFeelAudio.PlayUiClick();
                SetCallout(
                    _playerServeType == VolleyballServeType.Jump
                        ? SportLoc.L("SIÇRAMALI SERVİS SEÇİLDİ (Yüksek Hız / Risk)", "JUMP SERVE SELECTED (High Power / Risk)")
                        : SportLoc.L("FLOAT SERVİS SEÇİLDİ (Süzülen / Güvenli)", "FLOAT SERVE SELECTED (Knuckleball / Safe)"),
                    new Color(0.32f, 0.88f, 1.0f), 1.0f);
                MarkHudDirty();
                return;
            }

            if (_awaitingPlayerServe) return;

            // 1. Offense at net: Fingertip Plase (Drop Tip) over rival blocker!
            if (IsPlayerAttackSet)
            {
                HandlePlayerContactTap(wantTip: true);
                return;
            }

            // 2. Defense at net: Double-hand Roof Block!
            if (IsRivalAboutToSpike && _blockCooldown <= 0f)
            {
                TryPlayerJumpBlock();
                return;
            }

            // 3. Back-court defense: Athletic Sand Pancake Dive Save!
            if (_targetTeam == 0 && _targetIdx == 1 && _teamTouches == 0)
            {
                TryPlayerDiveSave();
                return;
            }

            if (_blockCooldown <= 0f)
            {
                TryPlayerJumpBlock();
            }
        }

        public void TriggerSecondaryRelease(float holdSeconds) { }

        private void MarkHudDirty()
        {
            HudRevision++;
            _hudRefreshCooldown = HudMinInterval;
        }

        private void TryPlayerJumpBlock()
        {
            float cost = 16f * _careerStaminaDrainMul;
            if (_stamina < cost) return;
            _stamina = Mathf.Max(0f, _stamina - cost);
            _blockActiveTimer = 0.56f;
            _blockCooldown = 0.88f;

            if (_playerLocalPos.z > -3.4f)
            {
                _playerLocalPos.z = Mathf.Min(-0.80f, _playerLocalPos.z + 0.55f);
                _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
            }
            _player.Humanoid?.PlaySportAnim(SportAnimKind.VolleyballBlock, 0.58f);
            GameFeelAudio.PlayUiClick();
            MarkHudDirty();
        }

        private void TryPlayerDiveSave()
        {
            if (_playerHitQueued) return;
            Vector3 drop = new Vector3(_flightEnd.x, 0f, _flightEnd.z);
            Vector3 toDrop = drop - _playerLocalPos;
            toDrop.y = 0f;
            float dist = toDrop.magnitude;

            if (dist <= 1.55f)
            {
                HandlePlayerContactTap(wantTip: false);
                return;
            }

            float cost = 22f * _careerStaminaDrainMul;
            if (_stamina < cost || dist > 4.6f) return;
            _stamina = Mathf.Max(0f, _stamina - cost);
            _diveTimer = 0.44f;
            _diveDir = toDrop.normalized;
            _playerHitQueued = true;
            _playerEarlyBuffered = false;
            _playerQueuedTip = false;
            _queuedTimingQuality = 1;
            _player.Humanoid?.PlaySportAnim(SportAnimKind.VolleyballDiveSave, 0.52f);
            GameFeelAudio.PlaySlideWhoosh();
            GameFeelAudio.SpawnBurst(transform.TransformPoint(_playerLocalPos + Vector3.up * 0.10f), new Color(0.92f, 0.82f, 0.58f), count: 12, spread: 0.55f);
            SetCallout(SportLoc.L("UÇARAK KURTARIŞ!", "DIVING PANCAKE SAVE!"), new Color(0.28f, 0.94f, 0.82f), 1.15f);
        }

        private void HandlePlayerContactTap(bool wantTip)
        {
            if (_targetTeam != 0 || _targetIdx != 1 || _playerHitQueued) return;

            float remaining = Mathf.Max(0f, _flightDuration - _flightElapsed);
            float goldWindow = 0.28f + _careerTechBonus * 0.22f;
            // Inside the real contact window (<= 0.56s): lock in immediately (Gold / Good / Late).
            // Tapping earlier (> 0.56s) buffers cleanly instead of prematurely locking a weak/late quality=0 shot.
            if (remaining <= 0.56f)
            {
                int quality = (remaining >= 0.03f && remaining <= goldWindow) ? 2 : (remaining >= 0.02f ? 1 : 0);
                LockInPlayerVolley(wantTip, quality);
            }
            else if (!_playerEarlyBuffered || wantTip != _playerQueuedTip)
            {
                _playerEarlyBuffered = true;
                _playerQueuedTip = wantTip;
                MarkHudDirty();
            }
        }

        private void LockInPlayerVolley(bool tip, int timingQuality)
        {
            _playerHitQueued = true;
            _playerEarlyBuffered = false;
            _playerQueuedTip = tip;
            _queuedTimingQuality = timingQuality;

            SportAnimKind anim = _teamTouches >= 2
                ? (tip ? SportAnimKind.VolleyballTip : SportAnimKind.VolleyballSpike)
                : SportAnimKind.VolleyballBump;
            float dur = anim == SportAnimKind.VolleyballSpike ? 0.64f : 0.48f;
            float peakLead = anim == SportAnimKind.VolleyballSpike ? 0.27f : 0.20f;
            float remaining = Mathf.Max(0f, _flightDuration - _flightElapsed);
            if (remaining <= peakLead + 0.04f)
            {
                _playerAnimPending = false;
                _player.Humanoid?.PlaySportAnim(anim, dur);
            }
            else
            {
                _playerAnimPending = true;
                _playerPendingAnim = anim;
                _playerPendingAnimDur = dur;
                _playerPendingAnimLead = peakLead;
            }
            MarkHudDirty();
        }

        private void SetupPlayerServe()
        {
            _phase = VolleyballMatchPhase.Serving;
            _awaitingPlayerServe = true;
            _isChargingServe = false;
            _serveCharge = 0f;
            _playerHitQueued = false;
            _playerEarlyBuffered = false;
            _playerInHitWindow = false;
            _playerAnimPending = false;
            _playerServeTossing = false;
            _npcSwingTriggered = false;
            _blockActiveTimer = 0f;
            _blockCooldown = 0f;
            _diveTimer = 0f;
            _teamTouches = 0;
            _rallyCount = 0;
            _targetTeam = 1;
            _flightFloatAmp = 0f;
            _pendingFlightFault = VolleyballPointReason.UncoveredBall;
            _pendingFaultU = 2f;
            _aimTargetLocal = new Vector2(0f, 5.2f);
            if (_ballTrail != null) { _ballTrail.Clear(); _ballTrail.emitting = false; }

            float tealRotSign = (_tealRotation % 2 == 0) ? 1f : -1f;
            float burgRotSign = (_burgundyRotation % 2 == 0) ? 1f : -1f;

            _teal[0].transform.localPosition = new Vector3(tealRotSign * -1.55f, 0f, -2.25f);
            _teal[0].SportCourtVelocity = Vector3.zero;
            _burgundy[0].transform.localPosition = new Vector3(burgRotSign * 1.45f, 0f, 2.20f);
            _burgundy[0].SportCourtVelocity = Vector3.zero;
            _burgundy[1].transform.localPosition = new Vector3(burgRotSign * -1.45f, 0f, 5.35f);
            _burgundy[1].SportCourtVelocity = Vector3.zero;

            _playerLocalPos = new Vector3(tealRotSign * 0.65f, 0f, -6.35f);
            _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
            _player.Humanoid?.SetLocomotion(0f, true, 0f);
            if (_landingRing != null) _landingRing.gameObject.SetActive(false);

            _ball.localPosition = _playerLocalPos + new Vector3(0.18f, 1.25f, 0.35f);
            MarkHudDirty();
        }

        private void LaunchPlayerServe(float charge)
        {
            _phase = VolleyballMatchPhase.ServeToss;
            _awaitingPlayerServe = false;
            _playerServeTossing = true;
            _playerServeTossTimer = _playerServeType == VolleyballServeType.Jump ? 0.24f : 0.16f;
            _playerServePendingCharge = charge;
            _playerServeTossStart = _ball != null ? _ball.localPosition : (_playerLocalPos + new Vector3(0.18f, 1.25f, 0.35f));
            _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
            _player.Humanoid?.PlaySportAnim(
                _playerServeType == VolleyballServeType.Jump ? SportAnimKind.VolleyballSpike : SportAnimKind.VolleyballBump,
                _playerServeType == VolleyballServeType.Jump ? 0.68f : 0.48f);
            MarkHudDirty();
        }

        private void ReleasePlayerServe(float charge)
        {
            _playerServeTossing = false;
            _npcSwingTriggered = false;
            _phase = VolleyballMatchPhase.InRally;
            _flightIsServe = true;
            _flightIsTip = false;
            _flightByPlayer = true;
            _pendingFlightFault = VolleyballPointReason.UncoveredBall;
            _pendingFaultU = 2f;

            bool isFloat = _playerServeType == VolleyballServeType.Float;
            if (isFloat) _stats.FloatServesUsed++; else _stats.JumpServesUsed++;

            float sweetMin = isFloat ? 0.36f : Mathf.Max(0.42f, 0.50f - _careerTechBonus * 0.28f);
            float sweetMax = isFloat ? 0.88f : Mathf.Min(0.92f, 0.86f + _careerTechBonus * 0.22f);
            float faultStart = isFloat ? 0.96f : Mathf.Min(0.97f, 0.91f + _careerTechBonus * 0.20f);
            bool isGolden = charge >= sweetMin && charge <= sweetMax;
            bool isOvercharged = charge > faultStart;
            bool isUndercharged = charge < (isFloat ? 0.10f : 0.16f);

            PlayHit(isGolden ? 0.72f : 0.52f, alwaysHear: true);

            // Serve fault risk (Net fault on undercharge/overcharge, or Long Out on overcharge)
            float faultRisk = isOvercharged
                ? (isFloat ? 0.32f : Mathf.Clamp(0.55f - _careerTechBonus * 0.7f, 0.25f, 0.60f))
                : (isUndercharged ? 0.45f : 0f);

            if (faultRisk > 0f && Random.value < faultRisk)
            {
                bool longOut = isOvercharged && Random.value < 0.55f;
                _stats.ServeFaults++;
                if (longOut)
                {
                    _stats.OutFaults++;
                    _flightStart = _playerLocalPos + Vector3.up * (2.15f * _careerJumpMul);
                    _flightEnd = new Vector3(Mathf.Clamp(_aimTargetLocal.x, -3.5f, 3.5f), 0.25f, HalfL + 1.15f);
                    _flightDuration = 0.72f;
                    _flightElapsed = 0f;
                    _flightArc = 1.65f;
                    _flightFloatAmp = 0f;
                    SetCallout(SportLoc.L("SERVİS AUTA GİTTİ!", "SERVE OUT OF BOUNDS!"), new Color(0.96f, 0.38f, 0.32f), 1.4f);
                    RecordTeamError(team: 0, byPlayer: true);
                    AwardVolleyPoint(tealWon: false, _flightEnd, VolleyballPointReason.OutFault);
                }
                else
                {
                    _stats.NetFaults++;
                    _flightStart = _playerLocalPos + Vector3.up * 2.05f;
                    _flightEnd = new Vector3(Mathf.Clamp(_playerLocalPos.x, -3.2f, 3.2f), 1.85f, -0.25f);
                    _flightDuration = 0.42f;
                    _flightElapsed = 0f;
                    _flightArc = 0.55f;
                    _flightFloatAmp = 0f;
                    SetCallout(SportLoc.L("SERVİS FİLEYE TAKILDI!", "SERVE HIT THE NET!"), new Color(0.96f, 0.38f, 0.32f), 1.4f);
                    RecordTeamError(team: 0, byPlayer: true);
                    AwardVolleyPoint(tealWon: false, _flightEnd, VolleyballPointReason.ServeFault);
                }
                return;
            }

            // Aim scatter shrinks with Career Technique stat
            float scatter = Mathf.Max(0.12f, (isGolden ? 0.22f : 0.65f) * (1f - _careerTechBonus * 1.4f));
            float aimX = _aimTargetLocal.x + Random.Range(-scatter, scatter);
            float aimZ = isFloat
                ? Mathf.Clamp(_aimTargetLocal.y + Random.Range(-0.55f, 0.55f), 3.4f, 6.6f)
                : (isGolden ? Random.Range(5.3f, 7.1f) : Random.Range(4.1f, 6.2f));

            // Check antenna / out-of-bounds crossing on extreme aim
            Vector3 startPos = _playerLocalPos + Vector3.up * (isFloat ? 1.92f : Mathf.Min(2.75f, 2.22f * _careerJumpMul));
            float arc = isFloat ? 2.40f : (isGolden ? 1.72f : 2.25f);
            EvaluateNetPlaneCrossing(startPos, new Vector3(aimX, 0.95f, aimZ), arc, out VolleyballPointReason crossFault, out float crossU);

            _targetTeam = 1;
            _targetIdx = 1; // Libero / back-row receives serves
            _teamTouches = 0; // Fresh 3-touch possession for Burgundy
            _rallyCount = 1;
            _flightStart = startPos;
            _flightEnd = new Vector3(Mathf.Clamp(aimX, -HalfW - 0.6f, HalfW + 0.6f), 0.95f, Mathf.Clamp(aimZ, 2.2f, HalfL + 0.7f));
            _flightArc = arc;

            float baseDur = isFloat
                ? Mathf.Lerp(1.16f, 0.96f, charge)
                : (isGolden ? (0.82f / _careerPowerMul) : (Mathf.Lerp(1.08f, 0.88f, charge) / _careerPowerMul));
            _flightDuration = Mathf.Clamp(baseDur, 0.60f, 1.24f);
            _flightElapsed = 0f;

            // Float serve adds genuine mid-air lateral knuckleball drift!
            _flightFloatAmp = isFloat ? (isGolden ? 0.58f : 0.36f) : 0f;
            _flightFloatFreq = isFloat ? 2.2f : 0f;
            _flightFloatPhase = Random.Range(0f, Mathf.PI * 2f);

            float dist = Vector3.Distance(_flightStart, _flightEnd);
            _flightSpeedKmh = Mathf.Clamp((dist / _flightDuration) * (isFloat ? 5.2f : 6.5f) * _careerPowerMul, 48f, 118f);
            _lastHitKmh = _flightSpeedKmh;
            if (_flightSpeedKmh > _stats.PeakSpeedKmh) _stats.PeakSpeedKmh = _flightSpeedKmh;

            if (crossFault != VolleyballPointReason.UncoveredBall)
            {
                _pendingFlightFault = crossFault;
                _pendingFaultU = crossU;
            }

            if (isFloat)
            {
                SetTrailColor(new Color(0.32f, 0.92f, 1.0f, 0.78f));
                if (_ballTrail != null) _ballTrail.emitting = true;
                GameFeelAudio.SpawnBurst(transform.TransformPoint(_flightStart), new Color(0.32f, 0.92f, 1.0f), count: 8, spread: 0.36f);
                if (isGolden)
                {
                    SetCallout(SportLoc.L($"SÜZÜLEN FLOAT SERVİS! ({Mathf.RoundToInt(_flightSpeedKmh)} km/s)", $"KNUCKLE FLOAT SERVE! ({Mathf.RoundToInt(_flightSpeedKmh)} km/h)"), new Color(0.32f, 0.94f, 1.0f), 1.25f);
                }
            }
            else if (isGolden)
            {
                SetTrailColor(new Color(1.0f, 0.86f, 0.24f, 0.92f));
                if (_ballTrail != null) _ballTrail.emitting = true;
                GameFeelAudio.SpawnBurst(transform.TransformPoint(_flightStart), new Color(1.0f, 0.86f, 0.24f), count: 12, spread: 0.48f);
                GameFeelAudio.TriggerHitstop(0.036f);
                _cameraRig?.AddShake(0.13f, 0.16f);
                SetCallout(SportLoc.L($"SIÇRAMALI SERVİS! ({Mathf.RoundToInt(_flightSpeedKmh)} km/s)", $"JUMP SERVE! ({Mathf.RoundToInt(_flightSpeedKmh)} km/h)"), new Color(1.0f, 0.86f, 0.24f), 1.25f);
            }
            else
            {
                SetTrailColor(new Color(0.28f, 0.92f, 0.84f, 0.70f));
                if (_ballTrail != null) _ballTrail.emitting = true;
                GameFeelAudio.SpawnBurst(transform.TransformPoint(_flightStart), new Color(0.24f, 0.90f, 0.85f), count: 7, spread: 0.35f);
            }
            MarkHudDirty();
        }

        private void StartAiServe(int servingTeam)
        {
            _phase = VolleyballMatchPhase.InRally;
            _awaitingPlayerServe = false;
            _isChargingServe = false;
            _flightIsServe = true;
            _flightIsTip = false;
            _flightByPlayer = false;
            _pendingFlightFault = VolleyballPointReason.UncoveredBall;
            _pendingFaultU = 2f;

            float tealRotSign = (_tealRotation % 2 == 0) ? 1f : -1f;
            float burgRotSign = (_burgundyRotation % 2 == 0) ? 1f : -1f;

            int sIdx = servingTeam == 0 ? _tealServerIdx : _burgundyServerIdx;
            if (servingTeam == 0 && _player != null)
            {
                // Teammate[0] is serving while Player[1] covers front/mid-court!
                sIdx = 0;
                _teal[0].transform.localPosition = new Vector3(tealRotSign * -1.4f, 0f, -6.25f);
                _teal[0].SportCourtVelocity = Vector3.zero;
                _playerLocalPos = new Vector3(tealRotSign * 0.9f, 0f, -2.35f);
                _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
            }
            else
            {
                _teal[0].transform.localPosition = new Vector3(tealRotSign * -1.55f, 0f, -2.35f);
                _teal[0].SportCourtVelocity = Vector3.zero;
                if (_player != null)
                {
                    _playerLocalPos = new Vector3(tealRotSign * 1.15f, 0f, -4.95f);
                    _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
                    _player.Humanoid?.SetLocomotion(0f, true, 0f);
                }
                else
                {
                    _teal[1].transform.localPosition = new Vector3(tealRotSign * 1.55f, 0f, -5.65f);
                    _teal[1].SportCourtVelocity = Vector3.zero;
                }
            }

            if (servingTeam == 1)
            {
                int frontIdx = 1 - sIdx;
                _burgundy[sIdx].transform.localPosition = new Vector3(burgRotSign * -1.45f, 0f, 6.25f);
                _burgundy[sIdx].SportCourtVelocity = Vector3.zero;
                _burgundy[frontIdx].transform.localPosition = new Vector3(burgRotSign * 1.45f, 0f, 2.35f);
                _burgundy[frontIdx].SportCourtVelocity = Vector3.zero;
            }
            else
            {
                _burgundy[0].transform.localPosition = new Vector3(burgRotSign * 1.50f, 0f, 2.35f);
                _burgundy[0].SportCourtVelocity = Vector3.zero;
                _burgundy[1].transform.localPosition = new Vector3(burgRotSign * -1.50f, 0f, 5.45f);
                _burgundy[1].SportCourtVelocity = Vector3.zero;
            }

            ProceduralHumanoid server = (servingTeam == 0 ? _teal : _burgundy)[sIdx];
            VolleyballServeType aiServeType = VolleyballTacticalAI.ChooseAiServeType(
                _difficulty,
                servingTeam == 0 ? _tealScore : _burgundyScore,
                servingTeam == 0 ? _burgundyScore : _tealScore);

            if (aiServeType == VolleyballServeType.Jump) _stats.JumpServesUsed++;
            else _stats.FloatServesUsed++;

            server.PlaySportAnim(
                aiServeType == VolleyballServeType.Jump ? SportAnimKind.VolleyballSpike : SportAnimKind.VolleyballBump,
                0.60f);

            _targetTeam = 1 - servingTeam;
            _targetIdx = 1;
            _teamTouches = 0;
            _rallyCount = 1;
            _playerHitQueued = false;
            _playerEarlyBuffered = false;
            _playerAnimPending = false;
            _playerServeTossing = false;
            _npcSwingTriggered = false;
            _playerInHitWindow = false;
            _blockActiveTimer = 0f;
            _blockCooldown = 0f;
            _diveTimer = 0f;

            // Realistic AI serve fault risk (higher on Jump serves, lower on Float serves)
            float aiFaultChance = _player != null
                ? (_difficulty.AiServeFaultRisk * (aiServeType == VolleyballServeType.Jump ? 1.25f : 0.55f))
                : 0.05f;
            if (Random.value < aiFaultChance)
            {
                _stats.ServeFaults++;
                bool netFault = Random.value < 0.6f;
                if (netFault) _stats.NetFaults++; else _stats.OutFaults++;
                RecordTeamError(servingTeam, byPlayer: false);
                Vector3 faultPos = netFault
                    ? new Vector3(server.transform.localPosition.x, 1.85f, servingTeam == 0 ? -0.25f : 0.25f)
                    : new Vector3(Random.Range(-3.2f, 3.2f), 0.3f, servingTeam == 0 ? HalfL + 1.0f : -HalfL - 1.0f);
                if (_player != null)
                {
                    SetCallout(
                        netFault
                            ? SportLoc.L("RAKİP SERVİSİ FİLEDE!", "RIVAL SERVE INTO NET!")
                            : SportLoc.L("RAKİP SERVİSİ AUT!", "RIVAL SERVE OUT!"),
                        new Color(0.28f, 0.94f, 0.80f), 1.35f);
                }
                AwardVolleyPoint(tealWon: servingTeam != 0, faultPos, netFault ? VolleyballPointReason.ServeFault : VolleyballPointReason.OutFault);
                return;
            }

            float recvZ = _targetTeam == 0 ? Random.Range(-5.9f, -3.5f) : Random.Range(4.0f, 6.2f);
            _flightStart = server.transform.localPosition + Vector3.up * (aiServeType == VolleyballServeType.Jump ? 2.15f : 1.85f);
            _flightEnd = new Vector3(Random.Range(-3.0f, 3.0f), 1.02f, recvZ);
            if (_targetTeam == 0 && _teal != null && _teal.Length >= 2 && _teal[0] != null)
            {
                Vector3 p0 = _teal[0].transform.localPosition;
                Vector3 p1 = _player != null ? _playerLocalPos : _teal[1].transform.localPosition;
                float d0 = Vector2.Distance(new Vector2(p0.x, p0.z), new Vector2(_flightEnd.x, _flightEnd.z));
                float d1 = Vector2.Distance(new Vector2(p1.x, p1.z), new Vector2(_flightEnd.x, _flightEnd.z));
                _targetIdx = (_player != null && _playerIdleTimer >= 1.8f) || d0 <= d1 + 0.45f ? 0 : 1;
            }
            float baseDur = aiServeType == VolleyballServeType.Jump ? 1.02f : 1.16f;
            _flightDuration = _player != null
                ? Mathf.Max(0.84f, baseDur / _difficulty.AiSpikeSpeedScale)
                : 1.08f;
            _flightElapsed = 0f;
            _flightArc = aiServeType == VolleyballServeType.Jump ? 2.15f : 2.65f;
            _flightFloatAmp = aiServeType == VolleyballServeType.Float ? 0.42f : 0f;
            _flightFloatFreq = aiServeType == VolleyballServeType.Float ? 2.1f : 0f;
            _flightFloatPhase = Random.Range(0f, Mathf.PI * 2f);
            _flightSpeedKmh = Mathf.Clamp((Vector3.Distance(_flightStart, _flightEnd) / _flightDuration) * 5.8f, 48f, 102f);

            PlayHit(0.45f, alwaysHear: _player != null);
            MarkHudDirty();
        }

        private void EvaluateNetPlaneCrossing(Vector3 start, Vector3 end, float arc, out VolleyballPointReason fault, out float crossU)
        {
            fault = VolleyballPointReason.UncoveredBall;
            crossU = 2f;
            if ((start.z < 0f && end.z > 0f) || (start.z > 0f && end.z < 0f))
            {
                float u = Mathf.Clamp01(-start.z / (end.z - start.z));
                float crossX = Mathf.Lerp(start.x, end.x, u);
                float crossY = Mathf.Lerp(start.y, end.y, u) + 4f * arc * u * (1f - u);
                VolleyballPointReason check = VolleyballRules.CheckNetAndAntennaCrossing(crossX, crossY);
                if (check != VolleyballPointReason.UncoveredBall)
                {
                    fault = check;
                    crossU = u;
                }
            }
        }

        private void SetCallout(string text, Color color, float duration)
        {
            _calloutText = text;
            _calloutColor = color;
            _calloutTimer = duration;
            MarkHudDirty();
        }

        private void Update()
        {
            if (_teal == null || _burgundy == null || _ball == null) return;
            if (_player != null && PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * Time.timeScale;
            if (_blockActiveTimer > 0f) _blockActiveTimer -= dt;
            if (_blockCooldown > 0f) _blockCooldown -= dt;
            if (_hudRefreshCooldown > 0f) _hudRefreshCooldown -= dt;
            if (_calloutTimer > 0f)
            {
                _calloutTimer -= dt;
                if (_calloutTimer <= 0f) MarkHudDirty();
            }

            if (_player != null)
            {
                _stamina = Mathf.Min(100f, _stamina + 18f * _careerStaminaRegenMul * dt);
                _playerIdleTimer += dt;
            }

            if (_pauseTimer > 0f)
            {
                _pauseTimer -= dt;
                IdleTeam(_teal);
                IdleTeam(_burgundy);
                if (_player != null) _player.Humanoid?.SetLocomotion(0f, true, 0f);
                if (_landingRing != null) _landingRing.gameObject.SetActive(false);
                if (_aimReticle != null) _aimReticle.gameObject.SetActive(false);

                if (_pauseTimer <= 0f)
                {
                    if (!_matchOver)
                    {
                        BeginNextServe();
                    }
                    MarkHudDirty();
                }
                return;
            }

            if (_matchOver)
            {
                IdleTeam(_teal);
                IdleTeam(_burgundy);
                if (_player != null) _player.Humanoid?.SetLocomotion(0f, true, 0f);
                if (_aimReticle != null) _aimReticle.gameObject.SetActive(false);
                return;
            }

            if (_player != null && _awaitingPlayerServe)
            {
                Vector2 input = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
                if (_isChargingServe)
                {
                    _serveCharge += dt / 0.82f;
                    _aimTargetLocal.x = Mathf.Clamp(_aimTargetLocal.x + input.x * 5.2f * dt, -3.95f, 3.95f);
                    _aimTargetLocal.y = Mathf.Clamp(_aimTargetLocal.y + input.y * 3.8f * dt, 3.4f, 7.1f);
                    if (_serveCharge >= 1.0f)
                    {
                        _serveCharge = 1.0f;
                        TriggerPrimaryRelease(0.85f);
                    }
                }
                else if (Mathf.Abs(input.x) > 0.1f)
                {
                    float prevServeX = _playerLocalPos.x;
                    _playerLocalPos.x = Mathf.Clamp(_playerLocalPos.x + input.x * 3.1f * _careerSpeedMul * dt, -3.1f, 3.1f);
                    _aimTargetLocal.x = Mathf.Clamp(_playerLocalPos.x * 0.9f, -3.5f, 3.5f);
                    _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
                    float serveShuffleSpd = Mathf.Abs(_playerLocalPos.x - prevServeX) / Mathf.Max(0.0001f, dt);
                    _player.Humanoid?.SetLocomotion(serveShuffleSpd, true, 0f, transform.right * Mathf.Sign(input.x), sampleGround: false);
                }
                else
                {
                    _player.Humanoid?.SetLocomotion(0f, true, 0f);
                }

                UpdateAimReticle(show: true);
                Vector3 holdPos = _playerLocalPos + new Vector3(0.08f, 1.18f + Mathf.Sin(Time.time * 4f) * 0.03f, 0.38f);
                UpdateBallAndShadow(holdPos, 0f);
                Vector3 ballW = _ball.position;
                Vector3 pRight = _player.transform.right;
                _player.Humanoid?.SetDualHandAction(true,
                    ballW - pRight * 0.11f - Vector3.up * 0.04f,
                    ballW + pRight * 0.11f - Vector3.up * 0.04f,
                    0.85f, 0.85f,
                    spineLeanDeg: _isChargingServe ? 10f : 4f,
                    headPitchDeg: -4f,
                    hipsDrop: _isChargingServe ? 0.08f : 0.02f);
                _player.Humanoid?.SetLookAtPoint(true, ballW);
                return;
            }

            if (_player != null && _playerServeTossing)
            {
                _playerServeTossTimer -= dt;
                float totalToss = _playerServeType == VolleyballServeType.Jump ? 0.24f : 0.16f;
                float tossU = Mathf.Clamp01(1f - _playerServeTossTimer / totalToss);
                Vector3 tossPeak = _playerLocalPos + new Vector3(0.08f, _playerServeType == VolleyballServeType.Jump ? 2.25f : 1.75f, 0.28f);
                Vector3 tossPos = Vector3.Lerp(_playerServeTossStart, tossPeak, Mathf.SmoothStep(0f, 1f, tossU));
                tossPos.y += Mathf.Sin(tossU * Mathf.PI) * 0.22f;
                UpdateBallAndShadow(tossPos, dt);
                _player.Humanoid?.SetLookAtPoint(true, _ball.position);
                if (_playerServeTossTimer <= 0f)
                {
                    ReleasePlayerServe(_playerServePendingCharge);
                }
                return;
            }

            _flightElapsed += dt;
            float u = Mathf.Clamp01(_flightElapsed / Mathf.Max(0.08f, _flightDuration));
            float remaining = Mathf.Max(0f, _flightDuration - _flightElapsed);
            Vector3 ballPos = Vector3.Lerp(_flightStart, _flightEnd, u);
            ballPos.y += 4f * _flightArc * u * (1f - u);
            if (_flightFloatAmp > 0.001f)
            {
                // Realistic lateral float-serve knuckleball drift
                ballPos.x += Mathf.Sin(u * Mathf.PI * _flightFloatFreq + _flightFloatPhase) * _flightFloatAmp * Mathf.Sin(u * Mathf.PI);
            }

            // Check mid-flight Net / Antenna fault right as the ball crosses z = 0
            if (_pendingFlightFault != VolleyballPointReason.UncoveredBall && u >= _pendingFaultU)
            {
                VolleyballPointReason fault = _pendingFlightFault;
                _pendingFlightFault = VolleyballPointReason.UncoveredBall;
                int faultingTeam = 1 - _targetTeam;
                bool byPlayer = faultingTeam == 0 && _flightByPlayer;
                RecordTeamError(faultingTeam, byPlayer);
                if (fault == VolleyballPointReason.AntennaFault)
                {
                    _stats.AntennaFaults++;
                    if (_player != null)
                    {
                        SetCallout(SportLoc.L("ANTEN HATASI!", "ANTENNA FAULT!"), new Color(0.96f, 0.36f, 0.30f), 1.4f);
                    }
                }
                else
                {
                    _stats.NetFaults++;
                    if (_player != null)
                    {
                        SetCallout(SportLoc.L("FİLE HATASI!", "NET FAULT!"), new Color(0.96f, 0.36f, 0.30f), 1.4f);
                    }
                }
                UpdateBallAndShadow(ballPos, dt);
                AwardVolleyPoint(tealWon: faultingTeam != 0, ballPos, fault);
                return;
            }

            ProceduralHumanoid[] recvTeam = _targetTeam == 0 ? _teal : _burgundy;
            bool targetIsPlayer = _player != null && _targetTeam == 0 && _targetIdx == 1;

            if (_player != null)
            {
                UpdatePlayerVolleyMovement(dt, targetIsPlayer);
                UpdateLandingRing(targetIsPlayer, remaining);
                UpdateAimReticle(show: IsPlayerAttackSet);

                if (IsPlayerAttackSet && InputHub.Instance != null)
                {
                    Vector2 aim = InputHub.Instance.MoveInput;
                    if (aim.sqrMagnitude > 0.04f)
                    {
                        _aimTargetLocal.x = Mathf.Clamp(aim.x * 3.85f, -3.85f, 3.85f);
                        _aimTargetLocal.y = Mathf.Clamp(4.4f + aim.y * 2.5f, 1.85f, 7.1f);
                    }
                }

                if (targetIsPlayer)
                {
                    if (_playerEarlyBuffered && !_playerHitQueued && remaining <= 0.24f)
                    {
                        LockInPlayerVolley(_playerQueuedTip, timingQuality: 1);
                    }
                    if (_playerAnimPending && remaining <= _playerPendingAnimLead)
                    {
                        _playerAnimPending = false;
                        _player.Humanoid?.PlaySportAnim(_playerPendingAnim, _playerPendingAnimDur);
                    }
                    _playerInHitWindow = !_playerHitQueued && remaining <= PlayerHitWindow && remaining >= 0.02f;
                }
                else
                {
                    _playerInHitWindow = false;
                }
            }

            // 8 Hz Tactical AI tick (computes rotation-aware & libero back-row targets with zero allocations)
            Vector3 burgBlockerPos = _burgundy[0] != null ? _burgundy[0].transform.localPosition : new Vector3(1.3f, 0f, 1.2f);
            _ai.Tick(
                dt,
                _player != null,
                in _difficulty,
                _targetTeam,
                _targetIdx,
                _teamTouches,
                _tealRotation,
                _burgundyRotation,
                _flightEnd,
                _playerLocalPos,
                burgBlockerPos,
                HalfW,
                HalfL);

            // Pre-trigger NPC swing animation right before ball arrival
            // A set is met above the head in a small jump, a spike at the top of a high one: each starts early enough to be there in time.
            bool isNpcSpike = _teamTouches >= 2 && !(_player != null && _targetTeam == 0 && _targetIdx == 0);
            bool isNpcSet = !isNpcSpike && _flightEnd.y > 1.5f;
            if (!targetIsPlayer && !_npcSwingTriggered && remaining <= (isNpcSpike ? 0.34f : isNpcSet ? 0.26f : 0.22f) && recvTeam[_targetIdx] != null && recvTeam[_targetIdx].gameObject.activeSelf)
            {
                ProceduralHumanoid npcHitter = recvTeam[_targetIdx];
                Vector3 dHitter = npcHitter.transform.localPosition - _flightEnd;
                dHitter.y = 0f;
                float npcReach = (_player != null && _targetTeam == 1 && _teamTouches == 0)
                    ? (_targetIdx == 1 ? _difficulty.LiberoDigReach : 1.45f)
                    : 4.5f;
                if (dHitter.magnitude <= npcReach)
                {
                    _npcSwingTriggered = true;
                    bool isLiberoDive = _targetTeam == 1 && _targetIdx == 1 && _teamTouches == 0 && dHitter.magnitude > 1.15f;
                    if (isLiberoDive)
                    {
                        npcHitter.PlaySportAnim(SportAnimKind.VolleyballDiveSave, 0.50f);
                    }
                    else
                    {
                        npcHitter.PlaySportAnim(isNpcSpike ? SportAnimKind.VolleyballSpike : isNpcSet ? SportAnimKind.VolleyballBlock : SportAnimKind.VolleyballBump, isNpcSpike ? 0.60f : isNpcSet ? 0.54f : 0.48f);
                    }
                }
            }
            LeadHandsToBall(targetIsPlayer ? (_playerHitQueued ? _player.Humanoid : null) : _npcSwingTriggered ? recvTeam[_targetIdx] : null, remaining);

            // Smoothly steer NPCs toward cached 8 Hz AI targets
            if (_teal[0] != null && _teal[0].gameObject.activeSelf)
            {
                MoveVolleyPlayer(_teal[0], _ai.Teal0Target, _ai.Teal0Speed, dt, 1f);
            }
            if (_player == null && _teal[1] != null && _teal[1].gameObject.activeSelf)
            {
                MoveVolleyPlayer(_teal[1], _ai.Teal1Target, _ai.Teal1Speed, dt, 1f);
            }
            if (_burgundy[0] != null && _burgundy[0].gameObject.activeSelf)
            {
                MoveVolleyPlayer(_burgundy[0], _ai.Burgundy0Target, _ai.Burgundy0Speed, dt, -1f);
            }
            if (_burgundy[1] != null && _burgundy[1].gameObject.activeSelf)
            {
                MoveVolleyPlayer(_burgundy[1], _ai.Burgundy1Target, _ai.Burgundy1Speed, dt, -1f);
            }

            if (u >= 1f)
            {
                ResolveBallArrival(ballPos, targetIsPlayer, recvTeam);
            }

            UpdateBallAndShadow(ballPos, dt);
            if (_player != null)
            {
                _player.Humanoid?.SetLookAtPoint(true, _ball.position);
                int hash = (_targetTeam * 100) + (_targetIdx * 10) + _teamTouches
                    + (_playerInHitWindow ? 1000 : 0)
                    + (_playerHitQueued ? 2000 : 0)
                    + (CanPlayerNetBlock ? 4000 : 0);
                if (hash != _lastHudHash && _hudRefreshCooldown <= 0f)
                {
                    _lastHudHash = hash;
                    MarkHudDirty();
                }
            }
        }

        private void BeginNextServe()
        {
            if (_player != null)
            {
                if (_servingTeam == 0 && _tealServerIdx == 1)
                {
                    SetupPlayerServe();
                }
                else
                {
                    StartAiServe(_servingTeam);
                }
            }
            else
            {
                StartAiServe(_servingTeam);
            }
        }

        private void UpdateAimReticle(bool show)
        {
            if (_aimReticle == null) return;
            if (_aimReticle.gameObject.activeSelf != show) _aimReticle.gameObject.SetActive(show);
            if (!show) return;
            _aimReticle.localPosition = new Vector3(_aimTargetLocal.x, 0.045f, _aimTargetLocal.y);
            float pulse = 1.0f + Mathf.Sin(Time.time * 7f) * 0.10f;
            _aimReticle.localScale = new Vector3(pulse, 1f, pulse);
        }

        private void UpdatePlayerVolleyMovement(float dt, bool targetIsPlayer)
        {
            if (_diveTimer > 0f)
            {
                _diveTimer -= dt;
                float spdDive = Mathf.Lerp(1.6f, 7.2f * _careerSpeedMul, Mathf.Clamp01(_diveTimer / 0.44f));
                _playerLocalPos += _diveDir * (spdDive * dt);
                _playerLocalPos.x = Mathf.Clamp(_playerLocalPos.x, -HalfW + 0.5f, HalfW - 0.5f);
                _playerLocalPos.z = Mathf.Clamp(_playerLocalPos.z, -HalfL + 0.6f, -0.82f);
                _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
                _player.Humanoid?.SetLocomotion(0f, true, 0f, transform.TransformDirection(_diveDir), sampleGround: false);
                return;
            }

            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            Vector3 desired = _playerLocalPos;
            bool userSteering = move.sqrMagnitude > 0.04f;
            if (userSteering) _playerIdleTimer = 0f;

            if (IsPlayerAttackSet)
            {
                Vector3 drop = new Vector3(_flightEnd.x, 0f, _flightEnd.z);
                desired = Vector3.MoveTowards(desired, drop, 5.8f * _careerSpeedMul * dt);
            }
            else if (userSteering)
            {
                desired += new Vector3(move.x, 0f, move.y).normalized * (5.25f * _careerSpeedMul * dt);
            }
            else if (targetIsPlayer)
            {
                Vector3 drop = new Vector3(_flightEnd.x, 0f, _flightEnd.z);
                float assistSpd = Mathf.Max(3.85f, _difficulty.LiberoSpeed * 0.94f) * _careerSpeedMul;
                desired = Vector3.MoveTowards(desired, drop, assistSpd * dt);
            }
            else if (_targetTeam == 1)
            {
                // When Burgundy has the ball and player isn't actively steering, drift back into
                // ready back-court defensive posture (mirrors Burgundy Libero positioning).
                float teal0X = (_teal != null && _teal.Length > 0 && _teal[0] != null) ? _teal[0].transform.localPosition.x : -1.2f;
                Vector3 defReady = new Vector3(Mathf.Clamp(-teal0X * 0.55f, -2.4f, 2.4f), 0f, -4.85f);
                desired = Vector3.MoveTowards(desired, defReady, 3.85f * _careerSpeedMul * dt);
            }

            desired.x = Mathf.Clamp(desired.x, -HalfW + 0.5f, HalfW - 0.5f);
            desired.z = Mathf.Clamp(desired.z, -HalfL + 0.6f, -0.82f);

            Vector3 step = desired - _playerLocalPos;
            float spd = step.magnitude / Mathf.Max(0.001f, dt);
            _playerLocalPos = desired;
            _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
            Vector3 wDir = step.sqrMagnitude > 0.0001f ? transform.TransformDirection(step.normalized) : transform.forward;
            _player.Humanoid?.SetLocomotion(spd, true, 0f, wDir, sampleGround: false);
        }

        private void UpdateLandingRing(bool targetIsPlayer, float remaining)
        {
            if (_landingRing == null) return;
            if (!targetIsPlayer)
            {
                if (_landingRing.gameObject.activeSelf) _landingRing.gameObject.SetActive(false);
                return;
            }

            if (!_landingRing.gameObject.activeSelf) _landingRing.gameObject.SetActive(true);
            _landingRing.localPosition = new Vector3(_flightEnd.x, 0.032f, _flightEnd.z);
            float progress = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.25f, _flightDuration));
            float scale = _playerHitQueued ? 1.05f : Mathf.Lerp(1.85f, 0.85f, progress);
            _landingRing.localScale = new Vector3(scale, 0.012f, scale);

            if (_landingRingRenderer != null && _ringProps != null)
            {
                Color c;
                Color em;
                float goldWindow = 0.28f + _careerTechBonus * 0.22f;
                if (_playerHitQueued)
                {
                    c = new Color(1.0f, 0.86f, 0.24f, 1f);
                    em = new Color(0.65f, 0.50f, 0.08f, 1f);
                }
                else if (remaining <= goldWindow)
                {
                    c = new Color(1.0f, 0.85f, 0.18f, 1f);
                    em = new Color(0.70f, 0.54f, 0.06f, 1f);
                }
                else if (remaining <= PlayerHitWindow)
                {
                    c = new Color(0.20f, 0.96f, 0.62f, 1f);
                    em = new Color(0.10f, 0.62f, 0.36f, 1f);
                }
                else
                {
                    c = new Color(0.95f, 0.76f, 0.28f, 1f);
                    em = new Color(0.28f, 0.20f, 0.04f, 1f);
                }
                _ringProps.SetColor(BaseColorId, c);
                _ringProps.SetColor(EmissionColorId, em);
                _landingRingRenderer.SetPropertyBlock(_ringProps);
            }
        }

        private void ResolveBallArrival(Vector3 ballPos, bool targetIsPlayer, ProceduralHumanoid[] recvTeam)
        {
            _flightFloatAmp = 0f;

            // Check Out-Of-Bounds landing before contact if ball was going out
            bool landingOut = Mathf.Abs(_flightEnd.x) > HalfW + 0.08f || Mathf.Abs(_flightEnd.z) > HalfL + 0.08f;
            if (landingOut)
            {
                int hitterTeam = 1 - _targetTeam;
                _stats.OutFaults++;
                RecordTeamError(hitterTeam, byPlayer: hitterTeam == 0 && _flightByPlayer);
                if (_player != null)
                {
                    SetCallout(SportLoc.L("TOP AUTA GİTTİ!", "BALL OUT OF BOUNDS!"), hitterTeam == 0 ? new Color(0.96f, 0.38f, 0.32f) : new Color(0.28f, 0.94f, 0.80f), 1.35f);
                }
                AwardVolleyPoint(tealWon: hitterTeam != 0, ballPos, VolleyballPointReason.OutFault);
                return;
            }

            if (targetIsPlayer)
            {
                Vector3 dp = new Vector3(_flightEnd.x - _playerLocalPos.x, 0f, _flightEnd.z - _playerLocalPos.z);
                float maxReach = (_diveTimer > 0f ? 2.65f : 1.95f) * Mathf.Lerp(1f, 1.12f, _careerJumpMul - 1f);
                bool playerMissedReach = !_playerHitQueued || dp.magnitude > maxReach;

                // Even when the player is within reach and tapped, a tough serve or monster rival spike
                // can still overpower a late/off-balance dig — calibrated symmetrically with Burgundy's Libero.
                bool playerOverpowered = false;
                if (!playerMissedReach && _diveTimer <= 0f)
                {
                    if (_flightIsServe)
                    {
                        float shankRisk = VolleyballRules.ComputeServeAceChance(_flightSpeedKmh, _queuedTimingQuality);
                        playerOverpowered = shankRisk > 0f && Random.value < shankRisk;
                    }
                    else
                    {
                        bool attackerIsReceiving = _servingTeam == 0; // Burgundy attacked while Teal served
                        float distRatio = dp.magnitude / Mathf.Max(0.4f, maxReach);
                        float killChance = VolleyballRules.ComputeAttackKillChance(
                            _rallyCount, attackerIsReceiving, _flightSpeedKmh, distRatio, _queuedTimingQuality, _flightIsTip);
                        playerOverpowered = Random.value < killChance;
                    }
                }

                if (playerMissedReach || playerOverpowered)
                {
                    // Before conceding an Ace or Kill, check if AI teammate (_teal[0]) is close enough to cover!
                    if (playerMissedReach && _teal != null && _teal.Length > 0 && _teal[0] != null && _teal[0].gameObject.activeSelf)
                    {
                        Vector3 tp0 = _teal[0].transform.localPosition;
                        float mateDist = Vector2.Distance(new Vector2(tp0.x, tp0.z), new Vector2(_flightEnd.x, _flightEnd.z));
                        float mateRescueReach = _flightIsServe
                            ? Mathf.Max(2.05f, _difficulty.LiberoDigReach + 0.45f)
                            : Mathf.Max(1.65f, _difficulty.LiberoDigReach + 0.10f);
                        if (mateDist <= mateRescueReach)
                        {
                            _targetIdx = 0;
                            targetIsPlayer = false;
                            _playerHitQueued = false;
                            _playerEarlyBuffered = false;
                            _playerInHitWindow = false;
                        }
                    }

                    if (targetIsPlayer)
                    {
                        GameFeelAudio.SpawnBurst(transform.TransformPoint(ballPos), new Color(0.92f, 0.82f, 0.58f), count: 12, spread: 0.45f);
                        VolleyballPointReason reason = _flightIsServe ? VolleyballPointReason.Ace : VolleyballPointReason.Kill;
                        if (_flightIsServe) _stats.BurgundyAces++;
                        else _stats.BurgundyKills++;
                        AwardVolleyPoint(tealWon: false, ballPos, reason);
                        return;
                    }
                }
            }

            if (targetIsPlayer)
            {
                // Enforce strict 3-touch rule!
                _teamTouches++;
                if (_teamTouches > VolleyballRules.MaxTeamTouches)
                {
                    _stats.FourHitViolations++;
                    RecordTeamError(team: 0, byPlayer: true);
                    SetCallout(SportLoc.L("4 DOKUNUŞ HATASI!", "FOUR-HIT VIOLATION!"), new Color(0.96f, 0.36f, 0.30f), 1.4f);
                    AwardVolleyPoint(tealWon: false, ballPos, VolleyballPointReason.FourHitFault);
                    return;
                }
                if (_teamTouches > _stats.MaxTouchesInPlay) _stats.MaxTouchesInPlay = _teamTouches;

                bool isAttack = _teamTouches >= 3;
                bool doTip = isAttack && _playerQueuedTip;
                int quality = _queuedTimingQuality;
                _playerHitQueued = false;
                _playerEarlyBuffered = false;
                _playerInHitWindow = false;
                PlayHit(isAttack ? (doTip ? 0.38f : 0.72f) : 0.45f, alwaysHear: true);

                if (!isAttack)
                {
                    // Touch 1 (Bump / Dig) -> pass to front setter teammate _teal[0] for Touch 2!
                    _stats.PlayerDigs++;
                    _stats.TealDigs++;
                    _targetIdx = 0;
                    _flightStart = ballPos;
                    _flightEnd = new Vector3(-1.25f, quality == 2 ? 2.25f : 1.92f, -1.95f);
                    _flightDuration = quality == 2 ? 0.72f : 0.82f;
                    _flightElapsed = 0f;
                    _flightArc = quality == 2 ? 1.95f : 1.50f;
                    _flightIsServe = false;
                    _flightIsTip = false;
                    _flightByPlayer = true;
                    if (quality == 2)
                    {
                        SetCallout(SportLoc.L("MÜKEMMEL MANŞET! (1/3)", "PERFECT DIG! (1/3)"), new Color(1.0f, 0.86f, 0.24f), 0.95f);
                    }
                    MarkHudDirty();
                    return;
                }

                // Touch 3: Player Attack (SPIKE vs PLASE TIP) over the 2.43 m net!
                _rallyCount++;
                if (_rallyCount > _stats.LongestRally) _stats.LongestRally = _rallyCount;

                // Placement scatter reduced by Career Technique
                float scatter = Mathf.Max(0.10f, (quality == 2 ? 0.16f : (quality == 1 ? 0.42f : 0.78f)) * (1f - _careerTechBonus * 1.4f));
                float targetX = _aimTargetLocal.x + Random.Range(-scatter, scatter);
                float targetZ = doTip
                    ? Random.Range(1.75f, 2.95f)
                    : Mathf.Clamp(_aimTargetLocal.y + Random.Range(-scatter, scatter), 3.4f, 7.15f);

                // Poorly timed (Late) spike has a small realistic net/out error chance
                if (!doTip && quality == 0 && Random.value < Mathf.Max(0.05f, 0.12f - _careerTechBonus * 0.35f))
                {
                    _stats.NetFaults++;
                    RecordTeamError(team: 0, byPlayer: true);
                    SetCallout(SportLoc.L("SMAÇ FİLEYE TAKILDI!", "SPIKE INTO THE NET!"), new Color(0.96f, 0.36f, 0.30f), 1.35f);
                    AwardVolleyPoint(tealWon: false, new Vector3(ballPos.x, 1.9f, -0.2f), VolleyballPointReason.NetFault);
                    return;
                }

                // Spike Power & Placement vs Rival Front Blocker duel at the net!
                float spikeContactHeight = Mathf.Min(3.15f, (2.22f + quality * 0.14f) * _careerJumpMul);
                float spikePowerScore = (0.72f + quality * 0.20f) * _careerPowerMul;
                if (!doTip && _burgundy[0] != null)
                {
                    float blockerX = _burgundy[0].transform.localPosition.x;
                    float netCrossX = Mathf.Lerp(ballPos.x, targetX, 0.34f);
                    float blockDist = Mathf.Abs(blockerX - netCrossX);

                    if (blockDist < _difficulty.BlockerReachX)
                    {
                        bool attackerIsReceiving = _servingTeam == 1; // Teal attacking while Burgundy served
                        VolleyballRules.ComputeBlockerRates(_rallyCount, attackerIsReceiving, out float stuffChance, out float roofRatio, out float softChance);
                        bool blockerBeatsHeight = _difficulty.BlockerHeightMeters >= spikeContactHeight - 0.10f;
                        if (blockerBeatsHeight && quality < 2 && blockDist < _difficulty.BlockerReachX * 0.58f && Random.value < stuffChance)
                        {
                            // STUFF / ROOF BLOCK by rival!
                            _burgundy[0].PlaySportAnim(SportAnimKind.VolleyballBlock, 0.62f);
                            GameFeelAudio.PlayVolleyBlockThud();
                            GameFeelAudio.SpawnBurst(transform.TransformPoint(new Vector3(netCrossX, 2.48f, 0.1f)), new Color(0.95f, 0.34f, 0.32f), count: 12, spread: 0.45f);
                            _cameraRig?.AddShake(0.14f, 0.18f);

                            if (spikePowerScore < 0.95f && Random.value < roofRatio)
                            {
                                // Straight roof block point for Burgundy
                                _stats.BurgundyBlocks++;
                                SetCallout(SportLoc.L("RAKİP DUVAR BLOK!", "RIVAL STUFF BLOCK!"), new Color(0.96f, 0.36f, 0.30f), 1.4f);
                                AwardVolleyPoint(tealWon: false, new Vector3(netCrossX, 0.35f, -1.35f), VolleyballPointReason.Block);
                                return;
                            }

                            // Coverable block rebound onto player's side (reset team touches to 0!)
                            _targetTeam = 0;
                            _targetIdx = 1;
                            _teamTouches = 0;
                            _flightStart = new Vector3(netCrossX, 2.45f, 0.0f);
                            _flightEnd = new Vector3(Mathf.Clamp(netCrossX + Random.Range(-1.4f, 1.4f), -3.2f, 3.2f), 1.0f, Random.Range(-4.5f, -2.6f));
                            _flightDuration = 0.88f;
                            _flightElapsed = 0f;
                            _flightArc = 1.85f;
                            _flightSpeedKmh = 46f;
                            _flightIsServe = false;
                            _flightIsTip = false;
                            _flightByPlayer = false;
                            SetCallout(SportLoc.L("RAKİP BLOKLADI · TOPU KURTAR!", "BLOCKED BY RIVAL · COVER!"), new Color(1.0f, 0.46f, 0.28f), 1.25f);
                            MarkHudDirty();
                            return;
                        }
                        else if (blockDist < _difficulty.BlockerReachX * 0.82f && Random.value < softChance)
                        {
                            // SOFT BLOCK DEFLECTION: slows the spike & pops it up for Burgundy's Libero (0 touches used!)
                            _stats.SoftBlocks++;
                            _burgundy[0].PlaySportAnim(SportAnimKind.VolleyballBlock, 0.56f);
                            GameFeelAudio.PlayVolleyBlockThud();
                            _targetTeam = 1;
                            _targetIdx = 1; // Libero digs the softened ball
                            _teamTouches = 0; // Block touch does NOT count as one of Burgundy's 3 touches!
                            _flightStart = new Vector3(netCrossX, 2.52f, 0.12f);
                            _flightEnd = new Vector3(Mathf.Clamp(targetX * 0.65f, -3.1f, 3.1f), 1.05f, Random.Range(3.8f, 5.6f));
                            _flightDuration = 0.96f;
                            _flightElapsed = 0f;
                            _flightArc = 2.25f;
                            _flightSpeedKmh = 48f;
                            _flightIsServe = false;
                            _flightIsTip = false;
                            _flightByPlayer = true;
                            SetCallout(SportLoc.L("BLOK TEMASI! (Yumuşatma)", "SOFT BLOCK TOUCH!"), new Color(0.95f, 0.78f, 0.28f), 1.05f);
                            MarkHudDirty();
                            return;
                        }
                    }
                    else if (doTip)
                    {
                        _burgundy[0].PlaySportAnim(SportAnimKind.VolleyballBlock, 0.56f);
                    }
                }

                // Launch ball over net to rival court
                Vector3 attackStart = new Vector3(ballPos.x, spikeContactHeight, ballPos.z);
                Vector3 attackEnd = new Vector3(targetX, 0.92f, targetZ);
                float attackArc = doTip ? 1.45f : (quality == 2 ? 1.12f : 1.72f);
                EvaluateNetPlaneCrossing(attackStart, attackEnd, attackArc, out VolleyballPointReason atkCrossFault, out float atkCrossU);

                _targetTeam = 1;
                float d0 = _burgundy[0] != null ? Vector2.Distance(new Vector2(_burgundy[0].transform.localPosition.x, _burgundy[0].transform.localPosition.z), new Vector2(targetX, targetZ)) : 99f;
                float d1 = _burgundy[1] != null ? Vector2.Distance(new Vector2(_burgundy[1].transform.localPosition.x, _burgundy[1].transform.localPosition.z), new Vector2(targetX, targetZ)) : 99f;
                // Libero[1] prioritizes back-row digs; Front[0] only grabs short drop-tips right behind the net
                _targetIdx = (doTip && d0 < d1 + 0.6f) ? 0 : 1;
                _teamTouches = 0; // Fresh 3-touch possession for Burgundy
                _flightStart = attackStart;
                _flightEnd = attackEnd;
                _flightArc = attackArc;
                _flightIsServe = false;
                _flightIsTip = doTip;
                _flightByPlayer = true;
                _pendingFlightFault = atkCrossFault;
                _pendingFaultU = atkCrossU;

                if (doTip)
                {
                    _flightDuration = 0.74f;
                    _flightSpeedKmh = 46f;
                    SetTrailColor(new Color(0.40f, 0.95f, 0.82f, 0.82f));
                    if (_ballTrail != null) _ballTrail.emitting = true;
                    GameFeelAudio.SpawnBurst(transform.TransformPoint(ballPos), new Color(0.40f, 0.96f, 0.82f), count: 8, spread: 0.35f);
                    SetCallout(SportLoc.L("AKILLI PLASE! (Blok Arkası)", "SMART DROP TIP! (Over Block)"), new Color(0.36f, 0.96f, 0.84f), 1.25f);
                }
                else
                {
                    float rawDur = quality == 2 ? 0.58f : (quality == 1 ? 0.76f : 0.92f);
                    _flightDuration = Mathf.Clamp(rawDur / _careerPowerMul, 0.46f, 0.98f);
                    float dist = Vector3.Distance(_flightStart, _flightEnd);
                    _flightSpeedKmh = Mathf.Clamp((dist / _flightDuration) * 6.5f * _careerPowerMul, 54f, 122f);
                    _lastHitKmh = _flightSpeedKmh;
                    if (_flightSpeedKmh > _stats.PeakSpeedKmh) _stats.PeakSpeedKmh = _flightSpeedKmh;

                    SetTrailColor(quality == 2 ? new Color(1.0f, 0.84f, 0.20f, 0.95f) : new Color(0.32f, 0.90f, 0.85f, 0.78f));
                    if (_ballTrail != null) _ballTrail.emitting = true;
                    GameFeelAudio.SpawnBurst(transform.TransformPoint(ballPos), quality == 2 ? new Color(1.0f, 0.85f, 0.22f) : new Color(0.32f, 0.92f, 0.82f), count: quality == 2 ? 14 : 8, spread: 0.48f);
                    if (quality == 2)
                    {
                        GameFeelAudio.TriggerHitstop(0.042f);
                        _cameraRig?.AddShake(0.16f, 0.20f);
                        SetCallout(SportLoc.L($"MÜKEMMEL SMAÇ! ({Mathf.RoundToInt(_flightSpeedKmh)} km/s)", $"MONSTER SPIKE! ({Mathf.RoundToInt(_flightSpeedKmh)} km/h)"), new Color(1.0f, 0.86f, 0.22f), 1.30f);
                    }
                }
                _flightElapsed = 0f;
                _playerAnimPending = false;
                _npcSwingTriggered = false;
                MarkHudDirty();
                return;
            }

            // --- NPC ARRIVAL (Teammate or Burgundy Blocker/Libero) ---
            // Symmetric tier-scaled reach, serve-receive & spike-dig model so Teal AI == Burgundy AI!
            ProceduralHumanoid hitter = recvTeam[_targetIdx];
            if (_player != null && _targetTeam == 0 && _teamTouches == 0 && hitter != null)
            {
                Vector3 dMate = hitter.transform.localPosition - _flightEnd;
                dMate.y = 0f;
                float speedPen = Mathf.Clamp((_flightSpeedKmh - 74f) * 0.010f, 0f, 0.22f);
                float baseReach = _flightIsServe ? (_difficulty.LiberoDigReach + 0.75f) : (_difficulty.LiberoDigReach + 0.14f);
                float mateReach = Mathf.Max(1.25f, baseReach - speedPen);
                bool mateMissed = dMate.magnitude > mateReach;
                if (!mateMissed)
                {
                    if (_flightIsServe)
                    {
                        float serveAceChance = VolleyballRules.ComputeServeAceChance(_flightSpeedKmh, defenderTimingQuality: 1);
                        mateMissed = Random.value < serveAceChance;
                    }
                    else
                    {
                        bool attackerIsReceiving = _servingTeam == 0; // Burgundy attacked while Teal served
                        float distRatio = dMate.magnitude / Mathf.Max(0.4f, mateReach);
                        float killChance = VolleyballRules.ComputeAttackKillChance(
                            _rallyCount, attackerIsReceiving, _flightSpeedKmh, distRatio, defenderTimingQuality: 1, _flightIsTip);
                        mateMissed = Random.value < killChance;
                    }
                }
                if (mateMissed)
                {
                    GameFeelAudio.SpawnBurst(transform.TransformPoint(ballPos), new Color(0.92f, 0.82f, 0.58f), count: 12, spread: 0.45f);
                    VolleyballPointReason reason = _flightIsServe ? VolleyballPointReason.Ace : VolleyballPointReason.Kill;
                    if (_flightIsServe) _stats.BurgundyAces++;
                    else _stats.BurgundyKills++;
                    _npcSwingTriggered = false;
                    AwardVolleyPoint(tealWon: false, ballPos, reason);
                    return;
                }
                _stats.TealDigs++;
            }
            if (_player != null && _targetTeam == 1 && _teamTouches == 0 && hitter != null)
            {
                Vector3 dHitter = hitter.transform.localPosition - _flightEnd;
                dHitter.y = 0f;
                float speedPenalty = Mathf.Clamp((_flightSpeedKmh - 74f) * 0.010f, 0f, 0.22f);
                float baseReach = _flightIsServe
                    ? (_difficulty.LiberoDigReach + 0.75f)
                    : (_targetIdx == 1 ? (_difficulty.LiberoDigReach + 0.10f) : 1.40f);
                float effectiveReach = Mathf.Max(1.20f, baseReach - speedPenalty);
                bool rivalMissed = dHitter.magnitude > effectiveReach;

                if (!rivalMissed)
                {
                    if (_flightIsServe)
                    {
                        float serveAceChance = VolleyballRules.ComputeServeAceChance(_flightSpeedKmh, defenderTimingQuality: 1);
                        rivalMissed = Random.value < serveAceChance;
                    }
                    else
                    {
                        bool attackerIsReceiving = _servingTeam == 1; // Teal attacked while Burgundy served
                        float distRatio = dHitter.magnitude / Mathf.Max(0.4f, effectiveReach);
                        float killChance = VolleyballRules.ComputeAttackKillChance(
                            _rallyCount, attackerIsReceiving, _flightSpeedKmh, distRatio, defenderTimingQuality: 1, _flightIsTip);
                        rivalMissed = Random.value < killChance;
                    }
                }

                if (rivalMissed)
                {
                    GameFeelAudio.SpawnBurst(transform.TransformPoint(ballPos), new Color(0.95f, 0.84f, 0.56f), count: 14, spread: 0.55f);
                    VolleyballPointReason winReason;
                    if (_flightIsServe)
                    {
                        winReason = VolleyballPointReason.Ace;
                        _stats.TealAces++;
                        if (_flightByPlayer) _stats.PlayerAces++;
                        SetCallout(SportLoc.L($"ACE SERVİS SAYISI! ({Mathf.RoundToInt(_flightSpeedKmh)} km/s)", $"SERVICE ACE! ({Mathf.RoundToInt(_flightSpeedKmh)} km/h)"), new Color(1.0f, 0.86f, 0.22f), 1.6f);
                    }
                    else
                    {
                        winReason = _flightIsTip ? VolleyballPointReason.DropTip : VolleyballPointReason.Kill;
                        _stats.TealKills++;
                        if (_flightByPlayer) _stats.PlayerKills++;
                        SetCallout(
                            _flightIsTip
                                ? SportLoc.L($"PLASE SAYISI! (Ralli {_rallyCount})", $"DROP TIP WINNER! (Rally {_rallyCount})")
                                : SportLoc.L($"SMAÇ SAYISI! ({Mathf.RoundToInt(_flightSpeedKmh)} km/s)", $"SPIKE KILL! ({Mathf.RoundToInt(_flightSpeedKmh)} km/h)"),
                            new Color(0.28f, 0.95f, 0.78f), 1.5f);
                    }
                    _npcSwingTriggered = false;
                    AwardVolleyPoint(tealWon: true, ballPos, winReason);
                    return;
                }
                else if (_targetIdx == 1)
                {
                    // Successful Libero back-row dig!
                    _stats.LiberoDigs++;
                    _stats.BurgundyDigs++;
                    if (_flightSpeedKmh >= 82f)
                    {
                        SetCallout(SportLoc.L("LİBERO KURTARDI!", "LIBERO DIG SAVE!"), new Color(0.98f, 0.62f, 0.28f), 0.95f);
                    }
                }
            }

            // Increment touch count & enforce strict 3-touch rule for NPCs too
            _teamTouches++;
            if (_teamTouches > VolleyballRules.MaxTeamTouches)
            {
                _stats.FourHitViolations++;
                RecordTeamError(_targetTeam, byPlayer: false);
                AwardVolleyPoint(tealWon: _targetTeam != 0, ballPos, VolleyballPointReason.FourHitFault);
                return;
            }
            if (_teamTouches > _stats.MaxTouchesInPlay) _stats.MaxTouchesInPlay = _teamTouches;

            PlayHit(_teamTouches >= 3 ? 0.52f : 0.36f, alwaysHear: _player != null);
            bool alreadySwung = _npcSwingTriggered;
            _npcSwingTriggered = false;

            // Player's front teammate (_teal[0]):
            // - When player is active, sets Touch 2 straight to player's attack zone so player gets to spike!
            // - When player is standing still (idle >= 1.8s), teammate builds a full 3-touch pass -> set -> attack on their own!
            if (_player != null && _targetTeam == 0 && _targetIdx == 0 && _teamTouches <= 2)
            {
                if (!alreadySwung) hitter.PlaySportAnim(SportAnimKind.VolleyballBump, 0.46f);
                if (_playerIdleTimer < 1.8f)
                {
                    _teamTouches = 2; // Now ready for Touch 3 (Player Spike/Tip)
                    if (_teamTouches > _stats.MaxTouchesInPlay) _stats.MaxTouchesInPlay = _teamTouches;
                    _targetIdx = 1;
                    _playerHitQueued = false;
                    _playerEarlyBuffered = false;
                    _playerAnimPending = false;
                    _flightStart = ballPos;
                    _flightEnd = new Vector3(Mathf.Clamp(_playerLocalPos.x * 0.45f + 0.55f, -2.1f, 2.2f), 2.15f, -2.05f);
                    _flightDuration = 0.90f;
                    _flightElapsed = 0f;
                    _flightArc = 2.05f;
                    _flightIsServe = false;
                    _flightIsTip = false;
                    _flightByPlayer = false;
                    if (_ballTrail != null) _ballTrail.emitting = false;
                    MarkHudDirty();
                    return;
                }
                else
                {
                    // Human player is standing still: teammate passes/sets to net and attacks on Touch 3!
                    _targetIdx = 0;
                    _flightStart = ballPos;
                    _flightEnd = new Vector3(
                        Mathf.Clamp(ballPos.x * 0.4f + Random.Range(-1.3f, 1.3f), -2.4f, 2.4f),
                        _teamTouches == 1 ? 2.10f : 2.35f,
                        _teamTouches == 1 ? -2.35f : -1.85f);
                    _flightDuration = _teamTouches == 1 ? 0.68f : 0.66f;
                    _flightElapsed = 0f;
                    _flightArc = 1.75f;
                    _flightIsServe = false;
                    _flightIsTip = false;
                    _flightByPlayer = false;
                    if (_ballTrail != null) _ballTrail.emitting = false;
                    MarkHudDirty();
                    return;
                }
            }

            if (_teamTouches == 1)
            {
                // Touch 1 (Dig/Receive) -> high pass to Setter (other teammate) for Touch 2
                if (!alreadySwung) hitter.PlaySportAnim(SportAnimKind.VolleyballBump, 0.48f);
                _targetIdx = 1 - _targetIdx;
                float frontZ = _targetTeam == 0 ? -1.85f : 1.85f;
                _flightStart = ballPos;
                _flightEnd = new Vector3(Random.Range(-2.1f, 2.1f), 2.12f, frontZ);
                _flightDuration = 0.74f;
                _flightElapsed = 0f;
                _flightArc = 1.65f;
                _flightIsServe = false;
                _flightIsTip = false;
                _flightByPlayer = false;
                if (_ballTrail != null) _ballTrail.emitting = false;
            }
            else if (_teamTouches == 2)
            {
                // Touch 2 (Set) -> high set to Attacker (other teammate) for Touch 3
                if (!alreadySwung) hitter.PlaySportAnim(SportAnimKind.VolleyballBump, 0.46f);
                _targetIdx = 1 - _targetIdx;
                float atkZ = _targetTeam == 0 ? -2.25f : 2.25f;
                _flightStart = ballPos;
                _flightEnd = new Vector3(Random.Range(-2.5f, 2.5f), 2.20f, atkZ);
                _flightDuration = 0.72f;
                _flightElapsed = 0f;
                _flightArc = 1.75f;
                _flightIsServe = false;
                _flightIsTip = false;
                _flightByPlayer = false;
                if (_ballTrail != null) _ballTrail.emitting = false;
            }
            else
            {
                // Touch 3: NPC Attack (Spike or Drop Tip) over the net!
                if (!alreadySwung) hitter.PlaySportAnim(SportAnimKind.VolleyballSpike, 0.60f);
                _rallyCount++;
                if (_rallyCount > _stats.LongestRally) _stats.LongestRally = _rallyCount;

                // AI Attack Error risk (Net / Out / Antenna) — symmetric for both Burgundy and Teal AI!
                bool aiAttackerIsReceiving = _targetTeam != _servingTeam;
                float aiErrChance = VolleyballRules.ComputeAiAttackErrorChance(in _difficulty, _rallyCount, aiAttackerIsReceiving);
                if (_player != null && Random.value < aiErrChance)
                {
                    bool isNetErr = Random.value < 0.55f;
                    bool isAntennaErr = !isNetErr && Random.value < 0.35f;
                    bool burgFault = _targetTeam == 1;
                    RecordTeamError(team: _targetTeam, byPlayer: false);
                    if (isNetErr)
                    {
                        _stats.NetFaults++;
                        SetCallout(
                            burgFault ? SportLoc.L("RAKİP SMACI FİLEDE!", "RIVAL SPIKE INTO NET!") : SportLoc.L("TAKIM SMACI FİLEDE!", "TEAM SPIKE INTO NET!"),
                            burgFault ? new Color(0.28f, 0.94f, 0.80f) : new Color(0.96f, 0.38f, 0.32f), 1.35f);
                        AwardVolleyPoint(tealWon: burgFault, new Vector3(ballPos.x, 1.9f, burgFault ? 0.2f : -0.2f), VolleyballPointReason.NetFault);
                    }
                    else if (isAntennaErr)
                    {
                        _stats.AntennaFaults++;
                        SetCallout(
                            burgFault ? SportLoc.L("RAKİP ANTEN HATASI!", "RIVAL ANTENNA FAULT!") : SportLoc.L("TAKIM ANTEN HATASI!", "TEAM ANTENNA FAULT!"),
                            burgFault ? new Color(0.28f, 0.94f, 0.80f) : new Color(0.96f, 0.38f, 0.32f), 1.35f);
                        AwardVolleyPoint(tealWon: burgFault, new Vector3(VolleyballRules.AntennaHalfWidth, 2.55f, 0f), VolleyballPointReason.AntennaFault);
                    }
                    else
                    {
                        _stats.OutFaults++;
                        SetCallout(
                            burgFault ? SportLoc.L("RAKİP SMACI AUT!", "RIVAL SPIKE OUT!") : SportLoc.L("TAKIM SMACI AUT!", "TEAM SPIKE OUT!"),
                            burgFault ? new Color(0.28f, 0.94f, 0.80f) : new Color(0.96f, 0.38f, 0.32f), 1.35f);
                        AwardVolleyPoint(tealWon: burgFault, new Vector3(Random.Range(-3.2f, 3.2f), 0.3f, burgFault ? (-HalfL - 0.9f) : (HalfL + 0.9f)), VolleyballPointReason.OutFault);
                    }
                    return;
                }

                // CHECK PLAYER DOUBLE-HAND NET ROOF BLOCK / SOFT BLOCK!
                if (_player != null && _targetTeam == 1 && _blockActiveTimer > 0f)
                {
                    float blockReachX = 1.65f * _careerJumpMul;
                    float blockGapX = Mathf.Abs(_playerLocalPos.x - ballPos.x);
                    if (blockGapX <= blockReachX && _playerLocalPos.z >= -2.95f)
                    {
                        if (blockGapX <= blockReachX * 0.68f)
                        {
                            // MONSTER ROOF BLOCK straight onto rival sand!
                            _stats.PlayerBlocks++;
                            _stats.TealBlocks++;
                            GameFeelAudio.PlayVolleyBlockThud();
                            GameFeelAudio.TriggerHitstop(0.048f);
                            _cameraRig?.AddShake(0.22f, 0.24f);
                            SetTrailColor(new Color(0.24f, 0.96f, 0.84f, 0.95f));
                            if (_ballTrail != null) _ballTrail.emitting = true;
                            SetCallout(SportLoc.L("DUVAR BLOK SAYISI!", "MONSTER ROOF BLOCK!"), new Color(0.24f, 0.96f, 0.84f), 1.65f);
                            AwardVolleyPoint(tealWon: true, new Vector3(ballPos.x, 0.35f, 1.35f), VolleyballPointReason.Block);
                            return;
                        }
                        else
                        {
                            // SOFT BLOCK DEFLECTION: slows ball & pops it high on Teal's side with 0 touches used!
                            _stats.SoftBlocks++;
                            GameFeelAudio.PlayVolleyBlockThud();
                            _targetTeam = 0;
                            _targetIdx = 1;
                            _teamTouches = 0; // Block touch does not count toward 3-touch limit
                            _playerHitQueued = false;
                            _playerEarlyBuffered = false;
                            _flightStart = new Vector3(_playerLocalPos.x, 2.55f, -0.15f);
                            _flightEnd = new Vector3(Mathf.Clamp(_playerLocalPos.x * 0.6f, -2.8f, 2.8f), 1.05f, -3.6f);
                            _flightDuration = 1.15f;
                            _flightElapsed = 0f;
                            _flightArc = 2.15f;
                            _flightIsServe = false;
                            _flightIsTip = false;
                            _flightByPlayer = false;
                            SetCallout(SportLoc.L("BLOK YUMUŞATMA · KONTRA ATAK!", "SOFT BLOCK · COUNTER ATTACK!"), new Color(0.32f, 0.94f, 0.86f), 1.1f);
                            MarkHudDirty();
                            return;
                        }
                    }
                }

                bool ambientPointOver = _player == null && _rallyCount >= 4 && Random.value < 0.42f;
                if (ambientPointOver)
                {
                    AwardVolleyPoint(_targetTeam == 0, ballPos, VolleyballPointReason.Ambient);
                    return;
                }

                int nextTargetTeam = 1 - _targetTeam;
                Vector3 oppFront = nextTargetTeam == 0 ? _teal[0].transform.localPosition : _burgundy[0].transform.localPosition;
                Vector3 oppBack = nextTargetTeam == 0
                    ? (_player != null ? _playerLocalPos : _teal[1].transform.localPosition)
                    : _burgundy[1].transform.localPosition;

                Vector3 atkEnd = VolleyballTacticalAI.ChooseAiAttackTarget(nextTargetTeam, in _difficulty, oppFront, oppBack, HalfW, HalfL, out bool aiTip);

                // SYMMETRIC TEAMMATE AI NET BLOCK: When Burgundy spikes and Teal[0] is at the net,
                // Teal[0] performs the exact same tier-scaled stuff block / soft-block deflection as Burgundy[0]!
                if (_player != null && _targetTeam == 1 && !aiTip && _teal != null && _teal.Length > 0 && _teal[0] != null)
                {
                    Vector3 t0Pos = _teal[0].transform.localPosition;
                    if (t0Pos.z >= -2.55f)
                    {
                        float netCrossX = Mathf.Lerp(ballPos.x, atkEnd.x, 0.34f);
                        float blockDist = Mathf.Abs(t0Pos.x - netCrossX);
                        if (blockDist < _difficulty.BlockerReachX)
                        {
                            VolleyballRules.ComputeBlockerRates(_rallyCount, aiAttackerIsReceiving, out float stuffChance, out float roofRatio, out float softChance);
                            if (blockDist < _difficulty.BlockerReachX * 0.58f && Random.value < stuffChance)
                            {
                                _teal[0].PlaySportAnim(SportAnimKind.VolleyballBlock, 0.62f);
                                GameFeelAudio.PlayVolleyBlockThud();
                                GameFeelAudio.SpawnBurst(transform.TransformPoint(new Vector3(netCrossX, 2.48f, -0.1f)), new Color(0.24f, 0.96f, 0.84f), count: 12, spread: 0.45f);
                                if (Random.value < roofRatio)
                                {
                                    _stats.TealBlocks++;
                                    SetCallout(SportLoc.L("TAKIM DUVAR BLOĞU!", "TEAMMATE ROOF BLOCK!"), new Color(0.24f, 0.96f, 0.84f), 1.4f);
                                    AwardVolleyPoint(tealWon: true, new Vector3(netCrossX, 0.35f, 1.35f), VolleyballPointReason.Block);
                                    return;
                                }
                                // Coverable block rebound onto Burgundy's side
                                _targetTeam = 1;
                                _targetIdx = 1;
                                _teamTouches = 0;
                                _flightStart = new Vector3(netCrossX, 2.45f, 0.0f);
                                _flightEnd = new Vector3(Mathf.Clamp(netCrossX + Random.Range(-1.4f, 1.4f), -3.2f, 3.2f), 1.0f, Random.Range(2.6f, 4.5f));
                                _flightDuration = 0.88f;
                                _flightElapsed = 0f;
                                _flightArc = 1.85f;
                                _flightSpeedKmh = 46f;
                                _flightIsServe = false;
                                _flightIsTip = false;
                                _flightByPlayer = false;
                                SetCallout(SportLoc.L("TAKIM BLOKLADI!", "TEAMMATE BLOCK REBOUND!"), new Color(0.28f, 0.94f, 0.84f), 1.1f);
                                MarkHudDirty();
                                return;
                            }
                            else if (blockDist < _difficulty.BlockerReachX * 0.82f && Random.value < softChance)
                            {
                                _stats.SoftBlocks++;
                                _teal[0].PlaySportAnim(SportAnimKind.VolleyballBlock, 0.56f);
                                GameFeelAudio.PlayVolleyBlockThud();
                                _targetTeam = 0;
                                _targetIdx = 1;
                                _teamTouches = 0;
                                _playerHitQueued = false;
                                _playerEarlyBuffered = false;
                                _flightStart = new Vector3(netCrossX, 2.52f, -0.12f);
                                _flightEnd = new Vector3(Mathf.Clamp(atkEnd.x * 0.65f, -3.0f, 3.0f), 1.05f, Random.Range(-5.2f, -3.6f));
                                _flightDuration = 0.96f;
                                _flightElapsed = 0f;
                                _flightArc = 2.25f;
                                _flightSpeedKmh = 48f;
                                _flightIsServe = false;
                                _flightIsTip = false;
                                _flightByPlayer = false;
                                SetCallout(SportLoc.L("BLOK YUMUŞATMA · KONTRA ATAK!", "SOFT BLOCK · COUNTER!"), new Color(0.32f, 0.94f, 0.86f), 1.05f);
                                MarkHudDirty();
                                return;
                            }
                        }
                    }
                }

                _targetTeam = nextTargetTeam;
                if (nextTargetTeam == 0 && _teal != null && _teal.Length >= 2 && _teal[0] != null)
                {
                    float d0 = Vector2.Distance(new Vector2(oppFront.x, oppFront.z), new Vector2(atkEnd.x, atkEnd.z));
                    float d1 = Vector2.Distance(new Vector2(oppBack.x, oppBack.z), new Vector2(atkEnd.x, atkEnd.z));
                    _targetIdx = (_player != null && _playerIdleTimer >= 1.8f) || d0 <= d1 + 0.35f ? 0 : 1;
                }
                else if (nextTargetTeam == 1 && _burgundy != null && _burgundy.Length >= 2 && _burgundy[0] != null && _burgundy[1] != null)
                {
                    float d0 = Vector2.Distance(new Vector2(oppFront.x, oppFront.z), new Vector2(atkEnd.x, atkEnd.z));
                    float d1 = Vector2.Distance(new Vector2(oppBack.x, oppBack.z), new Vector2(atkEnd.x, atkEnd.z));
                    _targetIdx = (aiTip && d0 < d1 + 0.5f) ? 0 : 1;
                }
                else
                {
                    _targetIdx = 1;
                }
                _teamTouches = 0; // Fresh 3-touch possession for receiving team
                _playerHitQueued = false;
                _playerEarlyBuffered = false;
                _flightStart = ballPos;
                _flightEnd = atkEnd;
                // Symmetric attack speed for both Burgundy and Teal AI attacks!
                _flightDuration = _player != null
                    ? Mathf.Max(0.70f, (aiTip ? 0.84f : 0.86f) / _difficulty.AiSpikeSpeedScale)
                    : 0.92f;
                _flightElapsed = 0f;
                _flightArc = aiTip ? 1.55f : 1.72f;
                _flightIsServe = false;
                _flightIsTip = aiTip;
                _flightByPlayer = false;
                _flightSpeedKmh = Mathf.Clamp((Vector3.Distance(_flightStart, _flightEnd) / _flightDuration) * 6.4f, 52f, 108f);
                SetTrailColor(_targetTeam == 1
                    ? new Color(0.24f, 0.92f, 0.84f, 0.82f)
                    : new Color(0.96f, 0.36f, 0.42f, 0.78f));
                if (_ballTrail != null) _ballTrail.emitting = true;
            }
        }

        private void RecordTeamError(int team, bool byPlayer)
        {
            if (team == 0)
            {
                _stats.TealErrors++;
                if (byPlayer) _stats.PlayerErrors++;
            }
            else
            {
                _stats.BurgundyErrors++;
            }
        }

        private void AwardVolleyPoint(bool tealWon, Vector3 burstPos, VolleyballPointReason reason)
        {
            _lastPointTeal = tealWon;
            int winnerTeam = tealWon ? 0 : 1;
            if (tealWon) _tealScore++; else _burgundyScore++;
            _stats.TotalRallies++;
            _stats.TotalRallyShots += Mathf.Max(1, _rallyCount);
            if (_servingTeam == 1)
            {
                _stats.TealSideOutAttempts++;
                if (tealWon) _stats.TealSideOutWins++;
            }
            else
            {
                _stats.BurgundySideOutAttempts++;
                if (!tealWon) _stats.BurgundySideOutWins++;
            }

            // Side-out rule: when the receiving team wins the rally, they gain serve AND rotate!
            if (winnerTeam != _servingTeam)
            {
                _servingTeam = winnerTeam;
                _stats.TotalRotations++;
                if (winnerTeam == 0)
                {
                    _tealRotation = VolleyballRules.AdvanceRotation(_tealRotation);
                    _tealServerIdx = 1 - _tealServerIdx;
                    _stats.TealRotations++;
                }
                else
                {
                    _burgundyRotation = VolleyballRules.AdvanceRotation(_burgundyRotation);
                    _burgundyServerIdx = 1 - _burgundyServerIdx;
                    _stats.BurgundyRotations++;
                }
            }

            _playerHitQueued = false;
            _playerEarlyBuffered = false;
            _playerInHitWindow = false;
            _isChargingServe = false;
            _teamTouches = 0;
            _phase = VolleyballMatchPhase.PointPause;
            if (_landingRing != null) _landingRing.gameObject.SetActive(false);
            if (_aimReticle != null) _aimReticle.gameObject.SetActive(false);

            ProceduralHumanoid[] winners = tealWon ? _teal : _burgundy;
            for (int i = 0; i < winners.Length; i++)
            {
                if (winners[i] != null && winners[i].gameObject.activeSelf)
                {
                    winners[i].PlaySportAnim(SportAnimKind.VictoryJump, 0.64f);
                }
            }

            bool setFinished = false;
            if (_player != null)
            {
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                if (tealWon)
                {
                    _player.Humanoid?.PlaySportAnim(SportAnimKind.VictoryJump, 0.72f);
                    GameFeelAudio.PlayCrowdCheer(bigCheer: _rallyCount >= 3);
                    GameFeelAudio.PlayCoinChime();
                }

                // Check official Rally Scoring Set Win (25 win-by-2, or 15 win-by-2 in deciding set)
                bool tealWonSet = VolleyballRules.IsSetWon(_tealScore, _burgundyScore, _currentSet, _bestOfSets);
                bool burgundyWonSet = VolleyballRules.IsSetWon(_burgundyScore, _tealScore, _currentSet, _bestOfSets);

                if (tealWonSet || burgundyWonSet)
                {
                    setFinished = true;
                    _stats.RecordSetScore(_currentSet - 1, _tealScore, _burgundyScore);
                    if (tealWonSet) _tealSetsWon++; else _burgundySetsWon++;
                    _stats.TealSetsWon = _tealSetsWon;
                    _stats.BurgundySetsWon = _burgundySetsWon;

                    bool matchDone = VolleyballRules.IsMatchWon(_tealSetsWon, _bestOfSets)
                                  || VolleyballRules.IsMatchWon(_burgundySetsWon, _bestOfSets);

                    if (matchDone)
                    {
                        _matchOver = true;
                        _phase = VolleyballMatchPhase.MatchOver;
                        _playerWonMatch = _tealSetsWon > _burgundySetsWon;
                        GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);
                        if (_playerWonMatch)
                        {
                            GameFeelAudio.PlayMilestoneFanfare();
                        }

                        // Strictly single career payout & XP via SportsCareerSimulation!
                        if (!_careerRecorded)
                        {
                            _careerRecorded = true;
                            SportsCareerSimulation.RecordVolleyballMatchResult(ref _stats);
                            SportMatchEvents.NotifyMatchFinished("sport_volleyball", _playerWonMatch);
                        }
                    }
                    else
                    {
                        // Advance to next set
                        _currentSet++;
                        _tealScore = 0;
                        _burgundyScore = 0;
                        _servingTeam = (_currentSet % 2 == 1) ? 0 : 1;
                        _phase = VolleyballMatchPhase.SetBreak;
                        GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);
                        int nextTarget = CurrentSetTargetPoints;
                        SetCallout(
                            tealWonSet
                                ? SportLoc.L($"SET SENİN! ({_tealSetsWon}-{_burgundySetsWon}) · Set {_currentSet} ({nextTarget} Sayı)", $"SET WON! ({_tealSetsWon}-{_burgundySetsWon}) · Set {_currentSet} (to {nextTarget})")
                                : SportLoc.L($"Bordo Seti Aldı ({_tealSetsWon}-{_burgundySetsWon}) · Set {_currentSet} ({nextTarget} Sayı)", $"Burgundy Takes Set ({_tealSetsWon}-{_burgundySetsWon}) · Set {_currentSet} (to {nextTarget})"),
                            tealWonSet ? new Color(1.0f, 0.86f, 0.24f) : new Color(0.96f, 0.44f, 0.36f),
                            1.8f);
                    }
                }
                MarkHudDirty();
            }
            else
            {
                // Ambient background match resets cleanly at 25
                if (_tealScore >= 25 || _burgundyScore >= 25)
                {
                    _tealScore = 0;
                    _burgundyScore = 0;
                }
            }

            UpdateScoreboard();

            if (_player != null || IsPlayerNear(24f))
            {
                Vector3 impactWorld = transform.TransformPoint(burstPos + Vector3.up * 0.4f);
                SportsArenaAtmosphere.SpawnSandSplash(transform.TransformPoint(burstPos), heavy: true);
                SportsArenaAtmosphere.CelebrateEvent(transform.position, "volleyball", tealWon, bigPlay: _rallyCount >= 3 || _matchOver || setFinished);
                GameFeelAudio.SpawnBurst(
                    impactWorld,
                    tealWon ? new Color(0.18f, 0.88f, 0.78f) : new Color(0.78f, 0.22f, 0.34f),
                    count: 16, spread: 0.60f);
            }

            _pauseTimer = _matchOver ? 0.85f : (setFinished ? 1.05f : 0.55f);
        }

        private ProceduralHumanoid _reaching;

        /// <summary>Brings the hands to where the ball will be met. Looks only: the ball and its timing never depend on it.</summary>
        private void LeadHandsToBall(ProceduralHumanoid hitter, float remaining)
        {
            if (_reaching != null && _reaching != hitter) _reaching.ReleaseHands(0.2f);
            _reaching = hitter;
            if (hitter == null) return;
            float w = Mathf.SmoothStep(0f, 1f, 1f - remaining / 0.2f);
            Vector3 ball = transform.TransformPoint(_flightEnd), up = Vector3.up, right = hitter.transform.right, fwd = hitter.transform.forward;
            if (_teamTouches >= 2)
                hitter.SetDualHandAction(true, Vector3.zero, ball - fwd * 0.10f + up * 0.05f, 0f, w);                                      // spike: one palm behind the ball
            else if (_flightEnd.y > 1.5f)
                hitter.SetDualHandAction(true, ball - right * 0.10f - up * 0.06f, ball + right * 0.10f - up * 0.06f, w, w, -4f * w, -22f * w);    // set: ball between the fingers
            else
                hitter.SetDualHandAction(true, ball - right * 0.05f - up * 0.13f, ball + right * 0.05f - up * 0.13f, w, w);                // dig: both arms under it
        }

        private void UpdateBallAndShadow(Vector3 ballPos, float dt)
        {
            _ball.localPosition = ballPos;
            if (dt > 0f) _ball.Rotate(Vector3.right * (dt * 210f), Space.World);
            if (_ballShadow != null)
            {
                _ballShadow.localPosition = new Vector3(ballPos.x, 0.024f, ballPos.z);
                float s = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(ballPos.y / 4.5f));
                _ballShadow.localScale = Vector3.one * s;
            }
        }

        private void MoveVolleyPlayer(ProceduralHumanoid hum, Vector3 localTarget, float maxSpeed, float dt, float netDirZ)
        {
            localTarget.x = Mathf.Clamp(localTarget.x, -HalfW + 0.5f, HalfW - 0.5f);
            localTarget.z = Mathf.Clamp(localTarget.z, -HalfL + 0.6f, HalfL - 0.6f);
            Vector3 pos = hum.SteerCourtMove(hum.transform.localPosition, localTarget, maxSpeed, 4.6f, dt,
                out float spd, out Vector3 moveDir);
            Vector3 wDir = hum.transform.forward;
            if (spd > 0.01f)
            {
                hum.transform.localPosition = pos;
                wDir = transform.TransformDirection(moveDir);
            }

            Quaternion faceNet = Quaternion.LookRotation(new Vector3(0f, 0f, netDirZ), Vector3.up);
            hum.transform.localRotation = Quaternion.Slerp(hum.transform.localRotation, faceNet, 1f - Mathf.Exp(-9f * dt));
            hum.SetLocomotion(spd, true, 0f, wDir, sampleGround: false);
            if (_ball != null) hum.SetLookAtPoint(true, _ball.position);
        }

        private void IdleTeam(ProceduralHumanoid[] team)
        {
            for (int i = 0; i < team.Length; i++)
            {
                if (team[i] != null && team[i].gameObject.activeSelf)
                {
                    team[i].SportCourtVelocity = Vector3.zero;
                    team[i].SetLocomotion(0f, true, 0f, team[i].transform.forward, sampleGround: false);
                }
            }
        }

        private void UpdateScoreboard()
        {
            if (_scoreboard != null)
            {
                _scoreboard.text = SportLoc.L(
                    $"HAMİDİYE VOLEYBOL · SET {_currentSet}\nTURKUAZ {_tealSetsWon}({_tealScore}) - ({_burgundyScore}){_burgundySetsWon} BORDO",
                    $"HAMIDIYE VOLLEYBALL · SET {_currentSet}\nTEAL {_tealSetsWon}({_tealScore}) - ({_burgundyScore}){_burgundySetsWon} BURGUNDY");
            }
        }

        private void PlayHit(float vol, bool alwaysHear = false)
        {
            if (_audio == null || _hitClip == null) return;
            if (!alwaysHear && _player == null && !IsPlayerNear(22f)) return;
            _audio.pitch = Random.Range(0.94f, 1.08f);
            _audio.PlayOneShot(_hitClip, vol);
        }

        private bool IsPlayerNear(float range)
        {
            if (PlayerModeController.Instance == null) return false;
            return (PlayerModeController.Instance.ActiveWorldPosition - transform.position).sqrMagnitude <= range * range;
        }
    }
}
