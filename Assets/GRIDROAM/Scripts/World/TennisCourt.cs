using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Realistic 1v1 Clay Court Tennis Match (Gürsu Sk. Kortu):
    /// - Official ITF scoring via TennisScoringEngine: 0-15-30-40, Deuce/Advantage, Games, Sets &amp; 7-pt Tie-Break at 6-6
    /// - 1st &amp; 2nd Serve with Double Faults, Deuce/Ad court side alternation, and alternating service games
    /// - 5 Shot Types + Volley (Flat, Topspin, Slice, Drop Shot, Lob, Net Volley) with timing windows &amp; spin bounce physics
    /// - AI Opponent Archetypes (Baseliner vs Serve-and-Volley) across 5 League/Cup Tiers
    /// - Rally Stamina &amp; Fatigue affecting movement speed, timing sweet-spot, and unforced error risk
    /// - Full Match Stats (Aces, Double Faults, Winners, Unforced Errors, 1st Serve %, Peak km/h) &amp; single Career payout
    /// </summary>
    public sealed class TennisCourt : MonoBehaviour
    {
        internal const float HalfWidth = 4.12f;
        internal const float HalfLength = 11.88f;
        internal const float LineHeight = 0.003f;
        internal const float PlayerBaseline = -11f;
        internal const float BallRadius = 0.034f;
        private const float CourtSurface = 0.002f;
        private const float BallFloor = CourtSurface + BallRadius;
        private const float Gravity = 9.81f;
        private const float ContactHeight = 0.95f;
        private const float ContactSide = 0.65f;
        private const float ContactForward = 0.28f;
        private const float ContactWindow = 0.82f;
        private const float ServeTime = 0.56f;
        private const float ServeRelease = 0.12f;
        private const float AmbientActiveRangeSq = 78f * 78f;
        private const float HudMinInterval = 0.25f;

        private enum Phase { Serve, Serving, OpponentServe, ToOpponent, ToPlayer, FaultPause, Point, MatchOver }

        private struct Flight
        {
            private const float AfterBounceDuration = 0.54f;

            public Vector3 Start, End;
            public float FirstLeg;
            public float ExtraArc;
            public float BounceSpeedFraction;
            public float BounceHeightMul;

            public float Duration => FirstLeg + AfterBounceDuration;

            private float SafeBounceFrac => BounceSpeedFraction > 0.1f ? BounceSpeedFraction : 0.64f;
            private float SafeHeightMul => BounceHeightMul > 0.1f ? BounceHeightMul : 1.0f;

            private float BounceVerticalSpeed =>
                (((End.y - BallFloor) / AfterBounceDuration) + 0.5f * Gravity * AfterBounceDuration) * SafeHeightMul;

            public float SecondBounceTime => FirstLeg + 2f * BounceVerticalSpeed / Gravity;

            public Vector3 PositionAt(float time)
            {
                float bFrac = SafeBounceFrac;
                Vector3 incoming = (End - Start) / (FirstLeg + AfterBounceDuration * bFrac);
                incoming.y = 0f;
                Vector3 bounce = Start + incoming * FirstLeg;
                bounce.y = BallFloor;

                if (time <= FirstLeg)
                {
                    Vector3 p = Projectile(Start, bounce, time, FirstLeg);
                    if (ExtraArc > 0.01f)
                    {
                        float u = Mathf.Clamp01(time / Mathf.Max(0.05f, FirstLeg));
                        p.y += 4f * ExtraArc * u * (1f - u);
                    }
                    return p;
                }

                Vector3 outgoing = incoming * bFrac;
                float afterBounce = time - FirstLeg;
                float airTime = SecondBounceTime - FirstLeg;
                float inAir = Mathf.Min(afterBounce, airTime);
                Vector3 point = bounce + outgoing * inAir;
                point.y += inAir * (BounceVerticalSpeed - 0.5f * Gravity * inAir);

                if (afterBounce > airTime)
                {
                    float looseTime = afterBounce - airTime;
                    point += outgoing * (0.43f * (1f - Mathf.Exp(-2.2f * looseTime)) / 2.2f);
                    point.y = BallFloor + Mathf.Max(0f, looseTime * (BounceVerticalSpeed * 0.25f - 0.5f * Gravity * looseTime));
                }
                return point;
            }
        }

        private Transform _ball;
        private Transform _ballShadow;
        private TextMesh _courtScoreboard;
        private ProceduralHumanoid _opponent;
        private ProceduralHumanoid _ambientPlayer;
        private Transform _opponentRacket;
        private Transform _playerRacket;
        private Transform _readyMarker;
        private Renderer _readyMarkerRenderer;
        private MaterialPropertyBlock _markerProps;
        private AudioSource _ballSound;
        private AudioClip _hitSound;
        private AudioClip _bounceSound;
        private PlayerFootController _player;
        private ThirdPersonCameraRig _cameraRig;
        private Camera _cachedMainCam;

        // Visual helpers (runtime trail + glowing opponent court aim target)
        private TrailRenderer _ballTrail;
        private Material _ballTrailMat;
        private Transform _aimReticle;
        private Material _aimReticleMat;
        private Material _aimReticleCoreMat;

        // Scoring, difficulty & stats
        private readonly TennisScoringEngine _scoring = new TennisScoringEngine();
        private TennisDifficultyProfile _difficulty;
        private TennisMatchStats _stats;
        private int _configuredSetsToWin = 1;
        private int _configuredGamesPerSet = 6;
        private bool _careerRecorded;

        // Career multipliers cached at match start (zero Update lookups)
        private float _careerSpeedMul = 1f;
        private float _careerPowerMul = 1f;
        private float _careerTechBonus;
        private float _careerStaminaRegenMul = 1f;
        private float _careerStaminaDrainMul = 1f;

        private Phase _phase;
        private Flight _flight;
        private Vector3 _serveStart;
        private Vector3 _serveContact;
        private float _elapsed;
        private float _looseBallTime;
        private float _queuedAim;
        private float _queuedDepthAim;
        private int _returns;
        private int _ambientMaxReturns = 5;
        private bool _ready;
        private bool _returnQueued;
        private bool _earlyBufferQueued;
        private TennisTimingQuality _queuedTiming = TennisTimingQuality.Good;
        private bool _lastShotWasPerfect;
        private bool _opponentSwinging;
        private bool _ambientSwinging;
        private bool _opponentAtNet;
        private bool _lastPointWon;
        private Vector3 _beginPosition;
        private Quaternion _beginRotation;

        // Player state
        private int _leagueTier;
        private float _playerZ = PlayerBaseline;
        private float _opponentZ = -PlayerBaseline;
        private float _stamina = 100f;
        private bool _isChargingServe;
        private float _serveCharge;
        private float _activeServeCharge;
        private bool _isChargingSecondary;
        private float _secondaryCharge;
        private TennisShotKind _queuedShotKind = TennisShotKind.Flat;
        private TennisShotKind _lastShotKind = TennisShotKind.Flat;
        private float _lastShotKmh;
        private string _calloutText;
        private Color _calloutColor = new Color(1.0f, 0.85f, 0.22f);
        private float _calloutTimer;

        // HUD throttling cache (no per-frame string allocations)
        private float _hudCooldown;
        private string _cachedHudText = string.Empty;
        private int _cachedHudRev = -1;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private bool IsAmbientMatch => _player == null && _ambientPlayer != null;

        // --- Preserved public contract ---
        public Vector3 ReturnPosition => _beginPosition;
        public Quaternion ReturnRotation => _beginRotation;
        public int HudRevision { get; private set; }
        public bool HasSecondaryAction => _player != null && _phase != Phase.MatchOver && _phase != Phase.Point && _phase != Phase.FaultPause && _phase != Phase.Serve && _phase != Phase.Serving && _phase != Phase.OpponentServe;
        public bool AcceptsHit => _player != null && (_phase == Phase.Serve || _ready || _phase == Phase.MatchOver || _phase == Phase.ToPlayer);

        // --- Public inspection & control API for Career UI and Bot Playtest ---
        public bool IsPlaying => _player != null;
        public bool IsMatchOver => _scoring.IsMatchOver;
        public bool PlayerWonMatch => _scoring.PlayerWonMatch;
        public bool IsPlayerServePhase => _phase == Phase.Serve;
        public bool IsBallToPlayer => _phase == Phase.ToPlayer;
        public float PlayerStamina => _stamina;
        public TennisScoringEngine Scoring => _scoring;
        public TennisDifficultyProfile CurrentDifficulty => _difficulty;
        public TennisMatchStats GetMatchStats() => _stats;

        public void SetMatchFormat(int setsToWin, int gamesPerSet)
        {
            _configuredSetsToWin = Mathf.Clamp(setsToWin, 1, 3);
            _configuredGamesPerSet = Mathf.Clamp(gamesPerSet, 1, 6);
            if (_player != null)
            {
                _scoring.Reset(_configuredSetsToWin, _configuredGamesPerSet, playerServesFirst: true);
                _stats = new TennisMatchStats
                {
                    SetsToWin = _configuredSetsToWin,
                    GamesPerSet = _configuredGamesPerSet,
                    DifficultyTier = _difficulty.Tier
                };
                _careerRecorded = false;
                ResetPoint(newGame: true);
                UpdateCourtScoreboard();
                MarkHudDirty();
            }
        }

        /// <summary>Official short-format Match Tie-Break (first to 7 or 10 points, win by 2).</summary>
        public void SetTieBreakShortFormat(int targetPoints = 7)
        {
            _configuredSetsToWin = 1;
            _configuredGamesPerSet = 1;
            if (_player != null)
            {
                _scoring.ResetAsTieBreakMatch(targetPoints, playerServesFirst: true);
                _stats = new TennisMatchStats
                {
                    SetsToWin = 1,
                    GamesPerSet = 1,
                    DifficultyTier = _difficulty.Tier,
                    TieBreaksPlayed = 1
                };
                _careerRecorded = false;
                ResetPoint(newGame: true);
                UpdateCourtScoreboard();
                MarkHudDirty();
            }
        }

        private void OnDestroy()
        {
            if (_ballTrailMat != null) Destroy(_ballTrailMat);
            if (_aimReticleMat != null) Destroy(_aimReticleMat);
            if (_aimReticleCoreMat != null) Destroy(_aimReticleCoreMat);
        }

        public void Configure(
            Transform ball,
            Transform ballShadow,
            ProceduralHumanoid opponent,
            Transform opponentRacket,
            Transform playerRacket,
            Transform readyMarker,
            AudioSource ballSound,
            AudioClip hitSound,
            AudioClip bounceSound,
            ProceduralHumanoid ambientPlayer = null,
            TextMesh courtScoreboard = null)
        {
            _ball = ball;
            _ballShadow = ballShadow;
            _courtScoreboard = courtScoreboard;
            _opponent = opponent;
            _opponentRacket = opponentRacket;
            _playerRacket = playerRacket;
            _readyMarker = readyMarker;
            _readyMarkerRenderer = readyMarker != null ? readyMarker.GetComponentInChildren<Renderer>(true) : null;
            _markerProps = new MaterialPropertyBlock();
            _ballSound = ballSound;
            _hitSound = hitSound;
            _bounceSound = bounceSound;
            _ambientPlayer = ambientPlayer;
            _difficulty = TennisDifficultyProfile.GetProfile(0);
            _scoring.Reset(1, 6, true);
            UpdateCourtScoreboard();

            if (_ambientPlayer != null)
            {
                StartAmbientMatch();
            }
            else
            {
                ResetVisuals();
                enabled = false;
            }
        }

        private void EnsureVisualHelpers()
        {
            if (_ball != null && _ballTrail == null)
            {
                _ballTrail = _ball.gameObject.GetComponent<TrailRenderer>();
                if (_ballTrail == null) _ballTrail = _ball.gameObject.AddComponent<TrailRenderer>();
                _ballTrail.time = 0.28f;
                _ballTrail.minVertexDistance = 0.08f;
                _ballTrail.startWidth = 0.14f;
                _ballTrail.endWidth = 0.02f;
                _ballTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ballTrail.receiveShadows = false;
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    _ballTrailMat = new Material(sh);
                    _ballTrail.sharedMaterial = _ballTrailMat;
                }
                SetTrailColor(new Color(0.95f, 0.96f, 0.30f, 0.85f));
                _ballTrail.emitting = false;
            }

            if (_aimReticle == null)
            {
                GameObject aimRoot = new GameObject("Tennis_OpponentAimReticle");
                aimRoot.transform.SetParent(transform, false);

                GameObject outer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                outer.name = "OuterTarget";
                Destroy(outer.GetComponent<Collider>());
                outer.transform.SetParent(aimRoot.transform, false);
                outer.transform.localScale = new Vector3(1.45f, 0.022f, 1.45f);

                GameObject inner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                inner.name = "InnerBullseye";
                Destroy(inner.GetComponent<Collider>());
                inner.transform.SetParent(aimRoot.transform, false);
                inner.transform.localPosition = new Vector3(0f, 0.018f, 0f);
                inner.transform.localScale = new Vector3(0.62f, 0.022f, 0.62f);

                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (unlit != null)
                {
                    _aimReticleMat = new Material(unlit);
                    _aimReticleMat.color = new Color(0.98f, 0.24f, 0.12f, 1f);
                    if (_aimReticleMat.HasProperty(BaseColorId)) _aimReticleMat.SetColor(BaseColorId, new Color(0.98f, 0.24f, 0.12f, 1f));
                    MeshRenderer mrOut = outer.GetComponent<MeshRenderer>();
                    if (mrOut != null) { mrOut.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mrOut.sharedMaterial = _aimReticleMat; }

                    _aimReticleCoreMat = new Material(unlit);
                    _aimReticleCoreMat.color = new Color(1.0f, 0.88f, 0.20f, 1f);
                    if (_aimReticleCoreMat.HasProperty(BaseColorId)) _aimReticleCoreMat.SetColor(BaseColorId, new Color(1.0f, 0.88f, 0.20f, 1f));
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

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        private static string L(string tr, string en) => IsEn ? en : tr;

        private string GetLeagueLabel() => IsEn ? _difficulty.TierLabelEn : _difficulty.TierLabelTr;

        private void MarkHudDirty()
        {
            HudRevision++;
            _hudCooldown = HudMinInterval;
        }

        private void SetCallout(string text, Color color, float duration)
        {
            _calloutText = text;
            _calloutColor = color;
            _calloutTimer = duration;
            MarkHudDirty();
        }

        private void RefreshCareerMultipliers()
        {
            _careerSpeedMul = SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Tennis);
            _careerPowerMul = SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Tennis);
            _careerTechBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Tennis);
            _careerStaminaRegenMul = SportsCareerSimulation.GetStaminaRegenMultiplier();
            _careerStaminaDrainMul = SportsCareerSimulation.GetStaminaDrainMultiplier();
        }

        private void StartNewMatchInternal()
        {
            RefreshCareerMultipliers();
            int tier = SportsCareerSimulation.GetTennisDifficultyTier();
            _difficulty = TennisDifficultyProfile.GetProfile(tier);
            _leagueTier = SaveManager.Instance != null ? Mathf.Clamp(SaveManager.Instance.Data.tennisLeagueTier, 0, 2) : 0;

            _scoring.Reset(_configuredSetsToWin, _configuredGamesPerSet, playerServesFirst: true, tieBreakTarget: 7);
            _stats = new TennisMatchStats
            {
                SetsToWin = _configuredSetsToWin,
                GamesPerSet = _configuredGamesPerSet,
                DifficultyTier = _difficulty.Tier
            };
            _careerRecorded = false;
            _stamina = 100f;
            _lastShotWasPerfect = false;
            _isChargingServe = false;
            _isChargingSecondary = false;
            _opponentAtNet = false;

            ResetPoint(newGame: true);
            UpdateCourtScoreboard();
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
            string oppName = IsEn ? _difficulty.OpponentNameEn : _difficulty.OpponentNameTr;
            SetCallout(
                L($"{GetLeagueLabel()} · Rakip: {oppName}", $"{GetLeagueLabel()} · vs {oppName}"),
                new Color(0.28f, 0.94f, 0.80f), 1.8f);
        }

        public void Begin(PlayerFootController player)
        {
            EnsureVisualHelpers();
            _player = player;
            _beginPosition = player.transform.position;
            _beginRotation = player.transform.rotation;

            if (_ambientPlayer != null)
            {
                _ambientPlayer.SetLookAtPoint(false, Vector3.zero);
                _ambientPlayer.SetTennisLeftHand(null);
                _ambientPlayer.SetTennisRacket(null);
                _ambientPlayer.gameObject.SetActive(false);
            }

            if (_ball != null) _ball.localScale = Vector3.one * 1.85f;
            player.SetSeatedState(true);
            _playerRacket.SetParent(transform, false);
            _playerRacket.gameObject.SetActive(player.Humanoid != null);
            player.Humanoid?.SetTennisRacket(_playerRacket);
            _opponent.gameObject.SetActive(true);
            _opponent.SetTennisRacket(_opponentRacket);
            if (player.Humanoid != null) player.Humanoid.SportLocomotion = true;
            _opponent.SportLocomotion = true;
            _opponent.AlwaysFullRatePose = true;

            _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(true, distance: 7.9f, pitch: 25f, fov: 61f, lockYaw: transform.eulerAngles.y);
            }

            StartNewMatchInternal();
            enabled = true;
        }

        public void End()
        {
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(false);
                _cameraRig = null;
            }

            if (_ball != null) _ball.localScale = Vector3.one;
            if (_ballTrail != null) _ballTrail.emitting = false;
            if (_aimReticle != null) _aimReticle.gameObject.SetActive(false);
            if (_readyMarker != null)
            {
                _readyMarker.localScale = Vector3.one;
                _readyMarker.gameObject.SetActive(false);
            }

            if (_player != null)
            {
                _player.Humanoid?.SetLookAtPoint(false, Vector3.zero);
                _player.Humanoid?.SetTennisLeftHand(null);
                _player.Humanoid?.SetTennisRacket(null);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
                if (_player.Humanoid != null) _player.Humanoid.SportLocomotion = false;
                _player.SetSeatedState(false);
            }
            if (_opponent != null)
            {
                _opponent.AlwaysFullRatePose = false;
            }
            _player = null;
            _isChargingServe = false;
            _isChargingSecondary = false;

            if (_ambientPlayer != null)
            {
                StartAmbientMatch();
            }
            else
            {
                _opponent.SetTennisRacket(null);
                ResetVisuals();
                enabled = false;
            }
        }

        private void StartAmbientMatch()
        {
            if (_ball != null) _ball.localScale = Vector3.one;
            if (_ballTrail != null) _ballTrail.emitting = false;
            if (_aimReticle != null) _aimReticle.gameObject.SetActive(false);
            _readyMarker.gameObject.SetActive(false);
            _ready = false;
            _earlyBufferQueued = false;
            _ambientPlayer.gameObject.SetActive(true);
            _opponent.gameObject.SetActive(true);
            _ambientPlayer.SportLocomotion = true;
            _ambientPlayer.AlwaysFullRatePose = false;
            _opponent.SportLocomotion = true;
            _opponent.AlwaysFullRatePose = false;
            _playerRacket.SetParent(transform, false);
            _playerRacket.gameObject.SetActive(true);
            _ambientPlayer.SetTennisRacket(_playerRacket);
            _opponent.SetTennisRacket(_opponentRacket);
            ResetAmbientPoint();
            enabled = true;
        }

        private void ResetVisuals()
        {
            SetBallVisible(false);
            if (_opponent != null) _opponent.gameObject.SetActive(false);
            if (_ambientPlayer != null) _ambientPlayer.gameObject.SetActive(false);
            if (_readyMarker != null) _readyMarker.gameObject.SetActive(false);
            if (_aimReticle != null) _aimReticle.gameObject.SetActive(false);
            _playerRacket.gameObject.SetActive(false);
            _playerRacket.SetParent(transform, false);
        }

        private string FormatTennisScore()
        {
            string setStr = _scoring.SetsToWin > 1
                ? $"S {_scoring.PlayerSets}-{_scoring.OpponentSets} · "
                : string.Empty;
            string gameStr = $"G {_scoring.PlayerGames}-{_scoring.OpponentGames}";
            string ptStr = _scoring.FormatPointScore(IsEn);
            string srvMark = _scoring.PlayerServes
                ? (_scoring.IsSecondServe ? L(" · 🎾 2.Servis", " · 🎾 2nd Srv") : L(" · 🎾 Servis Sen", " · 🎾 Your Srv"))
                : (_scoring.IsSecondServe ? L(" · Rakip 2.Srv", " · Rival 2nd") : L(" · Rakip Srv", " · Rival Srv"));
            return $"{setStr}{gameStr} ({ptStr}){srvMark}";
        }

        public string HudText()
        {
            if (_cachedHudRev == HudRevision && !string.IsNullOrEmpty(_cachedHudText))
            {
                return _cachedHudText;
            }

            string title = LocalizationService.Tr("sports.tennis.title", L("Tenis Kortu", "Tennis Court"));
            string rallyInfo = _returns > 0 ? L($" · Ralli {_returns}", $" · Rally {_returns}") : string.Empty;
            string status;

            if (_phase == Phase.MatchOver)
            {
                status = _scoring.PlayerWonMatch
                    ? L($"MAÇ SENİN! ({_stats.PlayerAces} Ace · {_stats.PlayerWinners} Winner · {_stats.PlayerUnforcedErrors} Hata · +{_stats.CareerPayoutTl} ₺) — Tekrar için Vur",
                        $"MATCH WON! ({_stats.PlayerAces} Ace · {_stats.PlayerWinners} Win · {_stats.PlayerUnforcedErrors} UE · +{_stats.CareerPayoutTl} ₺) — Tap Hit to Rematch")
                    : L($"Maç Bitti ({_stats.PlayerWinners} Winner · +{_stats.CareerPayoutTl} ₺) — Rövanş için Vur!",
                        $"Match Over ({_stats.PlayerWinners} Winners · +{_stats.CareerPayoutTl} ₺) — Tap Hit for Rematch!");
            }
            else if (_phase == Phase.FaultPause)
            {
                status = L("1. SERVİS HATASI · 2. Servis hazırlanıyor (daha kontrollü vur!)",
                           "1ST SERVE FAULT · Preparing 2nd Serve (play it safe!)");
            }
            else if (_phase == Phase.Point)
            {
                status = _lastPointWon
                    ? L("SAYI SENİN! Yeni sayı hazırlanıyor...", "POINT WON! Preparing next point...")
                    : L("Rakip sayı aldı · Odaklan!", "Opponent scored · Stay focused!");
            }
            else if (_phase == Phase.OpponentServe)
            {
                status = _scoring.IsSecondServe
                    ? L("Rakip 2. Servis atıyor · Karşılamaya hazırlan!", "Opponent 2nd Serve · Get ready to return!")
                    : L("Rakip servis atıyor · Pozisyon al!", "Opponent serving · Hold ready stance!");
            }
            else if (_isChargingServe)
            {
                status = _scoring.IsSecondServe
                    ? L("2. SERVİS · Çift hata yapma, altın/yeşil bölgede bırak!",
                        "2ND SERVE · Avoid Double Fault, release in safe/gold zone!")
                    : L("1. SERVİS · Altın bölgede bırak -> 185+ km/s ACE!",
                        "1ST SERVE · Release in GOLD zone -> 185+ km/h ACE!");
            }
            else if (_phase == Phase.Serve)
            {
                status = _scoring.IsSecondServe
                    ? L("2. SERVİS (Basılı Tut) · Kontrollü köşeye at!", "2ND SERVE (Hold) · Aim safely into the box!")
                    : L("1. SERVİS (Basılı Tut) · Yön tuşuyla köşe seç!", "1ST SERVE (Hold) · Aim corners with joystick!");
            }
            else if (_isChargingSecondary)
            {
                status = L("Kısa: Drop / Geri+Kısa: Slice · Basılı tut: Taktik Lob!",
                           "Tap: Drop / Back+Tap: Slice · Hold: Tactical Lob!");
            }
            else if (_phase == Phase.ToPlayer)
            {
                bool atNet = _playerZ > -5.5f;
                if (_returnQueued)
                {
                    status = _queuedTiming == TennisTimingQuality.Perfect
                        ? L("MÜKEMMEL ZAMANLAMA KİLİTLENDİ!", "PERFECT TIMING LOCKED!")
                        : L("Vuruş hazır · Yön tuşuyla açı ver!", "Shot ready · Angle with joystick!");
                }
                else if (atNet)
                {
                    status = L("FİLE ÖNÜNDESİN! Vur: File Volesi · İkinci Tuş: Drop / Lob!",
                               "AT THE NET! Hit: Net Volley · Secondary: Drop / Lob!");
                }
                else if (_ready)
                {
                    status = L("ŞİMDİ VUR! (Vur: Flat/Topspin · 2.Tuş: Slice/Drop/Lob)",
                               "HIT NOW! (Hit: Flat/Topspin · Secondary: Slice/Drop/Lob)");
                }
                else
                {
                    status = L("Topa yaklaş · İleri: Topspin/Vole · Geri+2.Tuş: Slice!",
                               "Move to ball · Fwd: Topspin/Volley · Back+2nd: Slice!");
                }
            }
            else
            {
                status = _opponentAtNet
                    ? L("Rakip FİLEYE ÇIKTI! Üstünden LOB veya köşe geçişi dene!",
                        "Rival RUSHED NET! Try a LOB or passing shot!")
                    : L("Top rakipte · Merkezde pozisyon al veya fileye çık!",
                        "Opponent's ball · Hold center or rush the net!");
            }

            _cachedHudText = $"{title} [{GetLeagueLabel()}]  ·  {FormatTennisScore()}{rallyInfo}\n{status}";
            _cachedHudRev = HudRevision;
            return _cachedHudText;
        }

        public string PrimaryButtonLabel()
        {
            if (_phase == Phase.MatchOver) return LocalizationService.Tr("sports.btn.rematch", L("Tekrar", "Rematch"));
            if (_isChargingServe) return L("BIRAK!", "RELEASE!");
            if (_phase == Phase.Serve) return _scoring.IsSecondServe ? L("2. Servis", "2nd Serve") : L("1. Servis", "1st Serve");
            if (_phase == Phase.ToPlayer && _playerZ > -5.5f) return L("Vole!", "Volley!");
            if (_phase == Phase.ToPlayer && _ready) return L("TOPSPİN!", "TOPSPIN!");
            return L("Vur", "Hit");
        }

        public string SecondaryButtonLabel()
        {
            if (_isChargingSecondary) return _secondaryCharge >= 0.42f ? "LOB!" : L("Drop / Slice", "Drop / Slice");
            return L("Slice / Drop / Lob", "Slice / Drop / Lob");
        }

        public SportHudMeterState GetHudMeterState()
        {
            var state = new SportHudMeterState
            {
                ShowStaminaBar = _player != null && _phase != Phase.MatchOver,
                StaminaFill01 = Mathf.Clamp01(_stamina / 100f),
                CalloutBadge = _calloutTimer > 0f ? _calloutText : null,
                CalloutColor = _calloutColor
            };

            if (_isChargingServe)
            {
                bool second = _scoring.IsSecondServe;
                float sweetMin = Mathf.Max(0.36f, (second ? 0.40f : 0.50f) - _careerTechBonus * 0.25f);
                float sweetMax = Mathf.Min(0.92f, (second ? 0.86f : 0.88f) + _careerTechBonus * 0.16f);
                float faultLine = second ? 0.96f : 0.93f;
                bool sweet = _serveCharge >= sweetMin && _serveCharge <= sweetMax;
                bool over = _serveCharge > faultLine;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = _serveCharge;
                state.PrimaryColor = over
                    ? new Color(0.96f, 0.30f, 0.24f)
                    : (sweet ? new Color(1.0f, 0.84f, 0.20f) : new Color(0.24f, 0.92f, 0.78f));
                state.PrimaryLabel = over
                    ? (second ? L("ÇİFT HATA RİSKİ!", "DOUBLE FAULT RISK!") : L("FİLE HATASI RİSKİ!", "NET FAULT RISK!"))
                    : (sweet ? L("ALTIN SERVİS!", "GOLDEN SERVE!") : (second ? L("2. SERVİS GÜCÜ", "2ND SERVE POWER") : L("1. SERVİS GÜCÜ", "1ST SERVE POWER")));
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = sweetMin;
                state.SweetSpotMax01 = sweetMax;
            }
            else if (_isChargingSecondary)
            {
                bool lob = _secondaryCharge >= 0.42f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = _secondaryCharge;
                state.PrimaryColor = lob ? new Color(0.32f, 0.82f, 1.0f) : new Color(0.26f, 0.94f, 0.72f);
                state.PrimaryLabel = lob ? L("TAKTİK LOB!", "TACTICAL LOB!") : L("DROP / SLICE", "DROP / SLICE");
                state.ShowSweetSpot = false;
            }
            else if (_player != null && _phase == Phase.ToPlayer)
            {
                float progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.25f, _flight.Duration));
                float goldMin = Mathf.Max(0.58f, 0.68f - _careerTechBonus * 0.24f + (_stamina < 30f ? 0.06f : 0f));
                bool inGold = progress >= goldMin && progress <= 0.95f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = progress;
                state.PrimaryColor = _returnQueued
                    ? new Color(1.0f, 0.86f, 0.24f)
                    : (inGold ? new Color(1.0f, 0.84f, 0.20f) : new Color(0.24f, 0.92f, 0.72f));
                state.PrimaryLabel = _playerZ > -5.5f ? L("FİLE VOLESİ ZAMANI", "NET VOLLEY TIMING") : L("VURUŞ ZAMANLAMASI", "SHOT TIMING");
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = goldMin;
                state.SweetSpotMax01 = 0.95f;
            }

            return state;
        }

        // Primary Press (Tap or start Hold-to-Charge Serve)
        public void Hit()
        {
            if (_player == null) return;

            if (_phase == Phase.MatchOver)
            {
                if (_elapsed >= 0.45f)
                {
                    StartNewMatchInternal();
                }
                return;
            }

            if (_phase == Phase.Serve)
            {
                _isChargingServe = true;
                _serveCharge = 0.08f;
                MarkHudDirty();
                return;
            }

            if (_phase != Phase.ToPlayer || _returnQueued) return;

            CaptureAimInput();
            bool atNet = _playerZ > -5.5f;
            // Forward stick or high stamina drive -> Topspin; neutral/quick tap -> Flat; at net -> Volley
            _queuedShotKind = atNet
                ? TennisShotKind.Volley
                : (_queuedDepthAim >= 0.20f ? TennisShotKind.Topspin : TennisShotKind.Flat);

            float remaining = Mathf.Max(0f, _flight.Duration - _elapsed);
            if (atNet && _elapsed >= _flight.FirstLeg * 0.52f && _elapsed <= _flight.FirstLeg + 0.14f)
            {
                Vector3 ballNow = _flight.PositionAt(_elapsed);
                if (Mathf.Abs(ballNow.x - PlayerX) < 1.85f && Mathf.Abs(ballNow.z - _playerZ) < 2.25f)
                {
                    ExecuteImmediateNetVolley(ballNow);
                    return;
                }
            }

            if (_ready || remaining <= ContactWindow)
            {
                LockInPlayerReturn(remaining, isDirectTap: true);
                return;
            }

            if (remaining <= _flight.Duration + 0.05f && !_earlyBufferQueued)
            {
                _earlyBufferQueued = true;
                MarkHudDirty();
            }
        }

        public void TriggerPrimaryRelease(float holdSeconds)
        {
            if (_player == null || !_isChargingServe || _phase != Phase.Serve) return;
            _isChargingServe = false;
            _activeServeCharge = Mathf.Clamp01(Mathf.Max(_serveCharge, holdSeconds / 0.82f));
            CaptureAimInput();

            _phase = Phase.Serving;
            _elapsed = 0f;
            _lastShotWasPerfect = false;
            _serveStart = _ball.localPosition;
            _serveContact = new Vector3(PlayerX + 0.46f, 2.12f, _playerZ + 0.40f);
            _player.Humanoid?.PlayTennisSwing(transform.TransformPoint(_serveContact), ServeTime, serving: true);
            MarkHudDirty();
        }

        // Secondary Press -> begin Slice (back + tap) vs Drop Shot (tap) vs Lob (hold)
        public void TriggerSecondaryAction()
        {
            if (_player == null || _phase != Phase.ToPlayer || _returnQueued) return;
            _isChargingSecondary = true;
            _secondaryCharge = 0.08f;
            MarkHudDirty();
        }

        public void TriggerSecondaryRelease(float holdSeconds)
        {
            if (_player == null || !_isChargingSecondary) return;
            bool isLob = _secondaryCharge >= 0.42f || holdSeconds >= 0.24f;
            _isChargingSecondary = false;
            _secondaryCharge = 0f;
            if (_phase != Phase.ToPlayer || _returnQueued) return;

            CaptureAimInput();
            if (isLob) _queuedShotKind = TennisShotKind.Lob;
            else if (_queuedDepthAim <= -0.22f) _queuedShotKind = TennisShotKind.Slice;
            else _queuedShotKind = TennisShotKind.DropShot;

            float remaining = Mathf.Max(0f, _flight.Duration - _elapsed);
            if (_ready || remaining <= ContactWindow)
            {
                LockInPlayerReturn(remaining, isDirectTap: true);
            }
            else
            {
                _earlyBufferQueued = true;
                MarkHudDirty();
            }
        }

        private void CaptureAimInput()
        {
            float playerX = PlayerX;
            Vector2 mv = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            _queuedAim = Mathf.Abs(mv.x) >= 0.14f ? Mathf.Clamp(mv.x, -1f, 1f) : (playerX > 0f ? -0.58f : 0.58f);
            _queuedDepthAim = Mathf.Clamp(mv.y, -1f, 1f);
        }

        private TennisTimingQuality EvaluateTiming(float remaining, bool isDirectTap)
        {
            if (!isDirectTap) return TennisTimingQuality.Early;
            float fatiguePenalty = _stamina < 30f ? 0.07f : 0f;
            float perfectMax = Mathf.Clamp(0.36f + _careerTechBonus * 0.24f - fatiguePenalty, 0.22f, 0.48f);
            if (remaining >= 0.04f && remaining <= perfectMax) return TennisTimingQuality.Perfect;
            if (remaining > perfectMax && remaining <= 0.62f) return TennisTimingQuality.Good;
            if (remaining < 0.04f) return TennisTimingQuality.Late;
            return TennisTimingQuality.Early;
        }

        private void ExecuteImmediateNetVolley(Vector3 contact)
        {
            float fatigueFactor = 1f + _returns * 0.07f;
            _stamina = Mathf.Max(0f, _stamina - 13f * fatigueFactor * _careerStaminaDrainMul);
            _player.Humanoid?.PlayTennisSwing(transform.TransformPoint(contact), 0.06f);
            float targetX = _queuedAim * 3.85f;
            _lastShotKind = TennisShotKind.Volley;
            _lastShotWasPerfect = true;
            _lastShotKmh = Random.Range(118f, 148f) * _careerPowerMul;
            SetTrailColor(new Color(0.26f, 0.96f, 0.84f, 0.92f));
            if (_ballTrail != null) _ballTrail.emitting = true;
            GameFeelAudio.SpawnBurst(transform.TransformPoint(contact), new Color(0.28f, 0.96f, 0.84f), count: 12, spread: 0.42f);
            GameFeelAudio.TriggerHitstop(0.036f);
            _cameraRig?.AddShake(0.12f, 0.16f);
            SetCallout(L($"FİLE VOLESİ! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"NET VOLLEY! ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(0.28f, 0.96f, 0.84f), 1.35f);
            StartFlight(true, contact, targetX, targetZ: 6.8f, firstLeg: 0.58f, extraArc: 0f, bounceSpeedFrac: 0.74f, bounceHeightMul: 0.85f);
            _returns++;
            if (_returns > _stats.LongestRally) _stats.LongestRally = _returns;
        }

        private void LockInPlayerReturn(float remaining, bool isDirectTap)
        {
            _returnQueued = true;
            _earlyBufferQueued = false;
            _queuedTiming = EvaluateTiming(remaining, isDirectTap);
            SetReady(false);
            _player.Humanoid?.PlayTennisSwing(transform.TransformPoint(_flight.End), Mathf.Max(0.04f, remaining));
            MarkHudDirty();
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;

            if (IsAmbientMatch)
            {
                if (_cachedMainCam == null) _cachedMainCam = Camera.main;
                Camera cam = _cachedMainCam;
                if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > AmbientActiveRangeSq)
                {
                    return;
                }
                UpdateAmbientMatch();
                return;
            }

            if (_player == null ||
                (PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked))
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * Time.timeScale;
            _elapsed += dt;
            if (_hudCooldown > 0f) _hudCooldown -= dt;

            // Stamina recovers slowly during rallies and faster between points
            float regenRate = (_phase == Phase.ToOpponent || _phase == Phase.ToPlayer) ? 4.5f : 12.5f;
            _stamina = Mathf.Min(100f, _stamina + regenRate * _careerStaminaRegenMul * dt);

            if (_calloutTimer > 0f)
            {
                _calloutTimer -= dt;
                if (_calloutTimer <= 0f) MarkHudDirty();
            }

            if (_isChargingSecondary)
            {
                _secondaryCharge = Mathf.Min(1f, _secondaryCharge + dt / 0.55f);
            }

            switch (_phase)
            {
                case Phase.Serve:
                {
                    Vector2 mv = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
                    if (_isChargingServe)
                    {
                        _serveCharge += dt / 0.82f;
                        if (Mathf.Abs(mv.x) > 0.12f) _queuedAim = Mathf.Clamp(_queuedAim + mv.x * 2.2f * dt, -1f, 1f);
                        _player.Humanoid?.SetLocomotion(0f, true, 0f);
                        if (_serveCharge >= 1.0f)
                        {
                            _serveCharge = 1.0f;
                            TriggerPrimaryRelease(0.85f);
                        }
                    }
                    else if (Mathf.Abs(mv.x) > 0.12f)
                    {
                        float prevX = PlayerX;
                        float serveMoveX = Mathf.Clamp(prevX + mv.x * 3.1f * _careerSpeedMul * dt, -2.6f, 2.6f);
                        _playerZ = PlayerBaseline;
                        SetPlayerPosition(serveMoveX, _playerZ);
                        float dx = serveMoveX - prevX;
                        float spd = dt > 0.0001f ? Mathf.Abs(dx) / dt : 0f;
                        Vector3 moveDir = spd > 0.05f ? transform.right * Mathf.Sign(dx) : transform.forward;
                        _player.Humanoid?.SetLocomotion(spd, true, 0f, moveDir);
                        _queuedAim = Mathf.Clamp(-serveMoveX * 0.35f + mv.x * 0.6f, -1f, 1f);
                        Vector3 hand = new Vector3(serveMoveX - 0.25f, 1.12f, _playerZ + 0.33f);
                        _player.Humanoid?.SetTennisLeftHand(transform.TransformPoint(hand));
                        SetBallPosition(hand + Vector3.up * 0.065f);
                    }
                    else
                    {
                        _player.Humanoid?.SetLocomotion(0f, true, 0f);
                    }
                    UpdateAimReticle(show: true, targetZ: 6.4f);
                    break;
                }
                case Phase.Serving:
                    UpdateAimReticle(show: false, targetZ: 6.4f);
                    UpdateServe();
                    break;
                case Phase.OpponentServe:
                    UpdateAimReticle(show: false, targetZ: 6.4f);
                    UpdateOpponentServe();
                    break;
                case Phase.ToOpponent:
                case Phase.ToPlayer:
                    UpdateFlight(dt);
                    break;
                case Phase.FaultPause:
                    UpdateAimReticle(show: false, targetZ: 6.4f);
                    UpdateLooseBall(dt);
                    if (_elapsed >= 0.80f)
                    {
                        ResetPoint(newGame: false, preserveServeAttempt: true);
                    }
                    break;
                case Phase.Point:
                case Phase.MatchOver:
                    UpdateAimReticle(show: false, targetZ: 6.4f);
                    UpdateLooseBall(dt);
                    if (_phase == Phase.Point && _elapsed >= 0.95f) ResetPoint(newGame: false);
                    break;
            }
        }

        private void UpdateAimReticle(bool show, float targetZ)
        {
            if (_aimReticle == null) return;
            if (_aimReticle.gameObject.activeSelf != show) _aimReticle.gameObject.SetActive(show);
            if (!show) return;
            float aimX = Mathf.Clamp(_queuedAim * 3.75f, -3.85f, 3.85f);
            _aimReticle.localPosition = new Vector3(aimX, 0.036f, targetZ);
            float pulse = 1.0f + Mathf.Sin(Time.time * 7f) * 0.09f;
            _aimReticle.localScale = new Vector3(pulse, 1f, pulse);
        }

        // =====================================================================
        // AUTONOMOUS NPC vs NPC AMBIENT RALLY
        // =====================================================================
        private void UpdateAmbientMatch()
        {
            _elapsed += Time.deltaTime;
            switch (_phase)
            {
                case Phase.Serve:
                    if (_elapsed >= 0.85f)
                    {
                        float sx = _ambientPlayer.transform.localPosition.x;
                        _phase = Phase.Serving;
                        _elapsed = 0f;
                        _serveStart = _ball.localPosition;
                        _serveContact = new Vector3(sx + 0.46f, 2.08f, PlayerBaseline + 0.40f);
                        _ambientPlayer.PlayTennisSwing(transform.TransformPoint(_serveContact), ServeTime, serving: true);
                    }
                    break;

                case Phase.Serving:
                {
                    float time = Mathf.Min(_elapsed, ServeTime);
                    if (time <= ServeRelease)
                    {
                        float raise = Mathf.SmoothStep(0f, 1f, time / ServeRelease) * 0.21f;
                        SetBallPosition(_serveStart + Vector3.up * raise);
                        _ambientPlayer.SetTennisLeftHand(_ball.position - transform.up * 0.065f);
                    }
                    else
                    {
                        SetBallPosition(Projectile(_serveStart + Vector3.up * 0.21f, _serveContact, time - ServeRelease, ServeTime - ServeRelease));
                        _ambientPlayer.SetTennisLeftHand(null);
                    }
                    if (time < ServeTime) return;
                    _ambientPlayer.PlayTennisSwing(_ball.position, 0f, serving: true);
                    StartFlight(true, _serveContact, Random.Range(-3.1f, 3.1f), -PlayerBaseline - ContactForward, Random.Range(1.02f, 1.18f), 0f, volumeScale: 0.58f);
                    _returns = 1;
                    break;
                }

                case Phase.ToOpponent:
                case Phase.ToPlayer:
                {
                    float time = Mathf.Min(_elapsed, _flight.Duration);
                    float remaining = _flight.Duration - time;
                    SetBallPosition(_flight.PositionAt(time));
                    if (_elapsed - Time.deltaTime < _flight.FirstLeg && _elapsed >= _flight.FirstLeg)
                    {
                        PlayCourtSound(_bounceSound, 0.26f);
                    }

                    bool toSouthNpc = _phase == Phase.ToPlayer;
                    bool shouldMissThisBall = _returns >= _ambientMaxReturns;
                    float targetX = _flight.End.x + (toSouthNpc ? -ContactSide : ContactSide);
                    float speed = shouldMissThisBall ? 2.15f : 4.25f;

                    if (toSouthNpc)
                    {
                        MoveNpc(_opponent, 0f, -PlayerBaseline, _elapsed > 0.24f ? 2.1f : 0f);
                        float gap = MoveNpc(_ambientPlayer, targetX, PlayerBaseline, _elapsed >= 0.16f ? speed : 0f);
                        if (!_ambientSwinging && !shouldMissThisBall && remaining <= 0.19f && gap <= remaining * speed + 0.28f)
                        {
                            _ambientSwinging = true;
                            _ambientPlayer.PlayTennisSwing(transform.TransformPoint(_flight.End), remaining);
                        }
                        if (remaining > 0f) return;

                        if (shouldMissThisBall || gap > 0.35f) { FinishAmbientPoint(); return; }
                        _ambientPlayer.PlayTennisSwing(_ball.position, 0f);
                        _returns++;
                        StartFlight(true, _flight.End, Random.Range(-3.45f, 3.45f), -PlayerBaseline - ContactForward, Random.Range(0.96f, 1.16f), 0f, volumeScale: 0.58f);
                    }
                    else
                    {
                        MoveNpc(_ambientPlayer, 0f, PlayerBaseline, _elapsed > 0.24f ? 2.1f : 0f);
                        float gap = MoveNpc(_opponent, targetX, -PlayerBaseline, _elapsed >= 0.16f ? speed : 0f);
                        if (!_opponentSwinging && !shouldMissThisBall && remaining <= 0.19f && gap <= remaining * speed + 0.28f)
                        {
                            _opponentSwinging = true;
                            _opponent.PlayTennisSwing(transform.TransformPoint(_flight.End), remaining);
                        }
                        if (remaining > 0f) return;

                        if (shouldMissThisBall || gap > 0.35f) { FinishAmbientPoint(); return; }
                        _opponent.PlayTennisSwing(_ball.position, 0f);
                        _returns++;
                        StartFlight(false, _flight.End, Random.Range(-3.45f, 3.45f), PlayerBaseline + ContactForward, Random.Range(0.96f, 1.16f), 0f, volumeScale: 0.58f);
                    }
                    break;
                }

                case Phase.Point:
                    UpdateLooseBall(Time.deltaTime, volumeScale: 0.55f);
                    if (_elapsed >= 1.65f) ResetAmbientPoint();
                    break;
            }
        }

        private void FinishAmbientPoint()
        {
            _phase = Phase.Point;
            _looseBallTime = Mathf.Min(_elapsed, _flight.Duration);
            _elapsed = 0f;
            _ambientPlayer.SportCourtVelocity = Vector3.zero;
            _opponent.SportCourtVelocity = Vector3.zero;
            _ambientPlayer.SetLocomotion(0f, true, 0f);
            _opponent.SetLocomotion(0f, true, 0f);
        }

        private void ResetAmbientPoint()
        {
            _phase = Phase.Serve;
            _returns = 0;
            _ambientMaxReturns = Random.Range(4, 8);
            _elapsed = 0f;
            _opponentSwinging = false;
            _ambientSwinging = false;

            float serveX = Random.Range(-1.1f, 1.1f);
            _opponent.transform.SetLocalPositionAndRotation(new Vector3(-serveX * 0.5f, CourtSurface, -PlayerBaseline), Quaternion.Euler(0f, 180f, 0f));
            _opponent.SportCourtVelocity = Vector3.zero;
            _opponent.SetLocomotion(0f, true, 0f);
            _opponent.ClearTennisSwing();

            _ambientPlayer.transform.SetLocalPositionAndRotation(new Vector3(serveX, CourtSurface, PlayerBaseline), Quaternion.identity);
            _ambientPlayer.SportCourtVelocity = Vector3.zero;
            _ambientPlayer.SetLocomotion(0f, true, 0f);
            _ambientPlayer.ClearTennisSwing();

            Vector3 hand = new Vector3(serveX - 0.25f, 1.12f, PlayerBaseline + 0.33f);
            _ambientPlayer.SetTennisLeftHand(transform.TransformPoint(hand));
            SetBallPosition(hand + Vector3.up * 0.065f);
            SetBallVisible(true);
        }

        private void UpdateServe()
        {
            float time = Mathf.Min(_elapsed, ServeTime);
            if (time <= ServeRelease)
            {
                float raise = Mathf.SmoothStep(0f, 1f, time / ServeRelease) * 0.24f;
                SetBallPosition(_serveStart + Vector3.up * raise);
                _player.Humanoid?.SetTennisLeftHand(_ball.position - transform.up * 0.065f);
            }
            else
            {
                SetBallPosition(Projectile(_serveStart + Vector3.up * 0.24f, _serveContact, time - ServeRelease, ServeTime - ServeRelease));
                _player.Humanoid?.SetTennisLeftHand(null);
            }

            if (time < ServeTime) return;
            _player.Humanoid?.PlayTennisSwing(_ball.position, 0f, serving: true);

            bool isSecond = _scoring.IsSecondServe;
            if (!isSecond) _stats.PlayerFirstServesTotal++;

            float sweetMin = Mathf.Max(0.36f, (isSecond ? 0.40f : 0.50f) - _careerTechBonus * 0.25f);
            float sweetMax = Mathf.Min(0.92f, (isSecond ? 0.86f : 0.88f) + _careerTechBonus * 0.16f);
            float faultLine = isSecond ? 0.96f : 0.93f;
            bool isGoldenAce = !isSecond && _activeServeCharge >= sweetMin && _activeServeCharge <= sweetMax;
            bool isOvercharged = _activeServeCharge > faultLine;
            bool isUndercharged = _activeServeCharge < 0.10f;

            float fatigueFaultBoost = _stamina < 25f ? 0.12f : 0f;
            float faultProb = isOvercharged
                ? Mathf.Clamp((isSecond ? 0.38f : 0.56f) - _careerTechBonus * 0.5f + fatigueFaultBoost, 0.15f, 0.72f)
                : (isUndercharged ? 0.45f : 0f);

            if (faultProb > 0f && Random.value < faultProb)
            {
                HandleServeFault(byPlayer: true);
                return;
            }

            if (!isSecond) _stats.PlayerFirstServesIn++;
            _stamina = Mathf.Max(0f, _stamina - (isSecond ? 4.5f : 8.0f) * _careerStaminaDrainMul);

            _lastShotKind = isGoldenAce ? TennisShotKind.GoldenServe : (isSecond ? TennisShotKind.Topspin : TennisShotKind.Flat);
            _lastShotWasPerfect = isGoldenAce;
            float firstLeg = isGoldenAce
                ? (0.64f / _careerPowerMul)
                : (isSecond ? 0.96f : Mathf.Lerp(1.02f, 0.78f, _activeServeCharge) / _careerPowerMul);
            float targetX = _queuedAim * (isGoldenAce ? 3.85f : (isSecond ? 2.95f : 3.25f));
            _lastShotKmh = isGoldenAce
                ? Random.Range(168f, 198f) * _careerPowerMul
                : (isSecond ? Random.Range(118f, 144f) : Mathf.Lerp(122f, 162f, _activeServeCharge) * _careerPowerMul);

            if (_lastShotKmh > _stats.PeakServeKmh) _stats.PeakServeKmh = _lastShotKmh;
            if (SaveManager.Instance != null && _lastShotKmh > SaveManager.Instance.Data.bestTennisServeKmh)
            {
                SaveManager.Instance.Data.bestTennisServeKmh = Mathf.RoundToInt(_lastShotKmh);
            }

            if (isGoldenAce)
            {
                SetTrailColor(new Color(1.0f, 0.86f, 0.22f, 0.95f));
                if (_ballTrail != null) _ballTrail.emitting = true;
                GameFeelAudio.SpawnBurst(transform.TransformPoint(_serveContact), new Color(1.0f, 0.86f, 0.24f), count: 14, spread: 0.48f);
                GameFeelAudio.TriggerHitstop(0.038f);
                _cameraRig?.AddShake(0.14f, 0.18f);
                SetCallout(L($"ALTIN SERVİS! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"GOLDEN SERVE! ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(1.0f, 0.86f, 0.24f), 1.35f);
            }
            else if (isSecond)
            {
                SetTrailColor(new Color(0.42f, 0.92f, 0.78f, 0.76f));
                if (_ballTrail != null) _ballTrail.emitting = true;
                SetCallout(L($"2. KİCK SERVİS ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"2ND KICK SERVE ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(0.42f, 0.92f, 0.78f), 1.0f);
            }
            else
            {
                SetTrailColor(new Color(0.32f, 0.94f, 0.80f, 0.72f));
                if (_ballTrail != null) _ballTrail.emitting = true;
                SetCallout(L($"1. SERVİS ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"1ST SERVE ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(0.34f, 0.94f, 0.82f), 1.0f);
            }

            StartFlight(true, _serveContact, targetX, targetZ: 9.8f, firstLeg: Mathf.Clamp(firstLeg, 0.52f, 1.12f),
                extraArc: isSecond ? 0.30f : 0f,
                bounceSpeedFrac: isSecond ? 0.70f : 0.68f,
                bounceHeightMul: isSecond ? 1.24f : 0.96f);
            _returns = 1;
        }

        private void UpdateOpponentServe()
        {
            // Short windup then opponent serves with 1st/2nd serve & double fault rules
            if (_elapsed < 0.55f)
            {
                float oppX = _opponent.transform.localPosition.x;
                float raise = Mathf.Clamp01(_elapsed / 0.45f) * 0.75f;
                SetBallPosition(new Vector3(oppX + 0.25f, 1.15f + raise, -PlayerBaseline - 0.35f));
                return;
            }

            Vector3 contact = new Vector3(_opponent.transform.localPosition.x - 0.35f, 2.08f, -PlayerBaseline - 0.40f);
            _opponent.PlayTennisSwing(transform.TransformPoint(contact), 0f, serving: true);

            bool isSecond = _scoring.IsSecondServe;
            float inRate = isSecond ? _difficulty.SecondServeInRate : _difficulty.FirstServeInRate;
            if (Random.value > inRate)
            {
                HandleServeFault(byPlayer: false);
                return;
            }

            bool isSnV = _difficulty.Style == TennisOpponentStyle.ServeAndVolley;
            _opponentAtNet = isSnV && Random.value < _difficulty.NetRushChance;

            float sideSign = _scoring.IsDeuceCourtSide ? -1f : 1f;
            float targetX = sideSign * Random.Range(0.75f, 3.10f);
            float firstLeg = isSecond
                ? Mathf.Max(0.86f, 1.06f / _difficulty.ServePaceScale)
                : Mathf.Max(0.68f, 0.88f / _difficulty.ServePaceScale);
            float kmh = (isSecond ? Random.Range(118f, 138f) : Random.Range(148f, 178f)) * _difficulty.ServePaceScale;

            SetTrailColor(new Color(0.98f, 0.46f, 0.34f, 0.78f));
            if (_ballTrail != null) _ballTrail.emitting = true;
            SetCallout(
                isSecond
                    ? L($"Rakip 2. Servis ({Mathf.RoundToInt(kmh)} km/s)", $"Rival 2nd Serve ({Mathf.RoundToInt(kmh)} km/h)")
                    : L($"Rakip 1. Servis ({Mathf.RoundToInt(kmh)} km/s)", $"Rival 1st Serve ({Mathf.RoundToInt(kmh)} km/h)"),
                new Color(0.98f, 0.62f, 0.34f), 0.95f);

            StartFlight(false, contact, targetX, PlayerBaseline + ContactForward, firstLeg,
                extraArc: isSecond ? 0.28f : 0f,
                bounceSpeedFrac: isSecond ? 0.68f : 0.70f,
                bounceHeightMul: isSecond ? 1.18f : 0.96f);
            _returns = 1;
        }

        private void HandleServeFault(bool byPlayer)
        {
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
            TennisScoreEvent ev = _scoring.RegisterServeFault(out bool receiverWon, out bool wasDoubleFault);

            if (!wasDoubleFault && ev == TennisScoreEvent.FirstServeFault)
            {
                // 1st serve fault -> drop ball into net and proceed to 2nd serve!
                _flight = new Flight
                {
                    Start = byPlayer ? _serveContact : new Vector3(_opponent.transform.localPosition.x, 2.0f, -PlayerBaseline),
                    End = new Vector3(0f, 0.4f, byPlayer ? -0.3f : 0.3f),
                    FirstLeg = 0.38f,
                    ExtraArc = 0f,
                    BounceSpeedFraction = 0.45f,
                    BounceHeightMul = 0.5f
                };
                _phase = Phase.FaultPause;
                _looseBallTime = 0f;
                _elapsed = 0f;
                if (_ballTrail != null) _ballTrail.emitting = false;
                SetCallout(
                    byPlayer
                        ? L("1. SERVİS HATASI! · 2. Servis", "1ST SERVE FAULT! · 2nd Serve")
                        : L("RAKİP SERVİS HATASI! · 2. Servis", "RIVAL FAULT! · 2nd Serve"),
                    new Color(0.98f, 0.66f, 0.26f), 1.15f);
                UpdateCourtScoreboard();
                MarkHudDirty();
                return;
            }

            // Double Fault!
            if (byPlayer) _stats.PlayerDoubleFaults++;
            else _stats.OpponentDoubleFaults++;

            SetCallout(
                byPlayer
                    ? L("ÇİFT HATA! (Double Fault)", "DOUBLE FAULT!")
                    : L("RAKİP ÇİFT HATA YAPTI!", "RIVAL DOUBLE FAULT!"),
                byPlayer ? new Color(0.96f, 0.32f, 0.28f) : new Color(0.28f, 0.96f, 0.80f), 1.55f);

            CompletePointAfterScoring(receiverWon, ev, TennisPointEndReason.DoubleFault);
        }

        private void UpdateFlight(float dt)
        {
            float time = Mathf.Min(_elapsed, _flight.Duration);
            float remaining = _flight.Duration - time;
            SetBallPosition(_flight.PositionAt(time));
            if (_elapsed - dt < _flight.FirstLeg && _elapsed >= _flight.FirstLeg)
            {
                _ballSound.PlayOneShot(_bounceSound, 0.48f);
                SportsArenaAtmosphere.SpawnClayPuff(_ball.position);
            }

            bool toPlayer = _phase == Phase.ToPlayer;
            float sideRef = toPlayer ? (PlayerX >= _flight.End.x ? 1f : -1f) : (_opponent.transform.localPosition.x >= _flight.End.x ? 1f : -1f);
            float targetX = _flight.End.x + sideRef * ContactSide;

            // Fatigue reduces player sprint speed slightly when stamina < 35%
            float fatigueSpeedScale = _stamina < 35f ? Mathf.Lerp(0.78f, 1.0f, _stamina / 35f) : 1.0f;

            if (toPlayer)
            {
                // Opponent positioning: Serve-and-Volley rushes the net; Baseliner recovers deep behind baseline
                float oppRestZ = _opponentAtNet ? 3.55f : -PlayerBaseline;
                MoveNpc(_opponent, _opponentAtNet ? Mathf.Clamp(_flight.End.x * 0.4f, -1.8f, 1.8f) : 0f, oppRestZ, _elapsed > 0.20f ? (_opponentAtNet ? 4.2f : 2.55f) : 0f, dt);

                Vector2 mv = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
                float desiredZ = _playerZ;
                if (Mathf.Abs(mv.y) > 0.14f)
                {
                    desiredZ = Mathf.Clamp(_playerZ + mv.y * 5.2f * _careerSpeedMul * fatigueSpeedScale * dt, PlayerBaseline - 0.35f, -2.5f);
                }
                else if (Mathf.Abs(_playerZ - _flight.End.z) > 0.35f)
                {
                    desiredZ = Mathf.MoveTowards(_playerZ, Mathf.Clamp(_flight.End.z, PlayerBaseline, -3.0f), 4.2f * _careerSpeedMul * dt);
                }

                float desiredX = Mathf.Abs(mv.x) > 0.18f
                    ? Mathf.Clamp(PlayerX + mv.x * 6.8f * _careerSpeedMul * fatigueSpeedScale * dt, -HalfWidth - 0.5f, HalfWidth + 0.5f)
                    : targetX;
                float blendedTargetX = Mathf.Lerp(desiredX, targetX, 0.58f);
                float gap = MovePlayer(blendedTargetX, desiredZ, 7.6f * _careerSpeedMul * fatigueSpeedScale, dt);

                if (Mathf.Abs(mv.x) >= 0.14f) _queuedAim = Mathf.Clamp(mv.x, -1f, 1f);
                UpdateAimReticle(show: true, targetZ: _queuedShotKind == TennisShotKind.DropShot ? 3.1f : 10.1f);

                if (_earlyBufferQueued && !_returnQueued && remaining <= 0.36f && gap < 0.85f)
                {
                    LockInPlayerReturn(remaining, isDirectTap: false);
                }

                bool inWindow = remaining <= ContactWindow && remaining >= 0.02f;
                SetReady(!_returnQueued && inWindow && gap < 0.90f);
                UpdateTimingRingVisual(remaining, inWindow);

                if (remaining > 0f) return;

                if (!_returnQueued || gap > 0.85f)
                {
                    bool oppAce = _returns <= 1 && !_scoring.PlayerServes;
                    if (oppAce) _stats.OpponentAces++;
                    else _stats.OpponentWinners++;
                    AwardPoint(playerWon: false, oppAce ? TennisPointEndReason.Ace : TennisPointEndReason.Winner);
                    return;
                }

                _player.Humanoid?.PlayTennisSwing(_ball.position, 0f);
                StartPlayerShot(_flight.End, _queuedTiming, _queuedShotKind);
                return;
            }

            // Ball flying toward Opponent
            UpdateAimReticle(show: false, targetZ: 10f);
            if (_readyMarker != null && _readyMarker.gameObject.activeSelf)
            {
                _readyMarker.gameObject.SetActive(false);
            }

            Vector2 mv2 = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            if (mv2.sqrMagnitude > 0.04f)
            {
                float nextZ = Mathf.Clamp(_playerZ + mv2.y * 4.8f * _careerSpeedMul * fatigueSpeedScale * dt, PlayerBaseline - 0.35f, -2.5f);
                float nextX = Mathf.Clamp(PlayerX + mv2.x * 5.2f * _careerSpeedMul * fatigueSpeedScale * dt, -HalfWidth, HalfWidth);
                MovePlayer(nextX, nextZ, 5.4f * _careerSpeedMul * fatigueSpeedScale, dt);
            }
            else
            {
                MovePlayer(0f, PlayerBaseline, _elapsed > 0.28f ? 2.65f : 0f, dt);
            }

            // Opponent physically sprints in 2D (X & Z!) based on tier & style:
            // Serve-and-Volley rushed to net gets beat by high deep Lobs!
            float reactionTime = Mathf.Max(0.11f, _difficulty.ReactionTime + (_lastShotKind == TennisShotKind.DropShot ? 0.14f : 0f) + (_lastShotKind == TennisShotKind.Lob && _opponentAtNet ? 0.18f : 0f));
            float rallyFatigueScale = Mathf.Max(0.72f, 1f - Mathf.Max(0, _returns - 4) * 0.045f);
            float opponentSpeed = _difficulty.MoveSpeed * (_lastShotWasPerfect ? 0.86f : 1.0f) * rallyFatigueScale;
            float opponentGap = MoveNpc(_opponent, targetX, _flight.End.z, _elapsed >= reactionTime ? opponentSpeed : 0f, dt);
            if (!_opponentSwinging && remaining <= 0.20f && opponentGap <= remaining * opponentSpeed + 0.32f)
            {
                _opponentSwinging = true;
                _opponent.PlayTennisSwing(transform.TransformPoint(_flight.End), remaining);
            }
            if (remaining > 0f) return;

            if (opponentGap > 0.44f)
            {
                if (_returns <= 1 && _scoring.PlayerServes)
                {
                    _stats.PlayerAces++;
                    SetCallout(L($"ACE SERVİS SAYISI! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"ACE SERVE! ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(1.0f, 0.86f, 0.22f), 1.65f);
                    AwardPoint(playerWon: true, TennisPointEndReason.Ace);
                }
                else
                {
                    _stats.PlayerWinners++;
                    string winType = _lastShotKind switch
                    {
                        TennisShotKind.DropShot => L("KISA TOP WINNER!", "DROP SHOT WINNER!"),
                        TennisShotKind.Lob => L("MUHTEŞEM LOB WINNER!", "AMAZING LOB WINNER!"),
                        TennisShotKind.Slice => L("SLICE KÖŞE WINNER!", "SLICE CORNER WINNER!"),
                        TennisShotKind.Volley => L("FİLE VOLESİ WINNER!", "NET VOLLEY WINNER!"),
                        _ => L($"KÖŞEYE WINNER! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"CORNER WINNER! ({Mathf.RoundToInt(_lastShotKmh)} km/h)")
                    };
                    SetCallout(winType, new Color(0.28f, 0.96f, 0.82f), 1.55f);
                    AwardPoint(playerWon: true, TennisPointEndReason.Winner);
                }
                return;
            }

            // Opponent unforced error chance (higher on long rallies & lower tiers)
            float oppErrChance = _difficulty.UnforcedErrorRate * (1f + _returns * 0.12f) * (_lastShotWasPerfect ? 1.45f : 1.0f);
            if (Random.value < oppErrChance)
            {
                _stats.OpponentUnforcedErrors++;
                SetCallout(L("RAKİP BASİT HATA! (Aut/File)", "OPPONENT UNFORCED ERROR!"), new Color(0.28f, 0.96f, 0.80f), 1.45f);
                AwardPoint(playerWon: true, TennisPointEndReason.UnforcedError);
                return;
            }

            _opponent.PlayTennisSwing(_ball.position, 0f);
            bool oppVolleying = _opponent.transform.localPosition.z < 5.5f;
            bool oppSlice = !oppVolleying && _difficulty.Style == TennisOpponentStyle.Baseliner && Random.value < 0.24f;
            float returnX = Random.Range(-3.45f, 3.45f);
            float returnZ = oppVolleying ? -6.4f : (Random.value < 0.18f && _difficulty.Tier >= 1 ? -6.2f : (PlayerBaseline + ContactForward));
            float returnFirstLeg = oppVolleying
                ? Mathf.Max(0.68f, 0.86f / _difficulty.ServePaceScale)
                : Mathf.Max(0.86f, (1.24f - _difficulty.Tier * 0.06f) - _returns * 0.012f);

            // Serve-and-Volley opponent occasionally approaches net mid-rally
            if (_difficulty.Style == TennisOpponentStyle.ServeAndVolley && !oppVolleying && Random.value < _difficulty.NetRushChance * 0.5f)
            {
                _opponentAtNet = true;
            }
            else if (oppVolleying)
            {
                _opponentAtNet = true;
            }

            SetTrailColor(oppSlice ? new Color(0.62f, 0.86f, 1.0f, 0.72f) : new Color(0.95f, 0.95f, 0.36f, 0.65f));
            StartFlight(false, _flight.End, returnX, returnZ, returnFirstLeg,
                extraArc: oppSlice ? 0.16f : 0.12f,
                bounceSpeedFrac: oppSlice ? 0.56f : 0.68f,
                bounceHeightMul: oppSlice ? 0.62f : 1.12f);
            _returns++;
            if (_returns > _stats.LongestRally) _stats.LongestRally = _returns;
        }

        private void UpdateTimingRingVisual(float remaining, bool inWindow)
        {
            if (_readyMarker == null) return;
            if (!_readyMarker.gameObject.activeSelf) _readyMarker.gameObject.SetActive(true);

            _readyMarker.localPosition = new Vector3(_flight.End.x, 0.016f, _flight.End.z);
            float progress = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.25f, _flight.Duration));
            float ringScale = _returnQueued ? 1.08f : Mathf.Lerp(1.85f, 0.92f, progress);
            _readyMarker.localScale = new Vector3(ringScale, 1f, ringScale);

            if (_readyMarkerRenderer != null && _markerProps != null)
            {
                Color c, em;
                if (_returnQueued)
                {
                    c = new Color(1.0f, 0.84f, 0.22f, 1f);
                    em = new Color(0.65f, 0.50f, 0.08f, 1f);
                }
                else if (inWindow)
                {
                    c = new Color(0.22f, 0.96f, 0.58f, 1f);
                    em = new Color(0.12f, 0.65f, 0.36f, 1f);
                }
                else
                {
                    c = new Color(0.96f, 0.78f, 0.26f, 1f);
                    em = new Color(0.32f, 0.24f, 0.05f, 1f);
                }
                _markerProps.SetColor(BaseColorId, c);
                _markerProps.SetColor(EmissionColorId, em);
                _readyMarkerRenderer.SetPropertyBlock(_markerProps);
            }
        }

        private void StartPlayerShot(Vector3 contact, TennisTimingQuality timing, TennisShotKind kind)
        {
            bool precise = timing == TennisTimingQuality.Perfect;
            bool mistimed = timing == TennisTimingQuality.Early || timing == TennisTimingQuality.Late;
            _lastShotKind = kind;
            _lastShotWasPerfect = precise;

            // Long rallies drain stamina progressively faster!
            float rallyFatigue = 1f + _returns * 0.08f;
            float baseDrain = kind switch
            {
                TennisShotKind.Topspin => 9.5f,
                TennisShotKind.Flat => 8.0f,
                TennisShotKind.Volley => 10.0f,
                TennisShotKind.Lob => 6.0f,
                _ => 5.5f
            };
            _stamina = Mathf.Max(0f, _stamina - baseDrain * rallyFatigue * _careerStaminaDrainMul);

            // Realistic unforced error check on Early/Late mistimed aggressive shots (higher when fatigued!)
            if (mistimed && (kind == TennisShotKind.Flat || kind == TennisShotKind.Topspin))
            {
                float ueChance = (kind == TennisShotKind.Flat ? 0.16f : 0.10f)
                               + (_stamina < 30f ? 0.12f : 0f)
                               - _careerTechBonus * 0.35f;
                if (ueChance > 0.03f && Random.value < ueChance)
                {
                    _stats.PlayerUnforcedErrors++;
                    SetCallout(
                        timing == TennisTimingQuality.Late
                            ? L("GEÇ VURUŞ · TOP FİLEDE!", "LATE TIMING · INTO THE NET!")
                            : L("ERKEN VURUŞ · AUT!", "EARLY TIMING · SHOT WIDE/LONG!"),
                        new Color(0.96f, 0.36f, 0.30f), 1.45f);
                    AwardPoint(playerWon: false, TennisPointEndReason.UnforcedError);
                    return;
                }
            }

            float targetX = _queuedAim * (precise ? 3.92f : 3.25f);
            float targetZ = -PlayerBaseline - ContactForward;
            float firstLeg = precise ? (0.76f / _careerPowerMul) : 1.04f;
            float extraArc = 0f;
            float bounceFrac = 0.68f;
            float bounceHeight = 0.96f;

            switch (kind)
            {
                case TennisShotKind.DropShot:
                    targetX = _queuedAim * 3.15f;
                    targetZ = 3.1f;
                    firstLeg = 0.86f;
                    extraArc = 0.45f;
                    bounceFrac = 0.32f;
                    bounceHeight = 0.42f;
                    _lastShotKmh = Random.Range(48f, 64f);
                    SetTrailColor(new Color(0.36f, 0.96f, 0.84f, 0.85f));
                    GameFeelAudio.SpawnBurst(transform.TransformPoint(contact), new Color(0.36f, 0.96f, 0.84f), count: 8, spread: 0.32f);
                    SetCallout(L("KISA TOP (DROP SHOT)!", "DROP SHOT!"), new Color(0.36f, 0.96f, 0.84f), 1.25f);
                    break;

                case TennisShotKind.Lob:
                    targetX = _queuedAim * 3.50f;
                    targetZ = 10.6f;
                    firstLeg = 1.48f;
                    extraArc = 3.85f;
                    bounceFrac = 0.52f;
                    bounceHeight = 1.18f;
                    _lastShotKmh = Random.Range(68f, 84f);
                    SetTrailColor(new Color(0.38f, 0.82f, 1.0f, 0.85f));
                    SetCallout(L("TAKTİK LOB!", "TACTICAL LOB!"), new Color(0.38f, 0.84f, 1.0f), 1.25f);
                    break;

                case TennisShotKind.Slice:
                    targetX = _queuedAim * (precise ? 3.72f : 3.15f);
                    targetZ = 8.4f;
                    firstLeg = 1.06f;
                    extraArc = 0.14f;
                    bounceFrac = 0.55f;
                    bounceHeight = 0.58f;
                    _lastShotKmh = Random.Range(82f, 108f);
                    SetTrailColor(new Color(0.54f, 0.88f, 1.0f, 0.85f));
                    SetCallout(L($"SLICE BACKSPIN! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"SLICE BACKSPIN! ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(0.54f, 0.88f, 1.0f), 1.20f);
                    break;

                case TennisShotKind.Topspin:
                    extraArc = 0.36f;
                    bounceFrac = 0.72f;
                    bounceHeight = 1.28f;
                    _lastShotKmh = (precise ? Random.Range(132f, 166f) : Random.Range(98f, 128f)) * _careerPowerMul;
                    if (precise)
                    {
                        SetTrailColor(new Color(1.0f, 0.84f, 0.22f, 0.95f));
                        GameFeelAudio.SpawnBurst(transform.TransformPoint(contact), new Color(1.0f, 0.85f, 0.24f), count: 12, spread: 0.42f);
                        GameFeelAudio.TriggerHitstop(0.032f);
                        _cameraRig?.AddShake(0.11f, 0.14f);
                        SetCallout(L($"MÜKEMMEL TOPSPİN! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"PERFECT TOPSPIN! ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(1.0f, 0.86f, 0.24f), 1.25f);
                    }
                    else
                    {
                        SetTrailColor(new Color(0.92f, 0.96f, 0.34f, 0.75f));
                    }
                    break;

                default: // Flat
                    extraArc = 0f;
                    bounceFrac = 0.68f;
                    bounceHeight = 0.94f;
                    firstLeg = precise ? (0.72f / _careerPowerMul) : 0.98f;
                    _lastShotKmh = (precise ? Random.Range(142f, 174f) : Random.Range(104f, 134f)) * _careerPowerMul;
                    if (precise)
                    {
                        SetTrailColor(new Color(1.0f, 0.84f, 0.22f, 0.95f));
                        GameFeelAudio.SpawnBurst(transform.TransformPoint(contact), new Color(1.0f, 0.85f, 0.24f), count: 12, spread: 0.42f);
                        GameFeelAudio.TriggerHitstop(0.032f);
                        _cameraRig?.AddShake(0.11f, 0.14f);
                        SetCallout(L($"MÜKEMMEL DÜZ VURUŞ! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"PERFECT FLAT DRIVE! ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(1.0f, 0.86f, 0.24f), 1.25f);
                    }
                    else
                    {
                        SetTrailColor(new Color(0.92f, 0.96f, 0.34f, 0.72f));
                    }
                    break;
            }

            if (_ballTrail != null) _ballTrail.emitting = true;
            StartFlight(true, contact, targetX, targetZ, Mathf.Clamp(firstLeg, 0.54f, 1.55f), extraArc, bounceSpeedFrac: bounceFrac, bounceHeightMul: bounceHeight);
            _returns++;
            if (_returns > _stats.LongestRally) _stats.LongestRally = _returns;
        }

        private void PlayCourtSound(AudioClip clip, float volume)
        {
            if (_ballSound == null || clip == null) return;
            if (IsAmbientMatch)
            {
                if (_cachedMainCam == null) _cachedMainCam = Camera.main;
                Camera cam = _cachedMainCam;
                if (cam == null || (cam.transform.position - transform.position).sqrMagnitude > 22f * 22f) return;
            }
            _ballSound.PlayOneShot(clip, volume);
        }

        private void StartFlight(
            bool toOpponent,
            Vector3 start,
            float targetX,
            float targetZ,
            float firstLeg,
            float extraArc,
            float volumeScale = 1f,
            float bounceSpeedFrac = 0.64f,
            float bounceHeightMul = 1.0f)
        {
            _flight = new Flight
            {
                Start = start,
                End = new Vector3(targetX, ContactHeight, targetZ),
                FirstLeg = firstLeg,
                ExtraArc = extraArc,
                BounceSpeedFraction = bounceSpeedFrac,
                BounceHeightMul = bounceHeightMul
            };
            _phase = toOpponent ? Phase.ToOpponent : Phase.ToPlayer;
            PlayCourtSound(_hitSound, 0.56f * volumeScale);
            _returnQueued = false;
            _earlyBufferQueued = false;
            _opponentSwinging = false;
            _ambientSwinging = false;
            _elapsed = 0f;
            SetReady(false);
            MarkHudDirty();
        }

        private void AwardPoint(bool playerWon, TennisPointEndReason reason = TennisPointEndReason.None)
        {
            TennisScoreEvent ev = _scoring.AwardPoint(playerWon);
            CompletePointAfterScoring(playerWon, ev, reason);
        }

        private void CompletePointAfterScoring(bool playerWon, TennisScoreEvent ev, TennisPointEndReason reason)
        {
            _stats.TotalPointsPlayed++;
            if (ev == TennisScoreEvent.TieBreakStarted) _stats.TieBreaksPlayed++;
            if (ev == TennisScoreEvent.GameWon || ev == TennisScoreEvent.TieBreakStarted || ev == TennisScoreEvent.SetWon || ev == TennisScoreEvent.MatchWon)
            {
                if (playerWon) _stats.PlayerTotalGamesWon++;
                else _stats.OpponentTotalGamesWon++;
            }
            if (ev == TennisScoreEvent.SetWon || ev == TennisScoreEvent.MatchWon)
            {
                int idx = _scoring.CompletedSetsCount - 1;
                if (idx >= 0)
                {
                    _scoring.GetCompletedSetScore(idx, out int pg, out int og);
                    _stats.RecordSetScore(idx, pg, og);
                }
                _stats.PlayerSetsWon = _scoring.PlayerSets;
                _stats.OpponentSetsWon = _scoring.OpponentSets;
            }

            UpdateCourtScoreboard();
            bool bigPlay = reason == TennisPointEndReason.Ace || ev >= TennisScoreEvent.GameWon;
            SportsArenaAtmosphere.CelebrateEvent(transform.position, "tennis", playerWon, bigPlay: bigPlay);

            _lastPointWon = playerWon;
            _lastShotWasPerfect = false;
            _earlyBufferQueued = false;
            _isChargingSecondary = false;
            if (_ballTrail != null) _ballTrail.emitting = false;

            bool matchOver = _scoring.IsMatchOver;
            _phase = matchOver ? Phase.MatchOver : Phase.Point;
            _looseBallTime = Mathf.Min(_elapsed, _flight.Duration);
            _elapsed = 0f;
            SetReady(false);
            if (_readyMarker != null) _readyMarker.gameObject.SetActive(false);
            _player.Humanoid?.SetLocomotion(0f, true, 0f);
            _opponent.SportCourtVelocity = Vector3.zero;
            _opponent.SetLocomotion(0f, true, 0f);

            if (ev == TennisScoreEvent.TieBreakStarted)
            {
                SetCallout(L("6-6 · TIE-BREAK BAŞLADI! (7 Sayı)", "6-6 · TIE-BREAK STARTED! (First to 7)"), new Color(1.0f, 0.84f, 0.20f), 1.85f);
            }
            else if (ev == TennisScoreEvent.GameWon)
            {
                SetCallout(
                    playerWon
                        ? L($"OYUN SENİN! ({_scoring.PlayerGames}-{_scoring.OpponentGames})", $"GAME YOU! ({_scoring.PlayerGames}-{_scoring.OpponentGames})")
                        : L($"Oyun Rakibin ({_scoring.PlayerGames}-{_scoring.OpponentGames})", $"Game Rival ({_scoring.PlayerGames}-{_scoring.OpponentGames})"),
                    playerWon ? new Color(1.0f, 0.86f, 0.24f) : new Color(0.96f, 0.44f, 0.36f), 1.55f);
            }
            else if (ev == TennisScoreEvent.SetWon)
            {
                SetCallout(
                    playerWon
                        ? L($"SET SENİN! (Setler {_scoring.PlayerSets}-{_scoring.OpponentSets})", $"SET WON! (Sets {_scoring.PlayerSets}-{_scoring.OpponentSets})")
                        : L($"Rakip Seti Aldı (Setler {_scoring.PlayerSets}-{_scoring.OpponentSets})", $"Rival Takes Set (Sets {_scoring.PlayerSets}-{_scoring.OpponentSets})"),
                    playerWon ? new Color(1.0f, 0.86f, 0.24f) : new Color(0.96f, 0.44f, 0.36f), 1.85f);
            }

            if (playerWon)
            {
                _player.Humanoid?.PlaySportAnim(SportAnimKind.VictoryJump, matchOver ? 0.85f : 0.60f);
                GameFeelAudio.SpawnBurst(_player.transform.position + Vector3.up * 1.4f, new Color(0.24f, 0.92f, 0.64f), count: matchOver ? 16 : 8, spread: 0.6f);
                if (matchOver)
                {
                    GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);
                    GameFeelAudio.PlayCrowdCheer(bigCheer: true);
                    GameFeelAudio.PlayMilestoneFanfare();
                }
                else
                {
                    GameFeelAudio.PlayCrowdCheer(bigCheer: ev >= TennisScoreEvent.GameWon);
                    GameFeelAudio.PlayCoinChime();
                }
            }
            else
            {
                _opponent.PlaySportAnim(SportAnimKind.VictoryJump, 0.58f);
                if (matchOver) GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);
            }

            if (matchOver && !_careerRecorded)
            {
                _careerRecorded = true;
                SportsCareerSimulation.RecordTennisMatchResult(ref _stats);
                SportMatchEvents.NotifyMatchFinished("sport_tennis", _scoring.PlayerWonMatch);
            }

            MarkHudDirty();
        }

        private void UpdateLooseBall(float dt, float volumeScale = 1f)
        {
            float lastTime = _looseBallTime;
            if (lastTime >= _flight.SecondBounceTime + 1.2f) return;
            _looseBallTime += dt;
            SetBallPosition(_flight.PositionAt(_looseBallTime));
            if (lastTime < _flight.SecondBounceTime && _looseBallTime >= _flight.SecondBounceTime)
            {
                PlayCourtSound(_bounceSound, 0.28f * volumeScale);
            }
        }

        private void ResetPoint(bool newGame = false, bool preserveServeAttempt = false)
        {
            _phase = _scoring.PlayerServes ? Phase.Serve : Phase.OpponentServe;
            _returns = 0;
            _elapsed = 0f;
            _returnQueued = false;
            _earlyBufferQueued = false;
            _isChargingServe = false;
            _isChargingSecondary = false;
            _lastShotWasPerfect = false;
            _opponentAtNet = false;

            // Partial stamina recovery between points (more on new game)
            if (!preserveServeAttempt)
            {
                _stamina = Mathf.Min(100f, _stamina + (newGame ? 32f : 16f) * _careerStaminaRegenMul);
            }

            // Deuce court (right) vs Ad court (left) positioning!
            float sideSign = _scoring.IsDeuceCourtSide ? 1f : -1f;
            float playerStartX = _scoring.PlayerServes ? sideSign * 1.15f : -sideSign * 1.15f;
            float oppStartX = _scoring.PlayerServes ? -sideSign * 1.15f : sideSign * 1.15f;

            _queuedAim = -sideSign * 0.55f;
            _playerZ = PlayerBaseline;
            _opponentZ = -PlayerBaseline;
            if (_ballTrail != null) { _ballTrail.Clear(); _ballTrail.emitting = false; }
            SetReady(false);
            if (_readyMarker != null) _readyMarker.gameObject.SetActive(false);

            _opponent.transform.SetLocalPositionAndRotation(new Vector3(oppStartX, CourtSurface, _opponentZ), Quaternion.Euler(0f, 180f, 0f));
            _opponent.SportCourtVelocity = Vector3.zero;
            _opponent.SetLocomotion(0f, true, 0f);
            _opponent.ClearTennisSwing();
            SetPlayerPosition(playerStartX, _playerZ);
            _player.Humanoid?.SetLocomotion(0f, true, 0f);
            _player.Humanoid?.ClearTennisSwing();

            if (_scoring.PlayerServes)
            {
                Vector3 hand = new Vector3(playerStartX - 0.25f, 1.12f, _playerZ + 0.33f);
                _player.Humanoid?.SetTennisLeftHand(transform.TransformPoint(hand));
                SetBallPosition(hand + Vector3.up * 0.065f);
            }
            else
            {
                _player.Humanoid?.SetTennisLeftHand(null);
                SetBallPosition(new Vector3(oppStartX + 0.25f, 1.15f, _opponentZ - 0.35f));
            }
            SetBallVisible(true);
            MarkHudDirty();
        }

        private void SetReady(bool ready)
        {
            if (_ready == ready) return;
            _ready = ready;
            MarkHudDirty();
        }

        private void SetBallVisible(bool visible)
        {
            _ball.gameObject.SetActive(visible);
            _ballShadow.gameObject.SetActive(visible);
        }

        private void SetBallPosition(Vector3 position)
        {
            _ball.localPosition = position;
            _ballShadow.localPosition = new Vector3(position.x, 0.006f, position.z);
            float spread = Mathf.Lerp(0.72f, 1.25f, Mathf.InverseLerp(BallFloor, 2f, position.y));
            if (_player != null) spread *= 1.45f;
            _ballShadow.localScale = new Vector3(spread, 1f, spread);
            if (_player != null) _player.Humanoid?.SetLookAtPoint(true, _ball.position);
            else if (_ambientPlayer != null && _ambientPlayer.gameObject.activeSelf) _ambientPlayer.SetLookAtPoint(true, _ball.position);
            if (_opponent != null) _opponent.SetLookAtPoint(true, _ball.position);
        }

        private float PlayerX => transform.InverseTransformPoint(_player.transform.position).x;

        private float MovePlayer(float targetX, float targetZ, float speed, float dt)
        {
            Vector2 cur = new Vector2(PlayerX, _playerZ);
            Vector2 tgt = new Vector2(targetX, targetZ);
            Vector2 next = speed > 0f ? Vector2.MoveTowards(cur, tgt, speed * dt) : cur;
            float dx = next.x - cur.x;
            float dz = next.y - cur.y;
            _playerZ = next.y;
            if (Mathf.Abs(dx) > 0.0001f || Mathf.Abs(dz) > 0.0001f) SetPlayerPosition(next.x, next.y);
            Vector3 moveVec = transform.right * dx + transform.forward * dz;
            float spd = dt > 0.0001f ? moveVec.magnitude / dt : 0f;
            if (spd > 2.2f)
            {
                _stamina = Mathf.Max(0f, _stamina - spd * 1.45f * _careerStaminaDrainMul * dt);
            }
            _player.Humanoid?.SetLocomotion(spd, true, 0f, spd > 0.05f ? moveVec.normalized : transform.forward);
            return Mathf.Abs(targetX - next.x);
        }

        private float MoveNpc(ProceduralHumanoid npc, float targetX, float targetZ, float speed, float dtOverride = -1f)
        {
            Vector3 pos = npc.transform.localPosition;
            bool isSouthNpc = npc == _ambientPlayer;
            float clampedZ = isSouthNpc
                ? Mathf.Clamp(targetZ, -HalfLength + 0.5f, -1.5f)
                : Mathf.Clamp(targetZ, 1.5f, HalfLength - 0.5f);
            Vector3 target = new Vector3(targetX, CourtSurface, clampedZ);
            float dt = dtOverride > 0f ? dtOverride : Mathf.Max(0.001f, Time.deltaTime);
            Vector3 nextPos = speed > 0f
                ? npc.SteerCourtMove(pos, target, speed, 8.0f, dt, out float spd, out Vector3 moveDir)
                : npc.SteerCourtMove(pos, pos, 0f, 8.0f, dt, out spd, out moveDir);
            nextPos.y = CourtSurface;
            if (spd > 0.01f)
            {
                npc.transform.localPosition = nextPos;
                npc.SetLocomotion(spd, true, 0f, transform.TransformDirection(moveDir));
            }
            else
            {
                npc.SetLocomotion(0f, true, 0f, npc.transform.forward);
            }
            Vector3 rem = target - nextPos;
            rem.y = 0f;
            return rem.magnitude;
        }

        private void SetPlayerPosition(float x, float z)
        {
            _player.TeleportTo(transform.TransformPoint(new Vector3(x, CourtSurface, z)), transform.rotation);
        }

        private static Vector3 Projectile(Vector3 start, Vector3 end, float time, float duration)
        {
            Vector3 point = Vector3.LerpUnclamped(start, end, time / duration);
            point.y += 0.5f * Gravity * time * (duration - time);
            return point;
        }

        private void UpdateCourtScoreboard()
        {
            if (_courtScoreboard == null) return;
            string line = $"{_scoring.PlayerGames}-{_scoring.OpponentGames} ({_scoring.FormatPointScore(IsEn)})";
            _courtScoreboard.text = L($"GÜRSU TENİS\n{line}", $"GURSU TENNIS\n{line}");
        }
    }
}
